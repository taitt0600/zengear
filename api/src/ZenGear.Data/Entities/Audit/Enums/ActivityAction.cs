using System.Text.Json.Serialization;

namespace ZenGear.Data.Entities.Audit.Enums;

/// <summary>
/// <c>activity_events.action</c>: the operations the activity log records (ActivityCatalog, R-SEC-17, DEC-134,
/// DEC-158 (4)). Each feature adds its own; the area of each is in <c>ActivityCatalog</c>.
/// </summary>
public enum ActivityAction
{
    [JsonStringEnumMemberName("auth.sign_in")]
    AuthSignIn,

    [JsonStringEnumMemberName("account.name_changed")]
    AccountNameChanged,

    [JsonStringEnumMemberName("account.password_changed")]
    AccountPasswordChanged,

    [JsonStringEnumMemberName("staff.created")]
    StaffCreated,

    [JsonStringEnumMemberName("staff.approved")]
    StaffApproved,

    [JsonStringEnumMemberName("staff.rejected")]
    StaffRejected,

    [JsonStringEnumMemberName("staff.withdrawn")]
    StaffWithdrawn,

    [JsonStringEnumMemberName("staff.disabled")]
    StaffDisabled,

    [JsonStringEnumMemberName("staff.restored")]
    StaffRestored,

    [JsonStringEnumMemberName("staff.updated")]
    StaffUpdated,

    [JsonStringEnumMemberName("staff.roles_changed")]
    StaffRolesChanged,

    [JsonStringEnumMemberName("role.created")]
    RoleCreated,

    [JsonStringEnumMemberName("role.updated")]
    RoleUpdated,

    [JsonStringEnumMemberName("role.deleted")]
    RoleDeleted,
}
