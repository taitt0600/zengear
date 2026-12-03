using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using ZenGear.Api.IntegrationTests.Infrastructure;
using ZenGear.Services.Identity.Permissions;

namespace ZenGear.Api.IntegrationTests.Identity.StaffAccounts;

/// <summary>
/// The accounts and roles of the tests of STF-11 (PATCH /staff/{id}, PUT /staff/{id}/roles): an Admin, a Store Manager
/// managing Store Manager, IT Support and Cashier, an IT Support managing Cashier only (the shape of the seed, R-SEC-12,
/// api/seed/01_roles.sql), and a Cashier account to edit.
/// </summary>
public abstract class StaffEditTestBase : IntegrationTestBase
{
    protected const string Path = "/api/v1/admin/staff";
    protected const string AdminUid = "uid-admin";
    protected const string ManagerUid = "uid-manager";
    protected const string ItSupportUid = "uid-itsupport";
    protected const string CashierUid = "uid-cashier";
    protected const string StaffUid = "uid-staff";
    protected static readonly DateOnly JoinedDate = new(2026, 10, 1);

    /// <summary>10:00 on 2026-11-30 in Asia/Ho_Chi_Minh.</summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);

    protected Guid AdminRole { get; private set; }

    protected Guid ManagerRole { get; private set; }

    protected Guid ItSupportRole { get; private set; }

    protected Guid CashierRole { get; private set; }

    protected Guid WarehouseRole { get; private set; }

    protected Guid AdminId { get; private set; }

    protected Guid ManagerId { get; private set; }

    protected Guid ItSupportId { get; private set; }

    protected Guid StaffId { get; private set; }

    [SetUp]
    public async Task SeedStaffAsync()
    {
        Factory.Auth.Reset();
        Factory.Time.AdjustTime(Now);

        AdminRole = await TestRoles.InsertAsync("Admin", isSystemRole: true);
        ManagerRole = await TestRoles.InsertAsync("Store Manager");
        ItSupportRole = await TestRoles.InsertAsync("IT Support");
        CashierRole = await TestRoles.InsertAsync("Cashier");
        WarehouseRole = await TestRoles.InsertAsync("Warehouse Keeper");
        foreach (var key in new[]
                 {
                     PermissionKeys.StaffRead, PermissionKeys.StaffUpdate, PermissionKeys.StaffCreate,
                     PermissionKeys.StaffApprove, PermissionKeys.StaffDisable,
                 })
        {
            await TestRoles.GrantAsync(AdminRole, key);
        }

        await TestRoles.GrantAsync(ManagerRole, PermissionKeys.StaffRead);
        await TestRoles.GrantAsync(ManagerRole, PermissionKeys.StaffUpdate);
        await TestRoles.GrantAsync(ItSupportRole, PermissionKeys.StaffRead);
        await TestRoles.GrantAsync(ItSupportRole, PermissionKeys.StaffUpdate);
        await TestRoles.ManageAsync(ManagerRole, ManagerRole, ItSupportRole, CashierRole, WarehouseRole);
        await TestRoles.ManageAsync(ItSupportRole, CashierRole, WarehouseRole);

        AdminId = await UserWithRoleAsync(AdminUid, AdminRole);
        ManagerId = await UserWithRoleAsync(ManagerUid, ManagerRole);
        ItSupportId = await UserWithRoleAsync(ItSupportUid, ItSupportRole);
        await UserWithRoleAsync(CashierUid, CashierRole);
        StaffId = await UserWithRoleAsync(StaffUid, CashierRole);
        await ExecuteAsync("UPDATE staff_profiles SET joined_date = @value WHERE user_id = @id", StaffId, JoinedDate);
    }

    protected static async Task<Guid> UserWithRoleAsync(string uid, Guid roleId, string status = "ACTIVE")
    {
        var id = await TestUsers.InsertAsync(uid, status);
        await TestRoles.AssignAsync(id, roleId);
        return id;
    }

    /// <summary>The account as <paramref name="uid"/> reads it, with its <c>ETag</c>.</summary>
    protected async Task<string> ETagAsync(string uid, Guid id)
    {
        using var request = TestTokens.Get($"{Path}/{id}", TestTokens.EmulatorToken(uid));
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return response.Headers.ETag!.Tag;
    }

    protected async Task<HttpResponseMessage> SendAsync(string uid, HttpMethod method, string path, object? body,
        string? ifMatch)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.EmulatorToken(uid));
        return await Client.SendAsync(request);
    }

    protected static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    protected static async Task ExecuteAsync(string sql, Guid id, object? value = null)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        if (value is not null)
        {
            command.Parameters.AddWithValue("value", value);
        }

        await command.ExecuteNonQueryAsync();
    }

    protected static async Task<long> ScalarAsync(string sql, Guid id)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The rows of <c>audit_logs</c> written on <paramref name="table"/> for the account (R-AUD-01): the rows the tests
    /// insert by SQL are not audited, so every row counted comes from the API.
    /// </summary>
    protected static Task<long> AuditCountAsync(string table, Guid id) =>
        ScalarAsync(
            $"SELECT count(*) FROM audit_logs WHERE table_name = '{table}' "
            + "AND (record_key ->> 'id' = @id::text OR record_key ->> 'user_id' = @id::text)", id);
}
