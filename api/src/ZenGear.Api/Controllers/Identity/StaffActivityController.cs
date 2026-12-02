using Microsoft.AspNetCore.Mvc;
using ZenGear.Api.Attributes;
using ZenGear.Api.Constants;
using ZenGear.Api.ExceptionHandling;
using ZenGear.Api.Extensions;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Identity.Permissions;
using ZenGear.Services.Identity.StaffAccounts;

namespace ZenGear.Api.Controllers.Identity;

/// <summary>The activity of a staff account (STF-13).</summary>
[ApiController]
[Route("staff")]
public sealed class StaffActivityController(StaffActivityService activity) : ControllerBase
{
    /// <summary>
    /// The activity of a staff account in the caller's manageable scope (R-SEC-17, R-SEC-12): what it did, what was done
    /// on it, or both, newest first, paged by cursor (send <c>nextCursor</c> back as <c>cursor</c>). <c>from</c> and
    /// <c>to</c> are required, <c>to</c> excluded, at most 92 days apart. Each target shows as the caller may see it:
    /// this account as <c>self</c>; another account by name only to a holder of <c>staff.read</c>, never an Admin
    /// account to a caller without the Admin role (R-USR-14), otherwise <c>hidden</c> without id.
    /// </summary>
    /// <response code="400">Invalid input, or an unknown action, area or scope.</response>
    /// <response code="403"><c>/problems/permission-denied</c>: <c>staff.activity.read</c> missing.</response>
    /// <response code="404">No staff account with this id that the caller may see (an Admin account is hidden, R-USR-14).</response>
    /// <response code="409"><c>/problems/account-out-of-scope</c> (R-SEC-12: a role of the account outside the caller's manageable set).</response>
    [HttpPost("{id:guid}/activity/search")]
    [RequirePermission(PermissionKeys.StaffActivityRead)]
    [ProducesResponseType<StaffActivityPageDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "FROM_REQUIRED", "TO_REQUIRED", "RANGE_INVALID", "RANGE_TOO_LONG",
        "CURSOR_INVALID", "PAGE_SIZE_OUT_OF_RANGE")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<StaffActivityPageDto>> Search(Guid id, ActivitySearchRequest request,
        CancellationToken cancellationToken) =>
        await activity.SearchAsync(id, request, User.GetUserId(), HttpContext.GetUserAccess()!.Permissions.Keys,
            cancellationToken) is { } page
            ? page
            : NotFound();
}
