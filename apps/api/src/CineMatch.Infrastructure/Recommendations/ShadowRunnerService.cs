using CineMatch.Application.Recommendations.Observation;
using CineMatch.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Runs V2 for served requests in the background, one comparison at a time, and stores the anonymous result. A comparison that fails
/// or finds no snapshot is counted and skipped; nothing here can reach the user's request, which finished before the job was queued.
/// Nothing but exception types and aggregate counts is logged — never a list, a title or a user.
/// </summary>
public sealed class ShadowRunnerService(
    WorkQueue<ServedRecommendations> queue,
    IV2SnapshotProvider snapshots,
    IServiceScopeFactory scopes,
    RecommendationMetrics metrics,
    IOptionsMonitor<ShadowOptions> options,
    TimeProvider timeProvider,
    ILogger<ShadowRunnerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Never exits early: Enabled is live (see RunAsync), so switching shadow on later needs no restart.
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
                while (queue.Reader.TryRead(out var served))
                    await RunAsync(served, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down: queued comparisons are simply not made
        }
    }

    /// <summary>One comparison; never throws except for cancellation. Public for tests.</summary>
    public async Task RunAsync(ServedRecommendations served, CancellationToken cancellationToken)
    {
        try
        {
            var settings = options.CurrentValue;
            if (!settings.Enabled) return; // switched off while the job waited: dropped, no work, no count against health

            var now = timeProvider.GetUtcNow().UtcDateTime;
            if (now - served.ShownAtUtc > settings.MaxJobAge)
            {
                metrics.ShadowStale();
                return;
            }

            var snapshot = snapshots.Current;
            if (snapshot is null)
            {
                metrics.ShadowNoSnapshot();
                return;
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var result = await ShadowComparer.CompareAsync(db, snapshot, served, now, settings.RecordLists, cancellationToken);
            db.ShadowComparisons.Add(result.Comparison);
            db.ShadowRecommendations.AddRange(result.Suggestions);
            await db.SaveChangesAsync(cancellationToken);
            metrics.ShadowCompleted();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            metrics.ShadowFailed();
            logger.LogWarning("V2 shadow comparison failed ({ExceptionType}); the served response was not affected", ex.GetType().Name);
        }
    }
}
