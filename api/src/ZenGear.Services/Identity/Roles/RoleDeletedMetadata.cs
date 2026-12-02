namespace ZenGear.Services.Identity.Roles;

/// <summary>
/// The <c>metadata</c> of <c>role.deleted</c>: the role's name, not a personal value, so the event still names the role
/// once it is gone (DEC-158 (5)).
/// </summary>
public sealed record RoleDeletedMetadata(string RoleName);
