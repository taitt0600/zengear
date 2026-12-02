using System.Net;
using System.Text.Json;
using Shouldly;
using ZenGear.Api.IntegrationTests.Infrastructure;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Common.Validators;
using ZenGear.Services.Identity.Permissions;

namespace ZenGear.Api.IntegrationTests.Identity.StaffAccounts;

/// <summary>
/// POST /api/v1/admin/staff/{id}/activity/search and /api/v1/admin/me/activity/search (STF-13, R-SEC-17, R-SEC-12,
/// R-USR-14, DEC-134 (2), DEC-158). The events are inserted in August 2026; the sign-ins every request records fall on
/// the fake clock's day, outside the range searched.
/// </summary>
public class StaffActivityTests : IntegrationTestBase
{
    private const string AdminUid = "uid-admin";
    private const string ManagerUid = "uid-manager";
    private const string StaffUid = "uid-staff";
    private const string OtherUid = "uid-other";
    private const string CustomerUid = "uid-customer";

    private static readonly DateTimeOffset Day = new(2026, 8, 10, 2, 0, 0, TimeSpan.Zero);
    private static readonly object August = new { from = "2026-08-01T00:00:00Z", to = "2026-09-01T00:00:00Z" };

    private Guid _adminId;
    private Guid _managerId;
    private Guid _staffId;
    private Guid _otherId;
    private Guid _cashierRole;

    [SetUp]
    public async Task SeedAsync()
    {
        var adminRole = await TestRoles.InsertAsync("Admin", isSystemRole: true);
        var managerRole = await TestRoles.InsertAsync("Store Manager");
        _cashierRole = await TestRoles.InsertAsync("Cashier");
        var customerRole = await TestRoles.InsertAsync("Customer", scopingType: "SELF", isSystemRole: true);
        foreach (var role in new[] { adminRole, managerRole })
        {
            await TestRoles.GrantAsync(role, PermissionKeys.StaffActivityRead);
            await TestRoles.GrantAsync(role, PermissionKeys.StaffRead);
        }

        await TestRoles.ManageAsync(managerRole, managerRole, _cashierRole);

        _adminId = await UserAsync(AdminUid, adminRole);
        _managerId = await UserAsync(ManagerUid, managerRole);
        _staffId = await UserAsync(StaffUid, _cashierRole);
        _otherId = await UserAsync(OtherUid, _cashierRole);
        await TestRoles.AssignAsync(await TestUsers.InsertAsync(CustomerUid, isStaff: false), customerRole);
    }

    [Test]
    public async Task R_SEC_17_all_returns_what_the_account_did_and_what_was_done_on_it_newest_first()
    {
        var by = await TestActivity.InsertAsync(Day, "account.name_changed", "account", _staffId, "user", _staffId);
        var on = await TestActivity.InsertAsync(Day.AddHours(1), "staff.disabled", "staff", _managerId, "user", _staffId);
        var done = await TestActivity.InsertAsync(Day.AddHours(2), "staff.restored", "staff", _staffId, "user", _otherId);
        await TestActivity.InsertAsync(Day.AddHours(3), "staff.disabled", "staff", _managerId, "user", _otherId);

        var page = await PageAsync(ManagerUid, _staffId, August);

        Ids(page).ShouldBe([done, on, by]);
        page.GetProperty("nextCursor").ValueKind.ShouldBe(JsonValueKind.Null);
        var first = page.GetProperty("items")[0];
        first.GetProperty("action").GetString().ShouldBe("staff.restored");
        first.GetProperty("area").GetString().ShouldBe("staff");
        first.GetProperty("occurredAt").GetDateTimeOffset().ShouldBe(Day.AddHours(2));
    }

    [Test]
    public async Task R_SEC_17_scope_by_and_on_split_the_events()
    {
        var by = await TestActivity.InsertAsync(Day, "staff.restored", "staff", _staffId, "user", _otherId);
        var on = await TestActivity.InsertAsync(Day.AddHours(1), "staff.disabled", "staff", _managerId, "user", _staffId);

        Ids(await PageAsync(ManagerUid, _staffId, Body(scope: "by"))).ShouldBe([by]);
        Ids(await PageAsync(ManagerUid, _staffId, Body(scope: "on"))).ShouldBe([on]);
    }

    [Test]
    public async Task R_SEC_17_actions_and_areas_filter_the_events()
    {
        var signIn = await TestActivity.InsertAsync(Day, "auth.sign_in", "auth", _staffId);
        var name = await TestActivity.InsertAsync(Day.AddHours(1), "account.name_changed", "account", _staffId, "user", _staffId);
        var password = await TestActivity.InsertAsync(Day.AddHours(2), "account.password_changed", "account", _staffId, "user", _staffId);

        Ids(await PageAsync(ManagerUid, _staffId, Body(areas: ["account"]))).ShouldBe([password, name]);
        Ids(await PageAsync(ManagerUid, _staffId, Body(actions: ["auth.sign_in", "account.name_changed"]))).ShouldBe([name, signIn]);
        Ids(await PageAsync(ManagerUid, _staffId, Body(actions: ["auth.sign_in", "auth.sign_in"], areas: ["auth", "auth"])))
            .ShouldBe([signIn]);
    }

    [Test]
    public async Task R_SEC_17_from_is_included_and_to_is_excluded()
    {
        var atFrom = await TestActivity.InsertAsync(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero), "auth.sign_in", "auth", _staffId);
        await TestActivity.InsertAsync(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), "auth.sign_in", "auth", _staffId);
        await TestActivity.InsertAsync(new DateTimeOffset(2026, 7, 31, 23, 59, 59, TimeSpan.Zero), "auth.sign_in", "auth", _staffId);

        Ids(await PageAsync(ManagerUid, _staffId, August)).ShouldBe([atFrom]);
    }

    [Test]
    public async Task R_SEC_17_a_range_with_another_offset_is_the_same_instants()
    {
        // 2026-08-01T07:00+07:00 is 2026-08-01T00:00Z: Npgsql writes only offset zero to timestamptz.
        var atFrom = await TestActivity.InsertAsync(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero), "auth.sign_in", "auth", _staffId);
        await TestActivity.InsertAsync(new DateTimeOffset(2026, 7, 31, 23, 59, 59, TimeSpan.Zero), "auth.sign_in", "auth", _staffId);

        Ids(await PageAsync(ManagerUid, _staffId, new { from = "2026-08-01T07:00:00+07:00", to = "2026-09-01T07:00:00+07:00" }))
            .ShouldBe([atFrom]);
    }

    [Test]
    public async Task R_SEC_17_pages_follow_the_cursor_without_gap_or_overlap()
    {
        // Two events share their time: the id orders them, so the cursor cuts between them without losing one.
        List<Guid> inserted = [];
        foreach (var hours in new[] { 0, 1, 1, 2, 3 })
        {
            inserted.Add(await TestActivity.InsertAsync(Day.AddHours(hours), "auth.sign_in", "auth", _staffId));
        }

        List<Guid> seen = [];
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await PageAsync(ManagerUid, _staffId, Body(cursor: cursor, pageSize: 2));
            seen.AddRange(Ids(page));
            cursor = page.GetProperty("nextCursor").GetString();
            pages++;
        }
        while (cursor is not null && pages < 5);

        pages.ShouldBe(3);
        seen.Count.ShouldBe(5);
        seen.ShouldBe(seen.Distinct());
        seen.ShouldBe(inserted, ignoreOrder: true);
    }

    [Test]
    public async Task R_SEC_17_reading_the_activity_needs_its_permission()
    {
        var response = await Client.SearchAsync(StaffPath(_otherId), StaffUid, August);

        await response.ShouldBeForbiddenProblemAsync("/problems/permission-denied", "R-SEC-03");
    }

    [Test]
    public async Task R_SEC_17_an_unknown_account_is_404()
    {
        (await Client.SearchAsync(StaffPath(Guid.CreateVersion7()), ManagerUid, August)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task R_USR_14_an_admin_account_is_404_to_a_reader_without_the_admin_role()
    {
        await TestActivity.InsertAsync(Day, "auth.sign_in", "auth", _adminId);

        (await Client.SearchAsync(StaffPath(_adminId), ManagerUid, August)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Ids(await PageAsync(AdminUid, _adminId, August)).Count.ShouldBe(1);
    }

    [Test]
    public async Task R_SEC_12_an_account_outside_the_manageable_set_is_409()
    {
        await TestRoles.AssignAsync(_staffId, await TestRoles.InsertAsync("Night Shift"));

        var response = await Client.SearchAsync(StaffPath(_staffId), ManagerUid, August);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/account-out-of-scope", "R-SEC-12");
    }

    [Test]
    public async Task R_SEC_17_a_range_longer_than_92_days_is_400()
    {
        var response = await Client.SearchAsync(StaffPath(_staffId), ManagerUid,
            new { from = "2026-06-01T00:00:00Z", to = "2026-09-02T00:00:00Z" });

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, ActivitySearchRequestValidator.RuleId,
            ExpectedError.At("#/to", ActivitySearchRequestValidator.RangeTooLong));
    }

    [Test]
    public async Task R_SEC_17_a_missing_range_and_a_page_size_too_large_are_400()
    {
        var response = await Client.SearchAsync(StaffPath(_staffId), ManagerUid, new { pageSize = 101 });

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, ProblemAssertions.ValidationType, ActivitySearchRequestValidator.RuleId,
            ExpectedError.At("#/from", ActivitySearchRequestValidator.FromRequired),
            ExpectedError.At("#/to", ActivitySearchRequestValidator.ToRequired),
            ExpectedError.At("#/pageSize", PageRequestValidator.PageSizeOutOfRange));
    }

    [Test]
    public async Task R_SEC_17_an_unknown_action_is_400()
    {
        var response = await Client.SearchAsync(StaffPath(_staffId), ManagerUid, Body(actions: ["order.created"]));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task R_SEC_17_a_staff_member_reads_their_own_activity_without_the_permission()
    {
        var own = await TestActivity.InsertAsync(Day, "account.password_changed", "account", _staffId, "user", _staffId);
        await TestActivity.InsertAsync(Day, "auth.sign_in", "auth", _otherId);

        var response = await Client.SearchAsync(MePath, StaffUid, August);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await JsonAsync(response);
        Ids(page).ShouldBe([own]);
        page.GetProperty("items")[0].GetProperty("target").GetProperty("display").GetString().ShouldBe("self");
    }

    [Test]
    public async Task R_SEC_17_a_customer_has_no_activity_log()
    {
        var response = await Client.SearchAsync(MePath, CustomerUid, August);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "/problems/staff-account-required", "R-SEC-17");
        (await TestActivity.RowsAsync("auth.sign_in")).ShouldBeEmpty();
    }

    private const string MePath = "/api/v1/admin/me/activity/search";

    private static string StaffPath(Guid id) => $"/api/v1/admin/staff/{id}/activity/search";

    private static object Body(string scope = "all", string[]? actions = null, string[]? areas = null, string? cursor = null,
        int pageSize = 50) =>
        new { from = "2026-08-01T00:00:00Z", to = "2026-09-01T00:00:00Z", scope, actions, areas, cursor, pageSize };

    private async Task<JsonElement> PageAsync(string uid, Guid id, object body)
    {
        var response = await Client.SearchAsync(StaffPath(id), uid, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await JsonAsync(response);
    }

    private static List<Guid> Ids(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<Guid> UserAsync(string uid, Guid roleId)
    {
        var id = await TestUsers.InsertAsync(uid);
        await TestRoles.AssignAsync(id, roleId);
        return id;
    }
}
