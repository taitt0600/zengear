using Shouldly;
using ZenGear.Data.Entities.Identity;
using ZenGear.Data.Entities.Identity.Enums;

namespace ZenGear.Services.Tests.Identity.StaffAccounts;

/// <summary><see cref="User.UpdateStaffDetails"/> and <see cref="User.ReplaceRoles"/> (STF-11).</summary>
public class StaffUpdateModelTests
{
    private static readonly DateTimeOffset Created = new(2026, 10, 1, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Created.AddDays(30);
    private static readonly DateOnly JoinedDate = new(2026, 10, 1);
    private static readonly Guid Creator = Guid.NewGuid();
    private static readonly Guid Editor = Guid.NewGuid();

    [Test]
    public void R_USR_20_update_trims_the_name_and_stamps_the_account_and_its_profile()
    {
        var user = NewStaff(out _);

        user.UpdateStaffDetails("  Trần Thị Bình ", new DateOnly(2026, 10, 15), "0907654321", Editor, Now).ShouldBeTrue();

        user.Name.ShouldBe("Trần Thị Bình");
        user.StaffProfile!.JoinedDate.ShouldBe(new DateOnly(2026, 10, 15));
        user.StaffProfile.WorkPhone.ShouldBe("0907654321");
        user.UpdatedBy.ShouldBe(Editor);
        user.UpdatedAt.ShouldBe(Now);
        user.StaffProfile.UpdatedBy.ShouldBe(Editor);
        user.StaffProfile.UpdatedAt.ShouldBe(Now);
    }

    [Test]
    public void R_USR_20_a_profile_change_alone_stamps_the_account_so_its_version_moves()
    {
        // DEC-140 (2): the version is the users row; a change of the work phone alone must still write it.
        var user = NewStaff(out _);

        user.UpdateStaffDetails("Nguyễn Văn An", JoinedDate, null, Editor, Now).ShouldBeTrue();

        user.StaffProfile!.WorkPhone.ShouldBeNull();
        user.UpdatedAt.ShouldBe(Now);
        user.UpdatedBy.ShouldBe(Editor);
    }

    [Test]
    public void R_USR_20_a_name_change_alone_leaves_the_profile_stamps()
    {
        var user = NewStaff(out _);

        user.UpdateStaffDetails("Nguyễn Văn Bình", JoinedDate, "0901234567", Editor, Now).ShouldBeTrue();

        user.UpdatedAt.ShouldBe(Now);
        user.StaffProfile!.UpdatedAt.ShouldBe(Created);
    }

    [Test]
    public void R_USR_20_the_same_values_change_nothing()
    {
        var user = NewStaff(out _);

        user.UpdateStaffDetails(" Nguyễn Văn An ", JoinedDate, "0901234567", Editor, Now).ShouldBeFalse();

        user.UpdatedBy.ShouldBe(Creator);
        user.UpdatedAt.ShouldBe(Created);
        user.StaffProfile!.UpdatedAt.ShouldBe(Created);
    }

    [Test]
    public void R_USR_24_update_never_changes_the_code_username_or_email()
    {
        var user = NewStaff(out _);

        user.UpdateStaffDetails("Lê Minh Châu", new DateOnly(2025, 3, 1), null, Editor, Now);

        user.StaffProfile!.EmployeeCode.ShouldBe("ZG260012");
        user.StaffProfile.Username.ShouldBe("AnNVZG260012");
        user.Email.ShouldBe("annvzg260012@zengear.test");
    }

    [Test]
    public void R_USR_07_a_joined_date_after_the_left_date_is_refused()
    {
        var user = NewStaff(out _);
        user.Disable(new DateOnly(2026, 11, 10), Creator, Created);

        Should.Throw<ArgumentException>(() =>
            user.UpdateStaffDetails("Nguyễn Văn An", new DateOnly(2026, 11, 11), "0901234567", Editor, Now));
        user.StaffProfile!.JoinedDate.ShouldBe(JoinedDate);

        user.UpdateStaffDetails("Nguyễn Văn An", new DateOnly(2026, 11, 10), "0901234567", Editor, Now).ShouldBeTrue();
    }

    [TestCase("")]
    [TestCase("   ")]
    public void R_USR_20_a_blank_name_throws(string name)
    {
        Should.Throw<ArgumentException>(() => NewStaff(out _).UpdateStaffDetails(name, JoinedDate, null, Editor, Now));
    }

    [Test]
    public void R_USR_03_an_anonymized_account_is_not_updated()
    {
        var user = NewStaff(out var cashier);
        typeof(User).GetProperty(nameof(User.Status))!.SetValue(user, UserStatus.Anonymized);

        Should.Throw<InvalidOperationException>(() => user.UpdateStaffDetails("Nguyễn Văn Bình", JoinedDate, null, Editor, Now));
        Should.Throw<InvalidOperationException>(() => user.ReplaceRoles([cashier], Editor, Now));
    }

    [Test]
    public void R_USR_20_replace_roles_adds_and_removes_and_stamps_the_account()
    {
        var user = NewStaff(out var cashier);
        var sales = NewRole(ScopingType.None);
        var warehouse = NewRole(ScopingType.None);

        user.ReplaceRoles([sales, warehouse, sales], Editor, Now).ShouldBeTrue();

        user.UserRoles.Select(ur => ur.RoleId).ShouldBe([sales.Id, warehouse.Id], ignoreOrder: true);
        user.UserRoles.ShouldNotContain(ur => ur.RoleId == cashier.Id);
        user.UserRoles.ShouldAllBe(ur => ur.CreatedBy == Editor && ur.CreatedAt == Now);
        user.UpdatedBy.ShouldBe(Editor);
        user.UpdatedAt.ShouldBe(Now);
    }

    [Test]
    public void R_USR_20_replace_roles_keeps_the_rows_of_roles_it_keeps()
    {
        var user = NewStaff(out var cashier);
        var kept = user.UserRoles.Single();

        user.ReplaceRoles([cashier, NewRole(ScopingType.None)], Editor, Now).ShouldBeTrue();

        user.UserRoles.ShouldContain(kept);
        kept.CreatedBy.ShouldBe(Creator);
    }

    [Test]
    public void R_USR_20_the_same_set_changes_nothing()
    {
        var user = NewStaff(out var cashier);

        user.ReplaceRoles([cashier, cashier], Editor, Now).ShouldBeFalse();

        user.UpdatedAt.ShouldBe(Created);
    }

    [Test]
    public void R_SEC_01_replace_roles_refuses_an_empty_set()
    {
        var user = NewStaff(out _);

        Should.Throw<ArgumentException>(() => user.ReplaceRoles([], Editor, Now));
        user.UserRoles.Count.ShouldBe(1);
    }

    [Test]
    public void R_USR_01_replace_roles_refuses_a_customer_role()
    {
        var user = NewStaff(out var cashier);

        Should.Throw<ArgumentException>(() => user.ReplaceRoles([cashier, NewRole(ScopingType.Self)], Editor, Now));
        user.UserRoles.Select(ur => ur.RoleId).ShouldBe([cashier.Id]);
    }

    [Test]
    public void R_USR_20_a_disabled_account_keeps_its_roles()
    {
        var user = NewStaff(out _);
        user.Disable(null, Creator, Created);

        Should.Throw<InvalidOperationException>(() => user.ReplaceRoles([NewRole(ScopingType.None)], Editor, Now));
    }

    [Test]
    public void R_USR_20_a_pending_account_takes_new_roles()
    {
        var cashier = NewRole(ScopingType.None);
        var user = User.CreatePendingStaff(Account() with { FirebaseUid = null }, [cashier], Creator, Created);

        user.ReplaceRoles([NewRole(ScopingType.None)], Editor, Now).ShouldBeTrue();
        user.UpdateStaffDetails("Nguyễn Văn Bình", JoinedDate, null, Editor, Now).ShouldBeTrue();
    }

    private static User NewStaff(out Role cashier)
    {
        cashier = NewRole(ScopingType.None);
        return User.CreateStaff(Account(), [cashier], Creator, Created);
    }

    private static StaffAccountData Account() =>
        new("uid-1", "Nguyễn Văn An", "annvzg260012@zengear.test", "ZG260012", "AnNVZG260012", JoinedDate, "0901234567",
            MustChangePassword: false);

    private static Role NewRole(ScopingType scope)
    {
        var role = (Role)Activator.CreateInstance(typeof(Role), nonPublic: true)!;
        typeof(Role).GetProperty(nameof(Role.Id))!.SetValue(role, Guid.NewGuid());
        typeof(Role).GetProperty(nameof(Role.ScopingType))!.SetValue(role, scope);
        return role;
    }
}
