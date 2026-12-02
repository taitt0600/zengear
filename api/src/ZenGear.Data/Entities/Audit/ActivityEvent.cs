using ZenGear.Data.Entities.Audit.Enums;

namespace ZenGear.Data.Entities.Audit;

/// <summary>
/// One operation of a staff account or of the system in the activity log (<c>activity_events</c>, R-SEC-17, DEC-134,
/// DEC-158). Insert-only: created by <see cref="Record"/> in the transaction of the operation, never changed after
/// (the database grants make the table append-only). It holds no personal value.
/// </summary>
public class ActivityEvent
{
    protected ActivityEvent()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>When the operation happened; the partition key (one partition per UTC month).</summary>
    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>The staff account that acted; null for the system.</summary>
    public Guid? ActorUserId { get; private set; }

    public ActivityAction Action { get; private set; }

    public ActivityArea Area { get; private set; }

    public ActivityTargetType? TargetType { get; private set; }

    public Guid? TargetId { get; private set; }

    /// <summary>The W3C trace id of the request, as <c>audit_logs.correlation_id</c>; null outside a request.</summary>
    public Guid? RequestId { get; private set; }

    /// <summary>A JSON object of values that keep the row readable later, never a personal value.</summary>
    public string? Metadata { get; private set; }

    /// <summary>A new event; its id is a UUID v7 of <paramref name="occurredAt"/>, so ids follow the time.</summary>
    public static ActivityEvent Record(ActivityAction action, ActivityArea area, Guid? actorUserId,
        ActivityTargetType? targetType, Guid? targetId, Guid? requestId, string? metadata, DateTimeOffset occurredAt)
    {
        if ((targetType is null) != (targetId is null))
        {
            throw new ArgumentException("An event has both a target type and a target id, or neither.", nameof(targetId));
        }

        return new ActivityEvent
        {
            Id = Guid.CreateVersion7(occurredAt),
            OccurredAt = occurredAt,
            ActorUserId = actorUserId,
            Action = action,
            Area = area,
            TargetType = targetType,
            TargetId = targetId,
            RequestId = requestId,
            Metadata = metadata,
        };
    }
}
