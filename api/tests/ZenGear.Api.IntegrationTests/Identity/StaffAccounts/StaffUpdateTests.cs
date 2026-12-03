using System.Net;
using Npgsql;
using Shouldly;
using ZenGear.Api.IntegrationTests.Infrastructure;

namespace ZenGear.Api.IntegrationTests.Identity.StaffAccounts;

/// <summary>PATCH /api/v1/admin/staff/{id} (STF-11, R-USR-20, R-USR-24) against PostgreSQL.</summary>
public class StaffUpdateTests : StaffEditTestBase
{
    private static object Body(string name = "Trần Thị Bình", string? joinedDate = "2026-10-15",
        string? workPhone = "0901234567") => new { name, joinedDate, workPhone };

    [Test]
    public async Task R_USR_20_admin_updates_name_work_phone_and_joined_date()
    {
        var etag = await ETagAsync(AdminUid, StaffId);

        var response = await PatchAsync(AdminUid, StaffId, Body("  Trần Thị Bình  ", "2026-10-15", "+84901234567"), etag);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.ShouldNotBe(etag);
        var body = await JsonAsync(response);
        body.GetProperty("name").GetString().ShouldBe("Trần Thị Bình");
        body.GetProperty("joinedDate").GetString().ShouldBe("2026-10-15");
        body.GetProperty("workPhone").GetString().ShouldBe("+84901234567");
        (await RowAsync(StaffId)).ShouldBe(new ProfileRow("Trần Thị Bình", new DateOnly(2026, 10, 15), "+84901234567", AdminId));
    }

    [Test]
    public async Task R_USR_20_null_work_phone_clears_it()
    {
        (await PatchAsync(AdminUid, StaffId, Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await PatchAsync(AdminUid, StaffId, Body(workPhone: null), "*");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RowAsync(StaffId)).WorkPhone.ShouldBeNull();
    }

    [Test]
    public async Task R_USR_24_update_keeps_employee_code_username_and_email()
    {
        var before = await IdentityAsync(StaffId);

        // A joined date of another year: the code keeps the year it was issued in (DEC-145 (3)).
        var response = await PatchAsync(AdminUid, StaffId, Body("Lê Văn Cường", "2025-03-01"), "*");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await IdentityAsync(StaffId)).ShouldBe(before);
        var body = await JsonAsync(response);
        body.GetProperty("employeeCode").GetString().ShouldBe(before.EmployeeCode);
        body.GetProperty("username").GetString().ShouldBe(before.Username);
        body.GetProperty("email").GetString().ShouldBe(before.Email);
    }

    [Test]
    public async Task R_USR_20_store_manager_updates_an_account_in_scope()
    {
        (await PatchAsync(ManagerUid, StaffId, Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task R_SEC_12_account_outside_scope_is_409_and_changes_nothing()
    {
        // IT Support manages Cashier and Warehouse Keeper only, not Store Manager (api/seed/01_roles.sql).
        var response = await PatchAsync(ItSupportUid, ManagerId, Body(), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-out-of-scope", "R-SEC-12");
        (await RowAsync(ManagerId)).Name.ShouldBe("Nguyễn Văn A");
    }

    [Test]
    public async Task R_TX_11_caller_without_admin_cannot_update_an_admin_account()
    {
        // Admin is a system role, in no manageable set (R-SEC-12): the account is out of scope.
        var response = await PatchAsync(ManagerUid, AdminId, Body(), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-out-of-scope", "R-SEC-12");
    }

    [Test]
    public async Task R_USR_20_own_account_is_409()
    {
        var admin = await PatchAsync(AdminUid, AdminId, Body(), "*");
        var manager = await PatchAsync(ManagerUid, ManagerId, Body(), "*");

        await admin.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/own-account-not-editable", "R-USR-20");
        await manager.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/own-account-not-editable", "R-USR-20");
        (await RowAsync(AdminId)).Name.ShouldBe("Nguyễn Văn A");
    }

    [Test]
    public async Task R_USR_20_disabled_account_details_stay_editable()
    {
        await ExecuteAsync("UPDATE users SET status = 'DISABLED' WHERE id = @id", StaffId);

        var response = await PatchAsync(ManagerUid, StaffId, Body(), "*");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(response)).GetProperty("status").GetString().ShouldBe("DISABLED");
    }

    [Test]
    public async Task R_USR_20_pending_account_is_editable_and_its_old_version_no_longer_approves()
    {
        var pendingId = await UserWithRoleAsync("uid-pending", CashierRole, "PENDING");
        var seen = await ETagAsync(AdminUid, pendingId);

        (await PatchAsync(ManagerUid, pendingId, Body(), seen)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var approve = await SendAsync(AdminUid, HttpMethod.Post, $"{Path}/{pendingId}/approve", null, seen);

        // The approver saw the data before the edit (DEC-140 (2)).
        await approve.ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "/problems/precondition-failed", null);
    }

    [Test]
    public async Task R_USR_03_anonymized_account_is_409()
    {
        var anonymizedId = await UserWithRoleAsync("uid-gone", CashierRole, "ANONYMIZED");

        var response = await PatchAsync(AdminUid, anonymizedId, Body(), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-anonymized", "R-USR-03");
    }

    [Test]
    public async Task R_USR_07_joined_date_after_left_date_is_409_and_changes_nothing()
    {
        await ExecuteAsync("UPDATE users SET status = 'DISABLED' WHERE id = @id", StaffId);
        await ExecuteAsync("UPDATE staff_profiles SET left_date = @value WHERE user_id = @id", StaffId, new DateOnly(2026, 11, 15));

        var response = await PatchAsync(AdminUid, StaffId, Body(joinedDate: "2026-11-20"), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/joined-date-after-left-date", "R-USR-07",
            ExpectedError.At("#/joinedDate", "JOINED_DATE_AFTER_LEFT_DATE"));
        (await RowAsync(StaffId)).JoinedDate.ShouldBe(JoinedDate);
    }

    [Test]
    public async Task R_USR_07_joined_date_equal_to_left_date_is_accepted()
    {
        await ExecuteAsync("UPDATE staff_profiles SET left_date = @value WHERE user_id = @id", StaffId, new DateOnly(2026, 11, 15));

        (await PatchAsync(AdminUid, StaffId, Body(joinedDate: "2026-11-15"), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("", "2026-10-15", null, "#/name", "NAME_REQUIRED")]
    [TestCase("123 456", "2026-10-15", null, "#/name", "NAME_NO_LETTER")]
    [TestCase("Trần Thị Bình", "1999-12-31", null, "#/joinedDate", "JOINED_DATE_OUT_OF_RANGE")]
    [TestCase("Trần Thị Bình", "2026-10-15", "12", "#/workPhone", "WORK_PHONE_INVALID")]
    public async Task R_USR_20_input_of_creation_is_checked_400(string name, string joinedDate, string? workPhone,
        string pointer, string code)
    {
        var response = await PatchAsync(AdminUid, StaffId, Body(name, joinedDate, workPhone), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At(pointer, code));
        (await RowAsync(StaffId)).Name.ShouldBe("Nguyễn Văn A");
    }

    [Test]
    public async Task R_USR_20_missing_joined_date_is_400()
    {
        var response = await PatchAsync(AdminUid, StaffId, new { name = "Trần Thị Bình" }, "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At("#/joinedDate", "JOINED_DATE_REQUIRED"));
    }

    [Test]
    public async Task R_USR_20_name_too_long_is_400()
    {
        var response = await PatchAsync(AdminUid, StaffId, Body(new string('a', 101)), "*");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, null,
            ExpectedError.At("#/name", "NAME_TOO_LONG"));
    }

    [Test]
    public async Task R_USR_20_without_if_match_is_428_and_a_stale_one_412()
    {
        var etag = await ETagAsync(AdminUid, StaffId);
        (await PatchAsync(AdminUid, StaffId, Body(), etag)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await (await PatchAsync(AdminUid, StaffId, Body("Lê Văn Cường"), null))
            .ShouldBeProblemAsync((HttpStatusCode)428, "/problems/if-match-required", null);
        await (await PatchAsync(AdminUid, StaffId, Body("Lê Văn Cường"), etag))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "/problems/precondition-failed", null);
        (await RowAsync(StaffId)).Name.ShouldBe("Trần Thị Bình");
    }

    [Test]
    public async Task Caller_without_staff_update_is_403()
    {
        await (await PatchAsync(CashierUid, StaffId, Body(), "*"))
            .ShouldBeForbiddenProblemAsync("/problems/permission-denied", "R-SEC-03");
    }

    [Test]
    public async Task Unknown_or_customer_id_is_404()
    {
        var customerId = await TestUsers.InsertAsync("uid-customer", isStaff: false);

        (await PatchAsync(AdminUid, Guid.NewGuid(), Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PatchAsync(AdminUid, customerId, Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task R_SEC_17_update_records_staff_updated_and_its_audit_rows()
    {
        (await PatchAsync(ManagerUid, StaffId, Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await TestActivity.RowsAsync()).ShouldBe([new ActivityRow("staff.updated", "staff", ManagerId, "user", StaffId, null)]);
        (await AuditCountAsync("users", StaffId)).ShouldBe(1);
        (await AuditCountAsync("staff_profiles", StaffId)).ShouldBe(1);
    }

    [Test]
    public async Task R_SEC_17_update_with_the_same_values_records_nothing()
    {
        (await PatchAsync(AdminUid, StaffId, Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var etag = await ETagAsync(AdminUid, StaffId);

        var response = await PatchAsync(AdminUid, StaffId, Body(), etag);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.ETag!.Tag.ShouldBe(etag);
        (await TestActivity.RowsAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task R_SEC_17_a_refused_update_records_nothing()
    {
        (await PatchAsync(ItSupportUid, ManagerId, Body(), "*")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await TestActivity.RowsAsync()).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> PatchAsync(string uid, Guid id, object body, string? ifMatch) =>
        SendAsync(uid, HttpMethod.Patch, $"{Path}/{id}", body, ifMatch);

    private sealed record ProfileRow(string Name, DateOnly? JoinedDate, string? WorkPhone, Guid? UpdatedBy);

    private static async Task<ProfileRow> RowAsync(Guid id)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT u.name, s.joined_date, s.work_phone, u.updated_by FROM users u JOIN staff_profiles s ON s.user_id = u.id WHERE u.id = @id",
            connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).ShouldBeTrue();
        return new ProfileRow(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetFieldValue<DateOnly>(1),
            reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetGuid(3));
    }

    private sealed record IdentityRow(string? EmployeeCode, string Username, string? Email);

    private static async Task<IdentityRow> IdentityAsync(Guid id)
    {
        await using var connection = await TestRoles.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT s.employee_code, s.username, u.email FROM users u JOIN staff_profiles s ON s.user_id = u.id WHERE u.id = @id",
            connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).ShouldBeTrue();
        return new IdentityRow(reader.IsDBNull(0) ? null : reader.GetString(0), reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2));
    }
}
