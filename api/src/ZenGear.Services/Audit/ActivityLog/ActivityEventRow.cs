using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>One event of a search, for the area that shows it; the actor is left out (DEC-158 (5)).</summary>
/// <param name="Metadata">The JSON object recorded with the event, or null.</param>
public sealed record ActivityEventRow(
    Guid Id,
    DateTimeOffset OccurredAt,
    ActivityAction Action,
    ActivityArea Area,
    ActivityTargetType? TargetType,
    Guid? TargetId,
    string? Metadata);
