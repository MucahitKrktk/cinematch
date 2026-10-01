using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Persists one anonymous operational sample every <see cref="HealthOptions.Interval"/>: the counters since the previous sample (queued,
/// dropped, written, failed, stale, no snapshot), the deepest queues seen, and the state of the V2 snapshot and the process heap. This
/// is what makes drop / failure rates and backlog reportable after the fact (the in-memory counters die with the process). A sample that
/// cannot be written is skipped and logged by exception type; nothing here is on a request path.
/// </summary>
public sealed class RecommendationHealthService(
    RecommendationMetrics metrics,
    V2SnapshotService snapshots,
    IServiceScopeFactory scopes,
    IOptionsMonitor<HealthOptions> health,
    IOptionsMonitor<ShadowOptions> shadow,
    TimeProvider timeProvider,
    ILogger<RecommendationHealthService> logger,
    CineMatch.Application.Abstractions.IOperationalSignals? signals = null) : BackgroundService
{
    private RecommendationMetricsSnapshot _previous = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    private long _previousRebuilds, _previousSnapshotFailures;
    private long _previousTimestamp = timeProvider.GetTimestamp();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(health.CurrentValue.Interval, stoppingToken);
                if (health.CurrentValue.Enabled) await SampleOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    /// <summary>Takes and stores one sample covering the time since the previous one. Never throws except for cancellation. Public for tests.</summary>
    public async Task<RecommendationHealthSample?> SampleOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var now = timeProvider.GetTimestamp();
            var window = (int)Math.Round(timeProvider.GetElapsedTime(_previousTimestamp, now).TotalSeconds);
            var current = metrics.Snapshot();
            var (impressionMax, shadowMax) = metrics.TakeQueueMaxima();
            var snapshot = snapshots.Current;
            var manager = snapshots.Manager;
            var sample = RecommendationHealthSample.Create(
                timeProvider.GetUtcNow().UtcDateTime, window, shadow.CurrentValue.Enabled, shadow.CurrentValue.SampleRate,
                (current.ImpressionListsQueued - _previous.ImpressionListsQueued, current.ImpressionListsDropped - _previous.ImpressionListsDropped,
                    current.ImpressionRowsWritten - _previous.ImpressionRowsWritten, current.ImpressionWriteFailures - _previous.ImpressionWriteFailures),
                (current.ShadowQueued - _previous.ShadowQueued, current.ShadowDropped - _previous.ShadowDropped, current.ShadowStale - _previous.ShadowStale,
                    current.ShadowCompleted - _previous.ShadowCompleted, current.ShadowFailures - _previous.ShadowFailures, current.ShadowNoSnapshot - _previous.ShadowNoSnapshot),
                current.ObserverFailures - _previous.ObserverFailures, impressionMax, shadowMax,
                (snapshot?.TitleCount ?? 0, snapshot is null ? 0 : (int)(timeProvider.GetUtcNow().UtcDateTime - snapshot.BuiltAtUtc).TotalSeconds,
                    snapshot is null ? 0 : (int)snapshot.BuildDuration.TotalMilliseconds, manager.Rebuilds - _previousRebuilds, manager.Failures - _previousSnapshotFailures),
                GC.GetTotalMemory(forceFullCollection: false) / 1_048_576.0);

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.RecommendationHealthSamples.Add(sample);
            await db.SaveChangesAsync(cancellationToken);

            _previous = current;
            _previousRebuilds = manager.Rebuilds;
            _previousSnapshotFailures = manager.Failures;
            _previousTimestamp = now;
            return sample;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            signals?.Record(CineMatch.Application.Abstractions.OperationalSignal.WorkerFailure);
            logger.LogWarning("Recommendation health sample failed ({ExceptionType})", ex.GetType().Name);
            return null;
        }
    }
}
