using CineMatch.Domain.Common;

namespace CineMatch.Domain.Recommendations;

/// <summary>
/// Periodic operational sample of the measurement pipeline (anonymous counters and gauges, no identifiers): what was queued, dropped,
/// written, failed and skipped since the previous sample, how deep the queues got, and the state of the V2 snapshot. It is what makes
/// "shadow failure / drop rate" and queue backlog reportable after the fact. Short retention.
/// </summary>
public sealed class RecommendationHealthSample : Entity
{
    private RecommendationHealthSample() { }

    public DateTime SampledAtUtc { get; private set; }

    /// <summary>Seconds covered by the counters below.</summary>
    public int WindowSeconds { get; private set; }

    public bool ShadowEnabled { get; private set; }
    public float SampleRate { get; private set; }

    public int ImpressionListsQueued { get; private set; }
    public int ImpressionListsDropped { get; private set; }
    public int ImpressionRowsWritten { get; private set; }
    public int ImpressionWriteFailures { get; private set; }

    public int ShadowQueued { get; private set; }
    public int ShadowDropped { get; private set; }
    public int ShadowStale { get; private set; }
    public int ShadowCompleted { get; private set; }
    public int ShadowFailures { get; private set; }
    public int ShadowNoSnapshot { get; private set; }
    public int ObserverFailures { get; private set; }

    /// <summary>Deepest queue seen in the window (gauges).</summary>
    public int ImpressionQueueMax { get; private set; }
    public int ShadowQueueMax { get; private set; }

    public int SnapshotTitles { get; private set; }
    public int SnapshotAgeSeconds { get; private set; }
    public int SnapshotBuildMilliseconds { get; private set; }
    public int SnapshotRebuilds { get; private set; }
    public int SnapshotFailures { get; private set; }

    /// <summary>Managed heap of the API process (MB) — includes the snapshot while one is loaded.</summary>
    public float ManagedMemoryMegabytes { get; private set; }

    public static RecommendationHealthSample Create(
        DateTime sampledAtUtc, int windowSeconds, bool shadowEnabled, double sampleRate,
        (long Queued, long Dropped, long Rows, long Failures) impressions,
        (long Queued, long Dropped, long Stale, long Completed, long Failures, long NoSnapshot) shadow, long observerFailures,
        int impressionQueueMax, int shadowQueueMax,
        (int Titles, int AgeSeconds, int BuildMs, long Rebuilds, long Failures) snapshot, double managedMemoryMegabytes)
    {
        static int I(long v) => (int)Math.Clamp(v, 0, int.MaxValue);
        return new RecommendationHealthSample
        {
            SampledAtUtc = sampledAtUtc,
            WindowSeconds = Math.Max(0, windowSeconds),
            ShadowEnabled = shadowEnabled,
            SampleRate = (float)sampleRate,
            ImpressionListsQueued = I(impressions.Queued),
            ImpressionListsDropped = I(impressions.Dropped),
            ImpressionRowsWritten = I(impressions.Rows),
            ImpressionWriteFailures = I(impressions.Failures),
            ShadowQueued = I(shadow.Queued),
            ShadowDropped = I(shadow.Dropped),
            ShadowStale = I(shadow.Stale),
            ShadowCompleted = I(shadow.Completed),
            ShadowFailures = I(shadow.Failures),
            ShadowNoSnapshot = I(shadow.NoSnapshot),
            ObserverFailures = I(observerFailures),
            ImpressionQueueMax = impressionQueueMax,
            ShadowQueueMax = shadowQueueMax,
            SnapshotTitles = snapshot.Titles,
            SnapshotAgeSeconds = snapshot.AgeSeconds,
            SnapshotBuildMilliseconds = snapshot.BuildMs,
            SnapshotRebuilds = I(snapshot.Rebuilds),
            SnapshotFailures = I(snapshot.Failures),
            ManagedMemoryMegabytes = (float)managedMemoryMegabytes,
        };
    }
}
