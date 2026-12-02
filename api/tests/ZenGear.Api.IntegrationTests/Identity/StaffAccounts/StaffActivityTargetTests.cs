using System.Net;
using System.Text.Json;
using Npgsql;
using Shouldly;
using ZenGear.Api.IntegrationTests.Infrastructure;
using ZenGear.Services.Identity.Permissions;

namespace ZenGear.Api.IntegrationTests.Identity.StaffAccounts;

/// <summary>
/// The target of each event as its reader may see it (STF-13, DEC-158 (5), R-USR-14): the viewed account is
/// <c>self</c>; another account is named only to a holder of <c>staff.read</c>, never an Admin account to a reader without
/// the Admin role, otherwise hidden without id; a role is named by its current name; what no longer exists is deleted.
/// </summary>
public class StaffActivityTargetTests : IntegrationTestBase
{
    private const string AdminUid = "uid-admin";
    private const string ManagerUid = "uid-manager";
    private const string AuditorUid = "uid-auditor";
    private const string StaffUid = "uid-staff";
    private const string OtherUid = "uid-other";

    private static readonly DateTimeOffset Day = new(2026, 8, 10, 2, 0, 0, TimeSpan.Zero);
    private static readonly object August = new { from = "2026-08-01T00:00:00Z", to = "2026-09-01T00:00:00Z" };

    private Guid _adminId;
    private Guid _staffId;
    private Guid _otherId;
    private Guid _cashierRole;

    [SetUp]
    public async Task SeedAsync()
    {
        var adminRole = await TestRoles.InsertAsync("Admin", isSystemRole: true);
        var managerRole = await TestRoles.InsertAsync("Store Manager");
        var auditorRole = await TestRoles.InsertAsync("Auditor");
        _cashierRole = await TestRoles.InsertAsync("Cashier");
        foreach (var role in new[] { adminRole, managerRole, auditorRole })
        {
            await TestRoles.GrantAsync(role, PermissionKeys.StaffActivityRead);
        }

        // The auditor reads activity without staff.read.
        await TestRoles.GrantAsync(adminRole, PermissionKeys.StaffRead);
        await TestRoles.GrantAsync(managerRole, PermissionKeys.StaffRead);
        await TestRoles.ManageAsync(managerRole, _cashierRole);
        await TestRoles.ManageAsync(auditorRole, _cashierRole);

        _adminId = await UserAsync(AdminUid, adminRole, "Quản trị");
        await UserAsync(ManagerUid, managerRole, "Quản lý");
        await UserAsync(AuditorUid, auditorRole, "Kiểm soát");
        _staffId = await UserAsync(StaffUid, _cashierRole, "Thu ngân");
        _otherId = await UserAsync(OtherUid, _cashierRole, "Trần Thị B");
    }

    [Test]
    public async Task R_SEC_17_the_viewed_account_is_self()
    {
        await TestActivity.InsertAsync(Day, "account.name_changed", "account", _staffId, "user", _staffId);

        Target(await SingleAsync(ManagerUid)).ShouldBe(new TargetView("user", "self", _staffId, null));
    }

    [Test]
    public async Task R_SEC_17_another_account_is_named_to_a_holder_of_staff_read()
    {
        await TestActivity.InsertAsync(Day, "staff.restored", "staff", _staffId, "user", _otherId);

        Target(await SingleAsync(ManagerUid)).ShouldBe(new TargetView("user", "named", _otherId, "Trần Thị B"));
    }

    [Test]
    public async Task R_SEC_17_another_account_is_hidden_without_id_from_a_reader_without_staff_read()
    {
        await TestActivity.InsertAsync(Day, "staff.restored", "staff", _staffId, "user", _otherId);

        Target(await SingleAsync(AuditorUid)).ShouldBe(new TargetView("user", "hidden", null, null));
    }

    [Test]
    public async Task R_USR_14_an_admin_account_is_hidden_from_a_reader_without_the_admin_role()
    {
        // A row no use case writes yet (a cashier acting on an Admin account), inserted to prove the rule holds.
        await TestActivity.InsertAsync(Day, "staff.disabled", "staff", _staffId, "user", _adminId);

        Target(await SingleAsync(ManagerUid)).ShouldBe(new TargetView("user", "hidden", null, null));
        Target(await SingleAsync(AdminUid)).ShouldBe(new TargetView("user", "named", _adminId, "Quản trị"));
    }

    [Test]
    public async Task R_SEC_17_a_deleted_account_shows_as_deleted_without_id()
    {
        await TestActivity.InsertAsync(Day, "staff.rejected", "staff", _staffId, "user", Guid.CreateVersion7());

        Target(await SingleAsync(ManagerUid)).ShouldBe(new TargetView("user", "deleted", null, null));
    }

    [Test]
    public async Task R_SEC_17_a_role_is_named_by_its_current_name()
    {
        await TestActivity.InsertAsync(Day, "role.updated", "role", _staffId, "role", _cashierRole);
        await using (var connection = await TestRoles.OpenAsync())
        {
            await using var rename = new NpgsqlCommand("UPDATE roles SET name = 'Thu ngân ca tối' WHERE id = @id", connection);
            rename.Parameters.AddWithValue("id", _cashierRole);
            await rename.ExecuteNonQueryAsync();
        }

        Target(await SingleAsync(ManagerUid)).ShouldBe(new TargetView("role", "named", _cashierRole, "Thu ngân ca tối"));
    }

    [Test]
    public async Task R_SEC_17_a_deleted_role_keeps_the_name_its_deletion_recorded()
    {
        var gone = Guid.CreateVersion7();
        await TestActivity.InsertAsync(Day, "role.updated", "role", _staffId, "role", gone);
        await TestActivity.InsertAsync(Day.AddHours(1), "role.deleted", "role", _staffId, "role", gone,
            """{"roleName":"Ca đêm"}""");

        var items = (await PageAsync(ManagerUid)).GetProperty("items");

        Target(items[0]).ShouldBe(new TargetView("role", "deleted", null, "Ca đêm"));
        Target(items[1]).ShouldBe(new TargetView("role", "deleted", null, null));
    }

    [Test]
    public async Task R_SEC_17_a_sign_in_has_no_target()
    {
        await TestActivity.InsertAsync(Day, "auth.sign_in", "auth", _staffId);

        (await SingleAsync(ManagerUid)).GetProperty("target").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private sealed record TargetView(string Type, string Display, Guid? Id, string? Name);

    private static TargetView Target(JsonElement item)
    {
        var target = item.GetProperty("target");
        var id = target.GetProperty("id");
        var name = target.GetProperty("name");
        return new TargetView(target.GetProperty("type").GetString()!, target.GetProperty("display").GetString()!,
            id.ValueKind == JsonValueKind.Null ? null : id.GetGuid(), name.ValueKind == JsonValueKind.Null ? null : name.GetString());
    }

    private async Task<JsonElement> SingleAsync(string uid) =>
        (await PageAsync(uid)).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();

    private async Task<JsonElement> PageAsync(string uid)
    {
        var response = await Client.SearchAsync($"/api/v1/admin/staff/{_staffId}/activity/search", uid, August);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task<Guid> UserAsync(string uid, Guid roleId, string name)
    {
        var id = await TestUsers.InsertAsync(uid);
        await TestRoles.AssignAsync(id, roleId);
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE users SET name = @name WHERE id = @id", connection);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
        return id;
    }
}
