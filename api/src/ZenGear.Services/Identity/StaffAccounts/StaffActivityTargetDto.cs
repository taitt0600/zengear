using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Services.Identity.StaffAccounts;

/// <summary>The target of an event as its reader may see it (DEC-158 (5), R-USR-14).</summary>
/// <param name="Id">Set for <c>self</c> and <c>named</c> only.</param>
/// <param name="Name">Set for <c>named</c>, and for a <c>deleted</c> role whose name was recorded.</param>
public sealed record StaffActivityTargetDto(
    ActivityTargetType Type,
    StaffActivityTargetDisplay Display,
    Guid? Id,
    string? Name);
