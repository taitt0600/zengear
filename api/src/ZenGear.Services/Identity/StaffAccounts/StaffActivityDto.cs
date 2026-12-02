using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>One event of a staff account's activity (STF-13, R-SEC-17); no actor (DEC-158 (5)).</summary>
/// <param name="Target">Null when the action has no target (<c>auth.sign_in</c>).</param>
public sealed record StaffActivityDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    ActivityAction Action,
    ActivityArea Area,
    StaffActivityTargetDto? Target);
