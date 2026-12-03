using FluentValidation;
using FluentValidation.Results;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// Input of <see cref="StaffCreateRequest"/> (400), one code per check (DEC-117 (2)), with the rules of
/// <see cref="StaffAccountRules"/> that the update shares. An empty role list is not an input error but R-SEC-01 (409),
/// checked by <see cref="StaffService"/>.
/// </summary>
public sealed class StaffCreateRequestValidator : AbstractValidator<StaffCreateRequest>
{
    public const int NameMaxLength = 100;

    /// <summary>
    /// The longest username (R-USR-24): the email's local part is the username in lower case, at most 64 characters
    /// (RFC 5321), and <c>staff_profiles.username</c> is varchar(64).
    /// </summary>
    public const int UsernameMaxLength = 64;

    /// <summary>Digits with an optional leading +; fits <c>staff_profiles.work_phone</c> varchar(20).</summary>
    public const string WorkPhonePattern = @"^\+?[0-9]{8,15}$";

    /// <summary>The digit counts of <see cref="WorkPhonePattern"/>, for the text of its error.</summary>
    public const int WorkPhoneMinDigits = 8;

    public const int WorkPhoneMaxDigits = 15;

    public const int MaxRoles = 20;

    public const string NameRequired = "NAME_REQUIRED";

    public const string NameTooLong = "NAME_TOO_LONG";

    public const string NameNoLetter = "NAME_NO_LETTER";

    public const string NameUsernameTooLong = "NAME_USERNAME_TOO_LONG";

    public const string JoinedDateRequired = "JOINED_DATE_REQUIRED";

    public const string JoinedDateOutOfRange = "JOINED_DATE_OUT_OF_RANGE";

    public const string WorkPhoneInvalid = "WORK_PHONE_INVALID";

    public const string RoleIdsRequired = "ROLE_IDS_REQUIRED";

    public const string RoleIdsTooMany = "ROLE_IDS_TOO_MANY";

    public const string RoleIdEmpty = "ROLE_ID_EMPTY";

    public StaffCreateRequestValidator()
    {
        RuleFor(r => r.Name).StaffName();
        RuleFor(r => r.JoinedDate).StaffJoinedDate();
        RuleFor(r => r.WorkPhone).StaffWorkPhone();
        RuleFor(r => r.RoleIds).StaffRoleIds();
        RuleForEach(r => r.RoleIds).StaffRoleId();
    }

    /// <summary>
    /// The failures of a staff member's full name and joined date under the rules above, the first of each: the name
    /// required, at most <see cref="NameMaxLength"/> characters after trimming, with a Latin letter to build the username
    /// from, and a username of at most <see cref="UsernameMaxLength"/> characters; the joined date in
    /// <see cref="StaffIdentityGenerator.MinYear"/>–<see cref="StaffIdentityGenerator.MaxYear"/> (R-USR-24, DEC-156 (4)).
    /// Used by the bootstrap-admin command (DEC-096, DEC-156), so both ways of creating a staff account check them alike.
    /// </summary>
    public static IReadOnlyList<ValidationFailure> IdentityFailures(string? name, DateOnly joinedDate) =>
        new StaffCreateRequestValidator()
            .Validate(new StaffCreateRequest(name, joinedDate, null, []),
                o => o.IncludeProperties(nameof(StaffCreateRequest.Name), nameof(StaffCreateRequest.JoinedDate)))
            .Errors;
}
