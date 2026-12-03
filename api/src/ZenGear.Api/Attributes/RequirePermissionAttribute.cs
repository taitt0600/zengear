using Microsoft.AspNetCore.Authorization;
using ZenGear.Api.Authorization;
using ZenGear.Api.Extensions;

namespace ZenGear.Api.Attributes;

/// <summary>
/// The endpoint requires <see cref="Key"/>, or one of <see cref="Alternatives"/>, granted through any role of the caller
/// (R-SEC-03), on top of the default policy (registered, ACTIVE user); several attributes on one endpoint all apply.
/// Missing: 403 <c>/problems/permission-denied</c>. The scope (NONE/SELF) is read with
/// <see cref="UserAccessHttpContextExtensions.GetUserAccess"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute(string key, params string[] alternatives) : AuthorizeAttribute,
    IAuthorizationRequirementData
{
    public string Key { get; } = key;

    /// <summary>Other keys that each open the endpoint as well (DEC-160: staff.create or staff.update).</summary>
    public IReadOnlyList<string> Alternatives { get; } = alternatives;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new PermissionRequirement([Key, .. Alternatives])];
}
