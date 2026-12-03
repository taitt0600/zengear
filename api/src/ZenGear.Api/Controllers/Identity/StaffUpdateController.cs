using Microsoft.AspNetCore.Mvc;
using ZenGear.Api.Attributes;
using ZenGear.Api.Constants;
using ZenGear.Api.ExceptionHandling;
using ZenGear.Api.Extensions;
using ZenGear.Services.Identity.Permissions;
using ZenGear.Services.Identity.StaffAccounts;

namespace ZenGear.Api.Controllers.Identity;

/// <summary>Changes the details and the roles of staff accounts (STF-11).</summary>
[ApiController]
[Route("staff")]
public sealed class StaffUpdateController(StaffUpdateService staffUpdate) : ControllerBase
{
    private IEnumerable<string> CallerPermissionKeys => HttpContext.GetUserAccess()!.Permissions.Keys;

    /// <summary>
    /// Sets the name, joined date and work phone of a PENDING, ACTIVE or DISABLED staff account (R-USR-20); a null
    /// <c>workPhone</c> clears it. The employee code, username and email never change with them (R-USR-24). Send the
    /// <c>ETag</c> of <c>GET</c> in <c>If-Match</c> (<c>*</c> skips the check); a PENDING account's new version is the
    /// one an approver then has to send (DEC-140 (2)).
    /// </summary>
    /// <response code="400">Invalid input. Nothing changed.</response>
    /// <response code="403"><c>/problems/permission-denied</c>: <c>staff.update</c> missing.</response>
    /// <response code="404">No staff account with this id.</response>
    /// <response code="409">
    /// <c>/problems/account-anonymized</c> (R-USR-03), <c>/problems/own-account-not-editable</c> (R-USR-20),
    /// <c>/problems/account-out-of-scope</c> (R-SEC-12: a role of the account outside the caller's manageable set),
    /// <c>/problems/joined-date-after-left-date</c> (R-USR-07).
    /// </response>
    /// <response code="412">The account changed since the <c>ETag</c> was read, or <c>If-Match</c> is not a tag of this API.</response>
    /// <response code="428"><c>/problems/if-match-required</c>: no <c>If-Match</c> header.</response>
    [HttpPatch("{id:guid}")]
    [RequirePermission(PermissionKeys.StaffUpdate)]
    [ProducesResponseType<StaffDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "NAME_REQUIRED", "NAME_TOO_LONG", "NAME_NO_LETTER",
        "NAME_USERNAME_TOO_LONG", "JOINED_DATE_REQUIRED", "JOINED_DATE_OUT_OF_RANGE", "WORK_PHONE_INVALID")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status409Conflict, "JOINED_DATE_AFTER_LEFT_DATE")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, "application/problem+json")]
    public async Task<ActionResult<StaffDto>> Update(Guid id, StaffUpdateRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        if (!this.TryReadIfMatch(ifMatch, out var version, out var refusal))
        {
            return refusal;
        }

        return WithETag(await staffUpdate.UpdateAsync(id, version, request, User.GetUserId(), CallerPermissionKeys,
            cancellationToken));
    }

    /// <summary>
    /// Replaces the roles of a PENDING or ACTIVE staff account with <c>roleIds</c>: the roles left out are removed
    /// (R-USR-20). The new roles apply from the account's next request (R-SEC-07). Send the <c>ETag</c> of <c>GET</c> in
    /// <c>If-Match</c> (<c>*</c> skips the check).
    /// </summary>
    /// <response code="400">Invalid input, or a role that does not exist (<c>ROLE_NOT_FOUND</c>). Nothing changed.</response>
    /// <response code="403"><c>/problems/permission-denied</c>: <c>staff.update</c> missing.</response>
    /// <response code="404">No staff account with this id.</response>
    /// <response code="409">
    /// <c>/problems/account-anonymized</c> (R-USR-03), <c>/problems/own-account-not-editable</c> (R-USR-20),
    /// <c>/problems/roles-of-disabled-account</c> (R-USR-20: restore the account first),
    /// <c>/problems/account-out-of-scope</c> (R-SEC-12: a role the account holds is outside the caller's manageable set),
    /// <c>/problems/role-required</c> (R-SEC-01), <c>/problems/role-not-for-staff</c> (R-USR-01),
    /// <c>/problems/admin-role-not-assignable</c> (R-TX-11), <c>/problems/role-out-of-scope</c> (R-SEC-12),
    /// <c>/problems/last-admin-role</c> (R-SEC-02: the change would leave no active Admin).
    /// </response>
    /// <response code="412">The account changed since the <c>ETag</c> was read, or <c>If-Match</c> is not a tag of this API.</response>
    /// <response code="428"><c>/problems/if-match-required</c>: no <c>If-Match</c> header.</response>
    [HttpPut("{id:guid}/roles")]
    [RequirePermission(PermissionKeys.StaffUpdate)]
    [ProducesResponseType<StaffDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "ROLE_IDS_REQUIRED", "ROLE_IDS_TOO_MANY", "ROLE_ID_EMPTY",
        "ROLE_NOT_FOUND")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status409Conflict, "ROLE_REQUIRED", "ROLE_NOT_FOR_STAFF", "ADMIN_ROLE_NOT_ASSIGNABLE",
        "ROLE_OUT_OF_SCOPE", "LAST_ADMIN_ROLE")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, "application/problem+json")]
    public async Task<ActionResult<StaffDto>> ReplaceRoles(Guid id, StaffRolesUpdateRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken)
    {
        if (!this.TryReadIfMatch(ifMatch, out var version, out var refusal))
        {
            return refusal;
        }

        return WithETag(await staffUpdate.ReplaceRolesAsync(id, version, request, User.GetUserId(), CallerPermissionKeys,
            cancellationToken));
    }

    /// <summary>The account with its <c>ETag</c> (its version, DEC-140 (2)); 404 when there is none.</summary>
    private ActionResult<StaffDto> WithETag(StaffDto? account)
    {
        if (account is null)
        {
            return NotFound();
        }

        Response.SetETag(account.Version);
        return account;
    }
}
