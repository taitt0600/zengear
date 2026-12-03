using System.Net;
using Npgsql;
using Shouldly;
using ZenGear.Api.IntegrationTests.Infrastructure;
using ZenGear.Services.Identity.Permissions;

namespace ZenGear.Api.IntegrationTests.Identity.StaffAccounts;

/// <summary>
/// PUT /api/v1/admin/staff/{id}/roles (STF-11, R-USR-20, R-SEC-12, R-TX-11, R-SEC-01, R-SEC-02) and the roles a holder
/// of <c>staff.update</c> may give (DEC-160), against PostgreSQL.
/// </summary>
public class StaffRolesUpdateTests : StaffEditTestBase
{
    private static object Body(params Guid[] roleIds) => new { roleIds };

    [Test]
    public async Task R_USR_20_admin_replaces_the_roles_adding_and_removing()
    {
        var etag = await ETagAsync(AdminUid, StaffId);

        var response = await PutRolesAsync(AdminUid, StaffId, Body(WarehouseRole, ItSupportRole), etag);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.ShouldNotBe(etag);
        (await JsonAsync(response)).GetProperty("roles").EnumerateArray().Select(r => r.GetProperty("name").GetString())
            .ShouldBe(["IT Support", "Warehouse Keeper"]);
        (await RolesOfAsync(StaffId)).ShouldBe([ItSupportRole, WarehouseRole], ignoreOrder: true);
    }

    [Test]
    public async Task R_SEC_12_store_manager_replaces_roles_within_its_scope()
    {
        (await PutRolesAsync(ManagerUid, StaffId, Body(CashierRole, WarehouseRole), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task R_SEC_12_role_outside_the_scope_is_409_and_changes_nothing()
    {
        // IT Support manages Cashier and Warehouse Keeper, not Store Manager (api/seed/01_roles.sql).
        var response = await PutRolesAsync(ItSupportUid, StaffId, Body(CashierRole, ManagerRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/role-out-of-scope", "R-SEC-12",
            ExpectedError.At("#/roleIds", "ROLE_OUT_OF_SCOPE"));
        (await RolesOfAsync(StaffId)).ShouldBe([CashierRole]);
    }

    [Test]
    public async Task R_SEC_12_account_outside_the_scope_is_409()
    {
        var response = await PutRolesAsync(ItSupportUid, ManagerId, Body(CashierRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-out-of-scope", "R-SEC-12");
        (await RolesOfAsync(ManagerId)).ShouldBe([ManagerRole]);
    }

    [Test]
    public async Task R_TX_11_caller_without_admin_cannot_give_the_admin_role()
    {
        var response = await PutRolesAsync(ManagerUid, StaffId, Body(CashierRole, AdminRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/admin-role-not-assignable", "R-TX-11",
            ExpectedError.At("#/roleIds", "ADMIN_ROLE_NOT_ASSIGNABLE"));
        (await RolesOfAsync(StaffId)).ShouldBe([CashierRole]);
    }

    [Test]
    public async Task R_TX_11_caller_without_admin_cannot_remove_the_admin_role()
    {
        // Admin is a system role, in no manageable set: an Admin account is out of the Store Manager's scope (R-SEC-12).
        var secondAdmin = await UserWithRoleAsync("uid-admin-2", AdminRole);
        await TestRoles.AssignAsync(secondAdmin, CashierRole);

        var response = await PutRolesAsync(ManagerUid, secondAdmin, Body(CashierRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-out-of-scope", "R-SEC-12");
        (await RolesOfAsync(secondAdmin)).ShouldBe([AdminRole, CashierRole], ignoreOrder: true);
    }

    [Test]
    public async Task R_TX_11_admin_gives_and_removes_the_admin_role()
    {
        (await PutRolesAsync(AdminUid, StaffId, Body(CashierRole, AdminRole), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PutRolesAsync(AdminUid, StaffId, Body(CashierRole), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await RolesOfAsync(StaffId)).ShouldBe([CashierRole]);
    }

    [Test]
    public async Task R_SEC_01_an_empty_set_is_409()
    {
        var response = await PutRolesAsync(AdminUid, StaffId, Body(), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/role-required", "R-SEC-01",
            ExpectedError.At("#/roleIds", "ROLE_REQUIRED"));
        (await RolesOfAsync(StaffId)).ShouldBe([CashierRole]);
    }

    [Test]
    public async Task R_USR_01_the_customer_role_is_409()
    {
        var customerRole = await TestRoles.InsertAsync("Customer", scopingType: "SELF", isSystemRole: true);

        var response = await PutRolesAsync(AdminUid, StaffId, Body(customerRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/role-not-for-staff", "R-USR-01",
            ExpectedError.At("#/roleIds", "ROLE_NOT_FOR_STAFF"));
    }

    [Test]
    public async Task Unknown_role_is_400_without_its_id()
    {
        var unknown = Guid.NewGuid();

        var response = await PutRolesAsync(AdminUid, StaffId, Body(CashierRole, unknown), "*");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At("#/roleIds", "ROLE_NOT_FOUND"));
        problem.GetRawText().ShouldNotContain(unknown.ToString());
    }

    [Test]
    public async Task R_USR_20_role_list_input_is_checked_400()
    {
        var missing = await PutRolesAsync(AdminUid, StaffId, new { }, "*");
        var tooMany = await PutRolesAsync(AdminUid, StaffId, Body([.. Enumerable.Range(0, 21).Select(_ => Guid.NewGuid())]), "*");
        var empty = await PutRolesAsync(AdminUid, StaffId, Body(Guid.Empty), "*");

        await missing.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At("#/roleIds", "ROLE_IDS_REQUIRED"));
        await tooMany.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At("#/roleIds", "ROLE_IDS_TOO_MANY"));
        await empty.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At("#/roleIds/0", "ROLE_ID_EMPTY"));
    }

    [Test]
    public async Task R_USR_20_disabled_account_keeps_its_roles_409()
    {
        await ExecuteAsync("UPDATE users SET status = 'DISABLED' WHERE id = @id", StaffId);

        var response = await PutRolesAsync(AdminUid, StaffId, Body(WarehouseRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/roles-of-disabled-account", "R-USR-20");
        (await RolesOfAsync(StaffId)).ShouldBe([CashierRole]);
    }

    [Test]
    public async Task R_SEC_12_disabled_account_outside_the_scope_is_out_of_scope_not_disabled()
    {
        // The scope comes before the status, as for PATCH: the caller learns nothing of an account it does not manage.
        await ExecuteAsync("UPDATE users SET status = 'DISABLED' WHERE id = @id", ManagerId);

        var response = await PutRolesAsync(ItSupportUid, ManagerId, Body(CashierRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-out-of-scope", "R-SEC-12");
    }

    [Test]
    public async Task R_USR_20_own_account_is_409()
    {
        var response = await PutRolesAsync(ManagerUid, ManagerId, Body(ManagerRole, CashierRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/own-account-not-editable", "R-USR-20");
    }

    [Test]
    public async Task R_USR_03_anonymized_account_is_409()
    {
        var anonymizedId = await UserWithRoleAsync("uid-gone", CashierRole, "ANONYMIZED");

        var response = await PutRolesAsync(AdminUid, anonymizedId, Body(WarehouseRole), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-anonymized", "R-USR-03");
    }

    [Test]
    public async Task R_USR_20_pending_account_roles_are_editable()
    {
        var pendingId = await UserWithRoleAsync("uid-pending", CashierRole, "PENDING");

        var response = await PutRolesAsync(ManagerUid, pendingId, Body(WarehouseRole), "*");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(response)).GetProperty("status").GetString().ShouldBe("PENDING");
    }

    [Test]
    public async Task R_SEC_07_new_roles_apply_from_the_next_request()
    {
        await TestRoles.GrantAsync(WarehouseRole, PermissionKeys.StaffRead);
        (await PermissionsOfAsync(StaffUid)).ShouldNotContain(PermissionKeys.StaffRead);

        (await PutRolesAsync(AdminUid, StaffId, Body(WarehouseRole), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await PermissionsOfAsync(StaffUid)).ShouldContain(PermissionKeys.StaffRead);
    }

    [Test]
    public async Task R_SEC_02_two_admins_removing_each_other_keep_one_active_admin()
    {
        // The two Admins below are the only ACTIVE holders of Admin, each with a second role so that R-SEC-01 holds.
        await TestRoles.AssignAsync(AdminId, CashierRole);
        var secondAdmin = await UserWithRoleAsync("uid-admin-2", AdminRole);
        await TestRoles.AssignAsync(secondAdmin, CashierRole);
        // Records the sign-in of both first, so that their requests below write nothing to their own rows.
        (await PermissionsOfAsync(AdminUid)).ShouldContain(PermissionKeys.StaffUpdate);
        (await PermissionsOfAsync("uid-admin-2")).ShouldContain(PermissionKeys.StaffUpdate);

        var responses = await Task.WhenAll(
            PutRolesAsync(AdminUid, secondAdmin, Body(CashierRole), "*"),
            PutRolesAsync("uid-admin-2", AdminId, Body(CashierRole), "*"));

        // One wins; the other is refused at its commit by the R-SEC-02 trigger (409 last-admin-role), or, when it starts
        // after the first commit, as a caller without the Admin role (409 R-TX-11, or 403 without staff.update).
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Forbidden).ShouldBe(1);
        (await ScalarAsync(
            """
            SELECT count(*) FROM users u JOIN user_roles ur ON ur.user_id = u.id
            WHERE u.status = 'ACTIVE' AND ur.role_id = @id
            """, AdminRole)).ShouldBe(1);
    }

    [Test]
    public async Task R_SEC_02_last_active_admin_refusal_at_commit_is_409_on_the_roles()
    {
        // The caller removes Admin from the second Admin while another transaction disables the caller. That transaction
        // holds the Admin role row, which the deferred trigger locks at the request's commit (fn_user_roles_last_admin),
        // and commits once the request waits on it: the trigger then finds no ACTIVE Admin left. This pins the trigger's
        // check at the commit; the real disable takes no lock on the role row, and its own side of the race is
        // StaffStatusTests.R_SEC_02_disabling_the_other_admin_while_the_caller_loses_the_admin_role_is_409.
        await TestRoles.AssignAsync(AdminId, CashierRole);
        var secondAdmin = await UserWithRoleAsync("uid-admin-2", AdminRole);
        await TestRoles.AssignAsync(secondAdmin, CashierRole);
        // Records the caller's sign-in first, so that the request writes nothing to the row the other transaction holds.
        (await PermissionsOfAsync(AdminUid)).ShouldContain(PermissionKeys.StaffUpdate);
        await using var other = await TestRoles.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using (var disableCaller = new NpgsqlCommand(
            "SELECT 1 FROM roles WHERE id = @role FOR UPDATE; UPDATE users SET status = 'DISABLED' WHERE id = @id",
            other, transaction))
        {
            disableCaller.Parameters.AddWithValue("role", AdminRole);
            disableCaller.Parameters.AddWithValue("id", AdminId);
            await disableCaller.ExecuteNonQueryAsync();
        }

        var request = PutRolesAsync(AdminUid, secondAdmin, Body(CashierRole), "*");
        await TestLocks.WaitForALockWaitAsync();
        await transaction.CommitAsync();
        var response = await request;

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/last-admin-role", "R-SEC-02",
            ExpectedError.At("#/roleIds", "LAST_ADMIN_ROLE"));
        (await RolesOfAsync(secondAdmin)).ShouldBe([AdminRole, CashierRole], ignoreOrder: true);
        (await TestActivity.RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task R_SEC_17_a_roles_change_records_staff_roles_changed_and_its_audit_rows()
    {
        await TestRoles.AssignAsync(StaffId, WarehouseRole);

        (await PutRolesAsync(ManagerUid, StaffId, Body(CashierRole, ItSupportRole), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await TestActivity.RowsAsync()).ShouldBe(
            [new ActivityRow("staff.roles_changed", "staff", ManagerId, "user", StaffId, null)]);
        // One role added and one removed (R-AUD-01).
        (await AuditCountAsync("user_roles", StaffId)).ShouldBe(2);
    }

    [Test]
    public async Task R_SEC_17_the_same_set_records_nothing_and_keeps_the_version()
    {
        var etag = await ETagAsync(AdminUid, StaffId);

        var response = await PutRolesAsync(AdminUid, StaffId, Body(CashierRole, CashierRole), etag);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.ShouldBe(etag);
        (await TestActivity.RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task R_USR_20_without_if_match_is_428_and_a_stale_one_412()
    {
        var etag = await ETagAsync(AdminUid, StaffId);
        (await PutRolesAsync(AdminUid, StaffId, Body(WarehouseRole), etag)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await (await PutRolesAsync(AdminUid, StaffId, Body(CashierRole), null))
            .ShouldBeProblemAsync((HttpStatusCode)428, "/problems/if-match-required", null);
        await (await PutRolesAsync(AdminUid, StaffId, Body(CashierRole), etag))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "/problems/precondition-failed", null);
        (await RolesOfAsync(StaffId)).ShouldBe([WarehouseRole]);
    }

    [Test]
    public async Task Caller_without_staff_update_is_403_and_unknown_id_404()
    {
        await (await PutRolesAsync(CashierUid, StaffId, Body(CashierRole), "*"))
            .ShouldBeForbiddenProblemAsync("/problems/permission-denied", "R-SEC-03");
        (await PutRolesAsync(AdminUid, Guid.NewGuid(), Body(CashierRole), "*")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task R_SEC_12_assignable_roles_answer_a_holder_of_staff_update_without_staff_create()
    {
        // DEC-160: the Store Manager holds staff.update, not staff.create, and gets its manageable set by name.
        var response = await GetAsync(ManagerUid, $"{Path}/assignable-roles");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(response)).GetProperty("items").EnumerateArray().Select(r => r.GetProperty("name").GetString())
            .ShouldBe(["Cashier", "IT Support", "Store Manager", "Warehouse Keeper"]);
    }

    private Task<HttpResponseMessage> PutRolesAsync(string uid, Guid id, object body, string? ifMatch) =>
        SendAsync(uid, HttpMethod.Put, $"{Path}/{id}/roles", body, ifMatch);

    private async Task<HttpResponseMessage> GetAsync(string uid, string path)
    {
        using var request = TestTokens.Get(path, TestTokens.EmulatorToken(uid));
        return await Client.SendAsync(request);
    }

    private async Task<List<string>> PermissionsOfAsync(string uid)
    {
        using var response = await GetAsync(uid, "/api/v1/admin/me");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return [.. (await JsonAsync(response)).GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!)];
    }

    private static async Task<List<Guid>> RolesOfAsync(Guid id)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT role_id FROM user_roles WHERE user_id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        List<Guid> roles = [];
        while (await reader.ReadAsync())
        {
            roles.Add(reader.GetGuid(0));
        }

        return roles;
    }
}
