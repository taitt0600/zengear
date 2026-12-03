using FluentValidation;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// Input of <see cref="StaffRolesUpdateRequest"/> (400): the role list rules of the creation
/// (<see cref="StaffAccountRules"/>). An empty list is R-SEC-01 (409), checked by <see cref="StaffUpdateService"/>.
/// </summary>
public sealed class StaffRolesUpdateRequestValidator : AbstractValidator<StaffRolesUpdateRequest>
{
    public StaffRolesUpdateRequestValidator()
    {
        RuleFor(r => r.RoleIds).StaffRoleIds();
        RuleForEach(r => r.RoleIds).StaffRoleId();
    }
}
