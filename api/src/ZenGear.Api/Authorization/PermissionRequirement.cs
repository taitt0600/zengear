using Microsoft.AspNetCore.Authorization;

namespace ZenGear.Api.Authorization;

/// <summary>Met when a role of the caller has one of <see cref="Keys"/> (R-SEC-03).</summary>
public sealed record PermissionRequirement(IReadOnlyList<string> Keys) : IAuthorizationRequirement;
