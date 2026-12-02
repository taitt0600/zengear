using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using ZenGear.Api.IntegrationTests.Infrastructure;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Common;
using ZenGear.Services.Identity.Permissions;

namespace ZenGear.Api.IntegrationTests.Audit.ActivityLog;

/// <summary>
/// The monthly partitions of <c>activity_events</c> (DEC-134 (3)): <c>fn_activity_events_partitions()</c> keeps the current
/// and the next month and drops those 2 years old; the job runs it at start, before the permission sync, under an advisory
/// lock; an event with no partition fails its operation. The function runs on the database clock, so the checks that
/// change partitions run inside a transaction that is rolled back.
/// </summary>
public class ActivityPartitionTests : IntegrationTestBase
{
    [Test]
    public async Task R_SEC_17_the_function_keeps_the_current_and_next_month_and_drops_those_two_years_old()
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var month = await CurrentMonthAsync(connection);
        // The partition 25 months back ends 24 months before this month began: 2 years or more before now.
        var old = await CreatePartitionAsync(connection, month.AddMonths(-25));
        var kept = await CreatePartitionAsync(connection, month.AddMonths(-24));

        await ExecuteAsync(connection, "SELECT fn_activity_events_partitions()");

        (await ExistsAsync(connection, old)).ShouldBeFalse();
        (await ExistsAsync(connection, kept)).ShouldBeTrue();
        (await ExistsAsync(connection, NameOf(month))).ShouldBeTrue();
        (await ExistsAsync(connection, NameOf(month.AddMonths(1)))).ShouldBeTrue();
        await transaction.RollbackAsync();
    }

    [Test]
    public async Task R_SEC_17_the_function_ignores_the_date_style_and_time_zone_of_its_caller()
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var month = await CurrentMonthAsync(connection);
        var old = await CreatePartitionAsync(connection, month.AddMonths(-25));
        var kept = await CreatePartitionAsync(connection, month.AddMonths(-24));
        var next = NameOf(month.AddMonths(1));
        await ExecuteAsync(connection, $"DROP TABLE IF EXISTS {next}");
        // A caller whose dates read day first, in a zone 14 hours ahead of UTC.
        await ExecuteAsync(connection, "SET LOCAL DateStyle = 'SQL, DMY'; SET LOCAL TimeZone = 'Pacific/Kiritimati'");

        await ExecuteAsync(connection, "SELECT fn_activity_events_partitions()");

        (await ExistsAsync(connection, old)).ShouldBeFalse();
        (await ExistsAsync(connection, kept)).ShouldBeTrue();
        await ExecuteAsync(connection, "SET LOCAL DateStyle = 'ISO, YMD'; SET LOCAL TimeZone = 'UTC'");
        var from = month.AddMonths(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var to = month.AddMonths(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        (await BoundAsync(connection, next)).ShouldBe($"FOR VALUES FROM ('{from} 00:00:00+00') TO ('{to} 00:00:00+00')");
        await transaction.RollbackAsync();
    }

    [Test]
    public async Task R_SEC_17_the_function_searches_temporary_objects_last()
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT array_to_string(proconfig, ';') FROM pg_proc WHERE proname = 'fn_activity_events_partitions'", connection);

        ((string)(await command.ExecuteScalarAsync())!).ShouldBe("search_path=public, pg_temp");
    }

    [Test]
    public async Task R_SEC_17_the_application_roles_hold_no_privilege_on_a_partition()
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await ExecuteAsync(connection, "CREATE ROLE zengear_app NOLOGIN");
        // A default privilege would hand every new table to the role: the function must take it back from a partition.
        await ExecuteAsync(connection, "ALTER DEFAULT PRIVILEGES GRANT ALL ON TABLES TO zengear_app");
        var month = await CurrentMonthAsync(connection);
        var name = NameOf(month.AddMonths(1));

        await ExecuteAsync(connection, $"DROP TABLE {name}");
        await ExecuteAsync(connection, "SELECT fn_activity_events_partitions()");

        await using var command = new NpgsqlCommand(
            "SELECT has_table_privilege('zengear_app', @name, 'SELECT,INSERT,UPDATE,DELETE')", connection);
        command.Parameters.AddWithValue("name", name);
        ((bool)(await command.ExecuteScalarAsync())!).ShouldBeFalse();
        await transaction.RollbackAsync();
    }

    [Test]
    public async Task R_SEC_17_an_event_with_no_partition_fails_its_operation_and_changes_nothing()
    {
        var id = await TestUsers.InsertAsync("uid-staff");
        var before = Factory.Time.GetUtcNow();
        Factory.Time.AdjustTime(new DateTimeOffset(2019, 6, 15, 3, 0, 0, TimeSpan.Zero)); // no partition before 2026
        try
        {
            using var request = TestTokens.Get("/api/v1/admin/me",
                TestTokens.EmulatorToken("uid-staff", authTime: Factory.Time.GetUtcNow()));

            (await Client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        }
        finally
        {
            Factory.Time.AdjustTime(before);
        }

        (await TestUsers.LastLoginAtAsync(id)).ShouldBeNull();
        (await TestActivity.RowsAsync("auth.sign_in")).ShouldBeEmpty();
    }

    [Test]
    public async Task R_SEC_17_a_run_is_skipped_while_another_instance_holds_the_lock()
    {
        await using var holder = await TestRoles.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await ExecuteAsync(holder, $"SELECT pg_advisory_xact_lock({AdvisoryLockKeys.ActivityPartitions})");

        (await MaintainAsync()).ShouldBeFalse();

        await transaction.RollbackAsync();
        try
        {
            (await MaintainAsync()).ShouldBeTrue();
        }
        finally
        {
            // That run committed on the real clock, which drops the months 2 years old: the fixed months of the fake
            // clock come back, so that a later test still has the partition its events go to.
            await using var connection = await TestRoles.OpenAsync();
            for (var month = PostgresContainer.FirstActivityMonth; month <= PostgresContainer.LastActivityMonth; month = month.AddMonths(1))
            {
                await CreatePartitionAsync(connection, month);
            }
        }
    }

    [Test]
    public async Task R_SEC_17_the_job_maintains_the_partitions_in_its_start_before_the_permission_sync()
    {
        var order = Factory.HostedServiceOrder.ToList();
        order.IndexOf(typeof(ActivityPartitionJob)).ShouldBeGreaterThanOrEqualTo(0);
        order.IndexOf(typeof(ActivityPartitionJob)).ShouldBeLessThan(order.IndexOf(typeof(PermissionSyncJob)));

        // StartAsync returns only after its run: with the lock held elsewhere, that run has logged its skip by then.
        Factory.ActivityLogs.Clear();
        await using var holder = await TestRoles.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await ExecuteAsync(holder, $"SELECT pg_advisory_xact_lock({AdvisoryLockKeys.ActivityPartitions})");
        var job = ActivatorUtilities.CreateInstance<ActivityPartitionJob>(Factory.Services);

        await job.StartAsync(CancellationToken.None);
        await job.StopAsync(CancellationToken.None);

        Factory.ActivityLogs.Entries.ShouldContain(e => e.Message.Contains("another instance holds the lock"));
        await transaction.RollbackAsync();
    }

    private async Task<bool> MaintainAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ActivityPartitionService>().MaintainAsync(CancellationToken.None);
    }

    private static async Task<DateOnly> CurrentMonthAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand("SELECT date_trunc('month', now() AT TIME ZONE 'UTC')::date", connection);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return reader.GetFieldValue<DateOnly>(0);
    }

    private static string NameOf(DateOnly month) => $"activity_events_{month:yyyy_MM}";

    private static async Task<string> CreatePartitionAsync(NpgsqlConnection connection, DateOnly month)
    {
        var name = NameOf(month);
        var from = month.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var to = month.AddMonths(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await ExecuteAsync(connection,
            $"CREATE TABLE IF NOT EXISTS {name} PARTITION OF activity_events FOR VALUES FROM ('{from} 00:00+00') TO ('{to} 00:00+00')");
        return name;
    }

    private static async Task<string> BoundAsync(NpgsqlConnection connection, string name)
    {
        await using var command = new NpgsqlCommand(
            "SELECT pg_get_expr(relpartbound, oid) FROM pg_class WHERE relname = @name", connection);
        command.Parameters.AddWithValue("name", name);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<bool> ExistsAsync(NpgsqlConnection connection, string name)
    {
        await using var command = new NpgsqlCommand("SELECT to_regclass(@name) IS NOT NULL", connection);
        command.Parameters.AddWithValue("name", name);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Statements built from dates and constants of this class, never from input.</summary>
    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
