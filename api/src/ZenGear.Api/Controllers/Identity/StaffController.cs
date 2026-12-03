using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using ZenGear.Api.Attributes;
using ZenGear.Api.Constants;
using ZenGear.Api.ExceptionHandling;
using ZenGear.Api.Extensions;
using ZenGear.Services.Common.Models;
using ZenGear.Services.Identity.Permissions;
using ZenGear.Services.Identity.StaffAccounts;

namespace ZenGear.Api.Controllers.Identity;

[ApiController]
[Route("staff")]
public sealed class StaffController(StaffService staff) : ControllerBase
{
    private IEnumerable<string> CallerPermissionKeys => HttpContext.GetUserAccess()!.Permissions.Keys;

    /// <summary>
    /// Creates a staff account with one or more roles (STF-01); the employee code, the username and the company email
    /// are generated from the name and the joined date (R-USR-24). A caller holding <c>staff.approve</c> creates it
    /// ACTIVE with the default password; anyone else creates it PENDING, with no sign-in account until another person
    /// approves it (R-USR-17).
    /// </summary>
    /// <response code="400">Invalid input, or a role that does not exist.</response>
    /// <response code="403"><c>/problems/permission-denied</c>: <c>staff.create</c> missing.</response>
    /// <response code="409">
    /// <c>/problems/role-required</c> (R-SEC-01), <c>/problems/role-not-for-staff</c> (R-USR-01),
    /// <c>/problems/admin-role-not-assignable</c> (R-TX-11), <c>/problems/role-out-of-scope</c> (R-SEC-12: a role
    /// outside the caller's manageable set), <c>/problems/employee-codes-exhausted</c> (R-USR-24: the 9,999 numbers of the
    /// joined year are issued), <c>/problems/email-already-registered</c>, <c>/problems/employee-code-taken</c>,
    /// <c>/problems/auth-account-exists</c> (the generated email is already held).
    /// </response>
    [HttpPost]
    [RequirePermission(PermissionKeys.StaffCreate)]
    [ProducesResponseType<StaffDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "NAME_REQUIRED", "NAME_TOO_LONG", "NAME_NO_LETTER",
        "NAME_USERNAME_TOO_LONG", "JOINED_DATE_REQUIRED", "JOINED_DATE_OUT_OF_RANGE", "WORK_PHONE_INVALID",
        "ROLE_IDS_REQUIRED", "ROLE_IDS_TOO_MANY", "ROLE_ID_EMPTY", "ROLE_NOT_FOUND")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status409Conflict, "application/problem+json")]
    // The conflicts on generated values (email, employee code, exhausted year) name no field of the request, so they come
    // as their problem type only, without errors[] (R-USR-24).
    [ErrorCodes(StatusCodes.Status409Conflict, "ROLE_REQUIRED", "ROLE_NOT_FOR_STAFF", "ADMIN_ROLE_NOT_ASSIGNABLE",
        "ROLE_OUT_OF_SCOPE")]
    public async Task<ActionResult<StaffDto>> Create(StaffCreateRequest request, CancellationToken cancellationToken)
    {
        var created = await staff.CreateAsync(request, User.GetUserId(), CallerPermissionKeys, cancellationToken);
        Response.SetETag(created.Version);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>
    /// The staff accounts with their roles (R-USR-13). No parameter searches by name, email or phone: personal data
    /// stays out of the query string; a client filters the rows it loaded. A PENDING row carries whether the caller may
    /// approve or withdraw it, who created it and when, and its <c>version</c> for <c>If-Match</c> (DEC-137 (1),
    /// DEC-140); the API checks again when the action is sent.
    /// </summary>
    /// <response code="400">An invalid <c>status</c>, <c>roleId</c>, <c>sort</c>, <c>page</c> or <c>pageSize</c> (R-USR-13).</response>
    /// <response code="403"><c>/problems/permission-denied</c>: <c>staff.read</c> missing.</response>
    [HttpGet]
    [RequirePermission(PermissionKeys.StaffRead)]
    [BadRequestRule(StaffListRequestValidator.RuleId)]
    [ProducesResponseType<PagedDto<StaffListItemDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "STATUS_INVALID", "SORT_INVALID", "PAGE_OUT_OF_RANGE",
        "PAGE_SIZE_OUT_OF_RANGE")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public Task<PagedDto<StaffListItemDto>> List(
        [FromQuery, Description("ACTIVE, DISABLED or PENDING; all three when left out.")] string? status,
        [FromQuery, Description("Only staff holding this role; a role that does not exist gives an empty page.")]
        Guid? roleId,
        [FromQuery, Description("name (default, Vietnamese order), -name, employeeCode, -employeeCode, joinedDate or "
            + "-joinedDate; empty codes and dates come last.")]
        string? sort,
        CancellationToken cancellationToken,
        [FromQuery, Description("From 1.")] int page = 1,
        [FromQuery, Description("1 to 100.")] int pageSize = PageRequest.DefaultPageSize) =>
        staff.ListAsync(new StaffListRequest(status, roleId, sort, page, pageSize), User.GetUserId(), CallerPermissionKeys,
            cancellationToken);

    /// <summary>
    /// The staff roles the caller may give a new account or an account they edit: its manageable set (Phạm vi quản lý,
    /// R-SEC-12), every staff role for a holder of Admin; never the Customer role (R-USR-01). By name. Either
    /// <c>staff.create</c> or <c>staff.update</c> opens it (DEC-160).
    /// </summary>
    /// <response code="400"><c>page</c> below 1, or <c>pageSize</c> outside 1–100.</response>
    /// <response code="403"><c>/problems/permission-denied</c>: both <c>staff.create</c> and <c>staff.update</c> missing.</response>
    [HttpGet("assignable-roles")]
    [RequirePermission(PermissionKeys.StaffCreate, PermissionKeys.StaffUpdate)]
    [ProducesResponseType<PagedDto<StaffRoleDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblem>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ErrorCodes(StatusCodes.Status400BadRequest, "PAGE_OUT_OF_RANGE", "PAGE_SIZE_OUT_OF_RANGE")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public Task<PagedDto<StaffRoleDto>> AssignableRoles(CancellationToken cancellationToken,
        [FromQuery, Description("From 1.")] int page = 1,
        [FromQuery, Description("1 to 100.")] int pageSize = PageRequest.DefaultPageSize) =>
        staff.ListAssignableRolesAsync(User.GetUserId(), new PageRequest(page, pageSize), cancellationToken);

    /// <summary>
    /// A staff account and its roles, with its <c>ETag</c>, the version approve, reject and withdraw send back as
    /// <c>If-Match</c> (DEC-140 (2)). A PENDING account carries whether the caller may approve or withdraw it, who
    /// created it and when (DEC-138, DEC-140 (1)).
    /// </summary>
    /// <response code="403"><c>/problems/permission-denied</c>: <c>staff.read</c> missing.</response>
    /// <response code="404">No staff account with this id.</response>
    [HttpGet("{id:guid}")]
    [RequirePermission(PermissionKeys.StaffRead)]
    [ProducesResponseType<StaffDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<StaffDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        if (await staff.GetAsync(id, User.GetUserId(), CallerPermissionKeys, cancellationToken) is not { } found)
        {
            return NotFound();
        }

        Response.SetETag(found.Version);
        return found;
    }
}
