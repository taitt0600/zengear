namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>
/// The new details of a staff account (STF-11, R-USR-20): every field is sent, a null work phone clears it. The employee
/// code, the username and the email never follow them (R-USR-24); regenerating the last two is STF-16 (DEC-161). The
/// name is nullable so the validator, not model binding, answers a missing one.
/// </summary>
/// <param name="Name">Full name, the display name, family name first (R-USR-24).</param>
/// <param name="JoinedDate">First working day, Vietnam date; not after the left date (R-USR-07).</param>
/// <param name="WorkPhone">Digits with an optional leading +; null clears it.</param>
public sealed record StaffUpdateRequest(
    string? Name,
    DateOnly JoinedDate,
    string? WorkPhone);
