using System.Net.Http.Headers;
using System.Net.Http.Json;
using Npgsql;
using NpgsqlTypes;

namespace ZenGear.Api.IntegrationTests.Infrastructure;

/// <summary>A row of <c>activity_events</c> as the tests read it.</summary>
public sealed record ActivityRow(string Action, string Area, Guid? ActorUserId, string? TargetType, Guid? TargetId, string? Metadata);

/// <summary>
/// Inserts and reads <c>activity_events</c> with plain SQL, as the test superuser. Every request of a test records an
/// <c>auth.sign_in</c> of its caller at the time of the fake clock (its token carries a new <c>auth_time</c>), so the
/// reads filter by action, and the searches use a range that leaves those out. The events of one test share the time of
/// the fake clock, so the random part of their UUIDv7 orders them: compare them without order.
/// </summary>
public static class TestActivity
{
    public static async Task<Guid> InsertAsync(DateTimeOffset occurredAt, string action, string area, Guid? actor,
        string? targetType = null, Guid? targetId = null, string? metadata = null)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO activity_events (occurred_at, actor_user_id, action, area, target_type, target_id, metadata)
            VALUES (@at, @actor, @action, @area, @targetType, @targetId, @metadata)
            RETURNING id
            """,
            connection);
        command.Parameters.AddWithValue("at", occurredAt);
        command.Parameters.AddWithValue("actor", (object?)actor ?? DBNull.Value);
        command.Parameters.AddWithValue("action", action);
        command.Parameters.AddWithValue("area", area);
        command.Parameters.AddWithValue("targetType", (object?)targetType ?? DBNull.Value);
        command.Parameters.AddWithValue("targetId", (object?)targetId ?? DBNull.Value);
        command.Parameters.Add(new NpgsqlParameter("metadata", NpgsqlDbType.Jsonb) { Value = (object?)metadata ?? DBNull.Value });
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>The rows of <paramref name="actions"/> (every action but <c>auth.sign_in</c> when none is named), oldest first.</summary>
    public static async Task<List<ActivityRow>> RowsAsync(params string[] actions)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT action, area, actor_user_id, target_type, target_id, metadata::text FROM activity_events
            WHERE (cardinality(@actions) = 0 AND action <> 'auth.sign_in') OR action = ANY(@actions)
            ORDER BY occurred_at, id
            """,
            connection);
        command.Parameters.AddWithValue("actions", actions);
        await using var reader = await command.ExecuteReaderAsync();
        List<ActivityRow> rows = [];
        while (await reader.ReadAsync())
        {
            rows.Add(new ActivityRow(reader.GetString(0), reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2), reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetGuid(4), reader.IsDBNull(5) ? null : reader.GetString(5)));
        }

        return rows;
    }

    /// <summary>POST of a search body to <paramref name="path"/> as <paramref name="uid"/>.</summary>
    public static async Task<HttpResponseMessage> SearchAsync(this HttpClient client, string path, string uid, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative))
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.EmulatorToken(uid));
        return await client.SendAsync(request);
    }
}
