using FluentValidation;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>Input of <see cref="StaffUpdateRequest"/> (400): the rules of the creation (<see cref="StaffAccountRules"/>).</summary>
public sealed class StaffUpdateRequestValidator : AbstractValidator<StaffUpdateRequest>
{
    public StaffUpdateRequestValidator()
    {
        RuleFor(r => r.Name).StaffName();
        RuleFor(r => r.JoinedDate).StaffJoinedDate();
        RuleFor(r => r.WorkPhone).StaffWorkPhone();
    }
}
