namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>One page of a staff account's activity, newest first (DEC-134 (2)).</summary>
/// <param name="NextCursor">Send it as <c>cursor</c> for the next page; null at the end.</param>
public sealed record StaffActivityPageDto(IReadOnlyList<StaffActivityDto> Items, string? NextCursor);
