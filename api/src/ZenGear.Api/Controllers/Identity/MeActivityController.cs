using Microsoft.AspNetCore.Mvc;
using ZenGear.Api.Attributes;
using ZenGear.Api.Constants;
using ZenGear.Api.ExceptionHandling;
using ZenGear.Api.Extensions;
using ZenGear.Services.Audit.ActivityLog;
using ZenGear.Services.Identity.StaffAccounts;

namespace ZenGear.Api.Controllers.Identity;

/// <summary>The signed-in staff member's own activity (STF-13).</summary>
[ApiController]
[Route("me")]
public sealed class MeActivityController(StaffActivityService activity) : ControllerBase
{
    /// <summary>
    /// The caller's own activity (R-SEC-17), as <c>POST /api/v1/admin/staff/{id}/activity/search</c> searches it: the
    /// same body, the same paging, the caller's account shown as <c>self</c>.
    /// </summary>
    /// <response code="400">Invalid input, or an unknown action, area or scope.</response>
    /// <response code="403"><c>/problems/account-disabled</c> (R-SEC-04), <c>/problems/password-change-required</c> (R-USR-03).</response>
    /// <response code="409"><c>/problems/staff-account-required</c>: a customer account has no activity log (DEC-158 (2)).</response>
    [HttpPost("activity/search")]
    [AnyRegisteredUser]
    [ProducesResponseType<StaffActivityPageDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "FROM_REQUIRED", "TO_REQUIRED", "RANGE_INVALID", "RANGE_TOO_LONG",
        "CURSOR_INVALID", "PAGE_SIZE_OUT_OF_RANGE")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<StaffActivityPageDto> Search(ActivitySearchRequest request, CancellationToken cancellationToken) =>
        activity.SearchOwnAsync(User.GetUserId(), request, HttpContext.GetUserAccess()!.Permissions.Keys, cancellationToken);
}
