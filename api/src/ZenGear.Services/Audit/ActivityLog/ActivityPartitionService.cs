using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZenGear.Data;
using ZenGear.Services.Common;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// Keeps the monthly partitions of <c>activity_events</c> (DEC-134 (3)): <c>fn_activity_events_partitions()</c> creates
/// the current and the next month and drops those 2 years old, in one transaction under a transaction-level advisory
/// lock, so two instances never run it together and no session lock stays on a pooled connection.
/// </summary>
public sealed class ActivityPartitionService(ZenGearDbContext db, ILogger<ActivityPartitionService> logger)
{
    /// <returns>False when another instance holds the lock and this run was skipped.</returns>
    public async Task<bool> MaintainAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var locked = await db.Database
            .SqlQuery<bool>($"""SELECT pg_try_advisory_xact_lock({AdvisoryLockKeys.ActivityPartitions}) AS "Value" """)
            .SingleAsync(cancellationToken);
        if (!locked)
        {
            logger.LogInformation("Activity partitions not maintained: another instance holds the lock");
            return false;
        }

        await db.Database.ExecuteSqlAsync($"SELECT fn_activity_events_partitions()", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
