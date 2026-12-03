namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// The whole new role set of a staff account (STF-11, R-USR-20): the roles left out are removed. The list is nullable
/// so the validator, not model binding, answers a missing one.
/// </summary>
/// <param name="RoleIds">One or more internal roles in the caller's scope (R-SEC-01, R-USR-01, R-SEC-12); only an
/// Admin gives or removes the Admin role (R-TX-11).</param>
public sealed record StaffRolesUpdateRequest(IReadOnlyList<Guid>? RoleIds);
