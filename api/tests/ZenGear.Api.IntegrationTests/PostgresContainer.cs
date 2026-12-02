using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using ZenGear.Data;

namespace ZenGear.Api.IntegrationTests;

/// <summary>
/// One PostgreSQL 18 container for the whole test assembly. The database <c>zengear</c> is created
/// by <c>db/zengear_01_database.sql</c> (Vietnamese ICU collation, timezone UTC), as in every environment,
/// then migrated once.
/// </summary>
[SetUpFixture]
public sealed class PostgresContainer
{
    private static PostgreSqlContainer? _container;

    public static string ConnectionString { get; private set; } = string.Empty;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        _container = new PostgreSqlBuilder("postgres:18").Build();
        await _container.StartAsync();

        var serverDatabase = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = "postgres" };
        await RunScriptAsync(serverDatabase.ConnectionString, Path.Combine(AppContext.BaseDirectory, "db", "zengear_01_database.sql"));

        ConnectionString = new NpgsqlConnectionStringBuilder(serverDatabase.ConnectionString) { Database = "zengear" }.ConnectionString;

        // Before any API host starts: the startup permission sync needs the tables.
        var options = new DbContextOptionsBuilder<ZenGearDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ZenGearDbContext(options);
        await db.Database.MigrateAsync();
        await CreateActivityPartitionsAsync(db);
    }

    /// <summary>The first and last months whose <c>activity_events</c> partitions the tests need.</summary>
    public static readonly DateOnly FirstActivityMonth = new(2026, 1, 1);

    public static readonly DateOnly LastActivityMonth = new(2027, 12, 1);

    /// <summary>
    /// The events of the tests take the time of the fake clock (2026-09-29, moved by some tests to other days of 2026 and
    /// 2027), while the migration's call of <c>fn_activity_events_partitions</c> creates only the current and the next
    /// month of the real clock. So every month the fake clock may take gets its partition here, as the test superuser;
    /// <c>ZenGearApiFactory</c> removes <c>ActivityPartitionJob</c>, whose real clock would drop them two years on.
    /// </summary>
    private static async Task CreateActivityPartitionsAsync(ZenGearDbContext db)
    {
        for (var month = FirstActivityMonth; month <= LastActivityMonth; month = month.AddMonths(1))
        {
            var name = $"activity_events_{month:yyyy_MM}";
            var from = month.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var to = month.AddMonths(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            // Names and bounds are built from the dates above, never from input.
            var sql = $"CREATE TABLE IF NOT EXISTS {name} PARTITION OF activity_events "
                + $"FOR VALUES FROM ('{from} 00:00+00') TO ('{to} 00:00+00')";
            await db.Database.ExecuteSqlRawAsync(sql);
        }
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>
    /// Runs each statement on its own: CREATE DATABASE and DROP DATABASE cannot run inside a
    /// multi-statement batch or a transaction.
    /// </summary>
    private static async Task RunScriptAsync(string connectionString, string path)
    {
        var lines = await File.ReadAllLinesAsync(path);
        var sql = string.Join('\n', lines.Where(line => !line.TrimStart().StartsWith("--", StringComparison.Ordinal)));
        var statements = sql.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        foreach (var statement in statements)
        {
            await using var command = new NpgsqlCommand(statement, connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
