using System.Net;
using Npgsql;
using Shouldly;
using ZenGear.Api.IntegrationTests.Infrastructure;

namespace ZenGear.Api.IntegrationTests;

public class HealthTests : IntegrationTestBase
{
    [Test]
    public async Task Health_is_anonymous_and_reports_Healthy_when_database_is_reachable()
    {
        var response = await Client.GetAsync(new Uri("/health", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("Healthy");
    }

    // The partitions of the test database are those of 2026 and 2027 (PostgresContainer) and the current and next month
    // of the real clock: none in 2019, none in 2099 but the one a test creates.
    [Test]
    public async Task R_SEC_17_health_is_Unhealthy_when_the_current_month_has_no_activity_partition()
    {
        var (status, text) = await HealthAtAsync(new DateTimeOffset(2019, 6, 15, 3, 0, 0, TimeSpan.Zero));

        status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        text.ShouldBe("Unhealthy");
    }

    [Test]
    public async Task R_SEC_17_health_is_Degraded_when_the_next_month_has_no_activity_partition()
    {
        await ExecuteAsync("""
            CREATE TABLE activity_events_2099_12 PARTITION OF activity_events
            FOR VALUES FROM ('2099-12-01 00:00+00') TO ('2100-01-01 00:00+00')
            """);
        try
        {
            var (status, text) = await HealthAtAsync(new DateTimeOffset(2099, 12, 15, 3, 0, 0, TimeSpan.Zero));

            status.ShouldBe(HttpStatusCode.OK);
            text.ShouldBe("Degraded");
        }
        finally
        {
            await ExecuteAsync("DROP TABLE activity_events_2099_12");
        }
    }

    /// <summary>Statements of constants of this class, never built from input.</summary>
    private static async Task ExecuteAsync(string sql)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<(HttpStatusCode Status, string Text)> HealthAtAsync(DateTimeOffset now)
    {
        var before = Factory.Time.GetUtcNow();
        Factory.Time.AdjustTime(now);
        try
        {
            var response = await Client.GetAsync(new Uri("/health", UriKind.Relative));
            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            Factory.Time.AdjustTime(before);
        }
    }
}
