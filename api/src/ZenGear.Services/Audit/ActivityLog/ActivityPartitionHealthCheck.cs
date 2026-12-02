using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZenGear.Data;
using ZenGear.Services.Common;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// Part of <c>/health</c>: whether <c>activity_events</c> has the partitions <see cref="ActivityPartitionJob"/> keeps
/// (DEC-134 (3)). Every recorded operation writes its event in its own transaction (R-SEC-17), so a month without a
/// partition fails sign-in and every staff and role change: the current month missing is Unhealthy; the next month
/// missing is Degraded, since the job has failed its runs and the month boundary is the last moment to repair it.
/// </summary>
public sealed class ActivityPartitionHealthCheck(ZenGearDbContext db, IClock clock) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var month = new DateOnly(now.Year, now.Month, 1);
        if (!await ExistsAsync(month, cancellationToken))
        {
            return HealthCheckResult.Unhealthy($"activity_events has no partition for {month:yyyy-MM}");
        }

        var next = month.AddMonths(1);
        return await ExistsAsync(next, cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Degraded($"activity_events has no partition for {next:yyyy-MM}");
    }

    /// <summary>
    /// Reads the catalog only (<c>to_regclass</c>), which needs no privilege on the partition: the application roles
    /// hold none.
    /// </summary>
    private async Task<bool> ExistsAsync(DateOnly month, CancellationToken cancellationToken)
    {
        var name = $"activity_events_{month:yyyy_MM}";
        return await db.Database
            .SqlQuery<bool>($"""SELECT to_regclass({name}) IS NOT NULL AS "Value" """)
            .SingleAsync(cancellationToken);
    }
}
