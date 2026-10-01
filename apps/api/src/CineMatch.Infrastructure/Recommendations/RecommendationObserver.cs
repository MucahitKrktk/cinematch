using CineMatch.Application.Recommendations.Observation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// The real <see cref="IRecommendationObserver"/>: hands a served list to the impression writer and, when a shadow comparison is
/// wanted and a snapshot exists, to the shadow runner. It only enqueues into bounded queues — no I/O, no locks held, never throws — so it
/// cannot slow down or break a response. Lists and identifiers are never logged. Shadow sampling is per user (<see cref="ShadowSampling"/>) and
/// the flags are read on every call, so they act as a live kill switch.
/// </summary>
public sealed class RecommendationObserver(
    WorkQueue<ServedRecommendations> impressions,
    WorkQueue<ServedRecommendations> shadow,
    IV2SnapshotProvider snapshots,
    RecommendationMetrics metrics,
    IOptionsMonitor<ImpressionOptions> impressionOptions,
    IOptionsMonitor<ShadowOptions> shadowOptions,
    TimeProvider timeProvider,
    ILogger<RecommendationObserver> logger) : IRecommendationObserver
{
    private long _lastFailureLogTicks;

    public void Served(ServedRecommendations served)
    {
        try
        {
            if (served.Items.Count == 0) return;

            if (impressionOptions.CurrentValue.Enabled)
            {
                if (impressions.TryEnqueue(served)) metrics.ImpressionQueued();
                else metrics.ImpressionDropped();
            }

            var options = shadowOptions.CurrentValue; // read per call: flipping Enabled/SampleRate in configuration acts immediately
            if (options.Enabled && served.ShadowEligible && ShadowSampling.IsSampled(served.UserId, options.SampleRate, options.SamplingSalt))
            {
                if (snapshots.Current is null) metrics.ShadowNoSnapshot();
                else if (shadow.TryEnqueue(served)) metrics.ShadowQueued();
                else metrics.ShadowDropped();
            }
            metrics.ObserveQueueDepths(impressions.Count, shadow.Count);
        }
        catch (Exception ex)
        {
            metrics.ObserverFailed();
            LogFailureOncePerMinute(ex);
        }
    }

    private void LogFailureOncePerMinute(Exception ex)
    {
        var now = timeProvider.GetTimestamp();
        var last = Interlocked.Read(ref _lastFailureLogTicks);
        if (last != 0 && timeProvider.GetElapsedTime(last, now) < TimeSpan.FromMinutes(1)) return;
        Interlocked.Exchange(ref _lastFailureLogTicks, now);
        logger.LogWarning("Recommendation observer failed ({ExceptionType}); the response was not affected", ex.GetType().Name);
    }
}
