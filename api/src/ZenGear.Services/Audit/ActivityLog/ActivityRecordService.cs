using System.Text.Json;
using ZenGear.Data;
using ZenGear.Data.Entities.Audit;
using ZenGear.Data.Entities.Audit.Enums;
using ZenGear.Services.Audit.AuditLogs;
using ZenGear.Services.Common;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// Records an operation in the activity log (R-SEC-17, DEC-158 (1)). It only adds the event to the context: the
/// caller's <c>SaveChanges</c> writes it in the transaction of the operation, so the event commits or rolls back with
/// it. The caller records only what a staff account or the system did (DEC-158 (2)), and only an operation that changed
/// something.
/// </summary>
public sealed class ActivityRecordService(ZenGearDbContext db, IClock clock)
{
    private static readonly JsonSerializerOptions MetadataJson = new(JsonSerializerDefaults.Web);

    /// <param name="actorId">The staff account that acted; null for the system.</param>
    /// <param name="metadata">Values that keep the event readable later, serialized as a JSON object; never a personal value.</param>
    public void Record(ActivityAction action, Guid? actorId, ActivityTargetType? targetType = null, Guid? targetId = null,
        object? metadata = null) =>
        db.ActivityEvents.Add(ActivityEvent.Record(action, ActivityCatalog.AreaOf(action), actorId, targetType, targetId,
            AuditLogInterceptor.CorrelationId(), metadata is null ? null : JsonSerializer.Serialize(metadata, MetadataJson),
            clock.UtcNow));
}
