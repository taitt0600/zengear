using Npgsql;
using NpgsqlTypes;

namespace ZenGear.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Waits for a request to block on a lock of the test database, so that a test can let a competing transaction go on
/// at the moment that matters (a row lock, a counter row, a role row checked at the commit).
/// </summary>
public static class TestLocks
{
    /// <summary>
    /// Waits, at most 10 s, until a session of the test database waits on a lock; with <paramref name="queryFragment"/>,
    /// a session whose current query contains it. Throws <see cref="TimeoutException"/> otherwise, which also fails a
    /// test from inside a fake of an external system.
    /// </summary>
    public static async Task WaitForALockWaitAsync(string? queryFragment = null)
    {
        await using var connection = await TestRoles.OpenAsync();
        for (var attempt = 0; attempt < 200; attempt++)
        {
            await using var command = new NpgsqlCommand(
                """
                SELECT count(*) FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND datname = current_database()
                  AND (@fragment IS NULL OR strpos(query, @fragment) > 0)
                """,
                connection);
            command.Parameters.Add(new NpgsqlParameter("fragment", NpgsqlDbType.Text)
            {
                Value = (object?)queryFragment ?? DBNull.Value,
            });
            if ((long)(await command.ExecuteScalarAsync())! > 0)
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("No session of the test database waited on a lock within 10 seconds.");
    }
}
