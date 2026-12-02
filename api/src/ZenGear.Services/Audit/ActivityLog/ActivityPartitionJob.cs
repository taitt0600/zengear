using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// Maintains the partitions of <c>activity_events</c> once at start and then every day (DEC-134 (3)). The run at start is
/// in <see cref="StartAsync"/>, and the job is registered before <c>PermissionSyncJob</c>: hosted services start one after
/// the other, so the current month's partition exists before the permission sync records its events. A failure is logged
/// and retried at the next run; it never stops the host.
/// </summary>
public sealed class ActivityPartitionJob(IServiceScopeFactory scopes, ILogger<ActivityPartitionJob> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await RunOnceAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping: cancellation ends the loop normally.
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ActivityPartitionService>().MaintainAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Activity partitions not maintained; retried at the next run");
        }
    }
}
