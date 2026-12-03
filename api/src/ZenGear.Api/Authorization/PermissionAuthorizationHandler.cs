using Microsoft.AspNetCore.Authorization;
using ZenGear.Api.Extensions;

namespace ZenGear.Api.Authorization;

/// <summary>Grants <see cref="PermissionRequirement"/> when a role of the caller has one of its keys (R-SEC-03).</summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.Resource is HttpContext httpContext && httpContext.GetUserAccess() is { } access
            && requirement.Keys.Any(access.HasPermission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
