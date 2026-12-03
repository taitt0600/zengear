using System.Globalization;
using System.Text.RegularExpressions;
using FluentValidation;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// The input rules of a staff account that the creation (STF-01) and the update (STF-11) share, one code per check
/// (DEC-117 (2)); the codes and limits are those of <see cref="StaffCreateRequestValidator"/>. Each rule stops at its
/// first failure.
/// </summary>
public static class StaffAccountRules
{
    /// <summary>
    /// The full name: required, at most <see cref="StaffCreateRequestValidator.NameMaxLength"/> characters after
    /// trimming, with a Latin letter to build the username from, and a username of at most
    /// <see cref="StaffCreateRequestValidator.UsernameMaxLength"/> characters (R-USR-24). The update keeps the last two:
    /// STF-16 regenerates the username from the current name (DEC-161).
    /// </summary>
    public static IRuleBuilderOptions<T, string?> StaffName<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode(StaffCreateRequestValidator.NameRequired)
            .Must((_, n, context) => FitsMaxLength(n?.Trim().Length ?? 0, StaffCreateRequestValidator.NameMaxLength, context))
            .WithErrorCode(StaffCreateRequestValidator.NameTooLong)
            .Must(n => n is not null && StaffIdentityGenerator.UsernameLength(n) is not null)
            .WithErrorCode(StaffCreateRequestValidator.NameNoLetter)
            .Must((_, n, context) => FitsMaxLength(StaffIdentityGenerator.UsernameLength(n ?? "") ?? 0,
                StaffCreateRequestValidator.UsernameMaxLength, context))
            .WithErrorCode(StaffCreateRequestValidator.NameUsernameTooLong);

    /// <summary>
    /// The joined date: required, in <see cref="StaffIdentityGenerator.MinYear"/>–<see cref="StaffIdentityGenerator.MaxYear"/>
    /// (R-USR-24, DEC-156 (4)).
    /// </summary>
    public static IRuleBuilderOptions<T, DateOnly> StaffJoinedDate<T>(this IRuleBuilderInitial<T, DateOnly> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(StaffCreateRequestValidator.JoinedDateRequired)
            .Must(IsInCodeCentury).WithErrorCode(StaffCreateRequestValidator.JoinedDateOutOfRange);

    /// <summary>The work phone, when given: digits with an optional leading + (<see cref="StaffCreateRequestValidator.WorkPhonePattern"/>).</summary>
    public static IRuleBuilderOptions<T, string?> StaffWorkPhone<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Must(IsWorkPhone).WithErrorCode(StaffCreateRequestValidator.WorkPhoneInvalid);

    /// <summary>
    /// The role list: given, at most <see cref="StaffCreateRequestValidator.MaxRoles"/>. An empty list is not an input
    /// error but R-SEC-01 (409), checked by the service; the ids themselves are checked with <see cref="StaffRoleId{T}"/>.
    /// </summary>
    public static IRuleBuilderOptions<T, IReadOnlyList<Guid>?> StaffRoleIds<T>(
        this IRuleBuilderInitial<T, IReadOnlyList<Guid>?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotNull().WithErrorCode(StaffCreateRequestValidator.RoleIdsRequired)
            .Must(HasAtMostMaxRoles).WithErrorCode(StaffCreateRequestValidator.RoleIdsTooMany);

    /// <summary>Each role id of the list: not empty.</summary>
    public static IRuleBuilderOptions<T, Guid> StaffRoleId<T>(this IRuleBuilderInitialCollection<T, Guid> rule) =>
        rule.NotEmpty().WithErrorCode(StaffCreateRequestValidator.RoleIdEmpty);

    /// <summary>
    /// Also gives the years to the text of the error (<c>{From}</c>, <c>{To}</c>), as text so that they are not written
    /// with a thousands separator (2.000) in Vietnamese.
    /// </summary>
    private static bool IsInCodeCentury<T>(T request, DateOnly joinedDate, ValidationContext<T> context)
    {
        context.MessageFormatter
            .AppendArgument("From", StaffIdentityGenerator.MinYear.ToString(CultureInfo.InvariantCulture))
            .AppendArgument("To", StaffIdentityGenerator.MaxYear.ToString(CultureInfo.InvariantCulture));
        return joinedDate.Year is >= StaffIdentityGenerator.MinYear and <= StaffIdentityGenerator.MaxYear;
    }

    /// <summary>Also gives the limit to the text of the error (<c>{MaxLength}</c>).</summary>
    private static bool FitsMaxLength<T>(int length, int maxLength, ValidationContext<T> context)
    {
        context.MessageFormatter.AppendArgument("MaxLength", maxLength);
        return length <= maxLength;
    }

    /// <summary>
    /// Also gives the digit counts to the text of the error (<c>{MinDigits}</c>, <c>{MaxDigits}</c>); null passes, since
    /// the work phone is optional.
    /// </summary>
    private static bool IsWorkPhone<T>(T request, string? phone, ValidationContext<T> context)
    {
        context.MessageFormatter
            .AppendArgument("MinDigits", StaffCreateRequestValidator.WorkPhoneMinDigits)
            .AppendArgument("MaxDigits", StaffCreateRequestValidator.WorkPhoneMaxDigits);
        return phone is null || Regex.IsMatch(phone, StaffCreateRequestValidator.WorkPhonePattern, RegexOptions.None,
            TimeSpan.FromMilliseconds(100));
    }

    /// <summary>Also gives the limit to the text of the error (<c>{MaxCount}</c>).</summary>
    private static bool HasAtMostMaxRoles<T>(T request, IReadOnlyList<Guid>? roleIds, ValidationContext<T> context)
    {
        context.MessageFormatter.AppendArgument("MaxCount", StaffCreateRequestValidator.MaxRoles);
        return roleIds is not null && roleIds.Count <= StaffCreateRequestValidator.MaxRoles;
    }
}
