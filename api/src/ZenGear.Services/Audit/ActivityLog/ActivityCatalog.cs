using System.Collections.Frozen;
using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// The actions the activity log records and the area of each, the group of the action (R-SEC-17, DEC-134 (1),
/// DEC-158 (4)), in one place like <c>PermissionCatalog</c>. Each feature adds its actions to
/// <see cref="ActivityAction"/> and here.
/// </summary>
public static class ActivityCatalog
{
    private static readonly FrozenDictionary<ActivityAction, ActivityArea> Areas = new Dictionary<ActivityAction, ActivityArea>
    {
        [ActivityAction.AuthSignIn] = ActivityArea.Auth,
        [ActivityAction.AccountNameChanged] = ActivityArea.Account,
        [ActivityAction.AccountPasswordChanged] = ActivityArea.Account,
        [ActivityAction.StaffCreated] = ActivityArea.Staff,
        [ActivityAction.StaffApproved] = ActivityArea.Staff,
        [ActivityAction.StaffRejected] = ActivityArea.Staff,
        [ActivityAction.StaffWithdrawn] = ActivityArea.Staff,
        [ActivityAction.StaffDisabled] = ActivityArea.Staff,
        [ActivityAction.StaffRestored] = ActivityArea.Staff,
        [ActivityAction.StaffUpdated] = ActivityArea.Staff,
        [ActivityAction.StaffRolesChanged] = ActivityArea.Staff,
        [ActivityAction.RoleCreated] = ActivityArea.Role,
        [ActivityAction.RoleUpdated] = ActivityArea.Role,
        [ActivityAction.RoleDeleted] = ActivityArea.Role,
    }.ToFrozenDictionary();

    /// <summary>The area of <paramref name="action"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An action missing from the catalog.</exception>
    public static ActivityArea AreaOf(ActivityAction action) =>
        Areas.TryGetValue(action, out var area)
            ? area
            : throw new ArgumentOutOfRangeException(nameof(action), action, "The action has no area in ActivityCatalog.");
}
