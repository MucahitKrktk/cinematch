namespace CineMatch.Infrastructure.Recommendations;

/// <summary>Process-wide counters of the measurement pipeline (no identifiers, no lists). Logged in aggregate by the workers.</summary>
public sealed class RecommendationMetrics
{
    private long _impressionListsQueued, _impressionListsDropped, _impressionRowsWritten, _impressionWriteFailures;
    private long _shadowQueued, _shadowDropped, _shadowStale, _shadowCompleted, _shadowFailures, _shadowNoSnapshot, _observerFailures;
    private int _impressionQueueMax, _shadowQueueMax;

    public void ImpressionQueued() => Interlocked.Increment(ref _impressionListsQueued);
    public void ImpressionDropped() => Interlocked.Increment(ref _impressionListsDropped);
    public void ImpressionRowsWritten(int rows) => Interlocked.Add(ref _impressionRowsWritten, rows);
    public void ImpressionWriteFailed() => Interlocked.Increment(ref _impressionWriteFailures);
    public void ShadowQueued() => Interlocked.Increment(ref _shadowQueued);
    public void ShadowDropped() => Interlocked.Increment(ref _shadowDropped);
    public void ShadowStale() => Interlocked.Increment(ref _shadowStale);
    public void ShadowCompleted() => Interlocked.Increment(ref _shadowCompleted);
    public void ShadowFailed() => Interlocked.Increment(ref _shadowFailures);
    public void ShadowNoSnapshot() => Interlocked.Increment(ref _shadowNoSnapshot);
    public void ObserverFailed() => Interlocked.Increment(ref _observerFailures);

    /// <summary>Remembers the deepest queue since the last <see cref="TakeQueueMaxima"/> (a gauge that counters cannot show).</summary>
    public void ObserveQueueDepths(int impressions, int shadow)
    {
        RaiseTo(ref _impressionQueueMax, impressions);
        RaiseTo(ref _shadowQueueMax, shadow);
    }

    public (int Impressions, int Shadow) TakeQueueMaxima() => (Interlocked.Exchange(ref _impressionQueueMax, 0), Interlocked.Exchange(ref _shadowQueueMax, 0));

    private static void RaiseTo(ref int target, int value)
    {
        int seen;
        while (value > (seen = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, seen) != seen) { }
    }

    public RecommendationMetricsSnapshot Snapshot() => new(
        Interlocked.Read(ref _impressionListsQueued), Interlocked.Read(ref _impressionListsDropped), Interlocked.Read(ref _impressionRowsWritten),
        Interlocked.Read(ref _impressionWriteFailures), Interlocked.Read(ref _shadowQueued), Interlocked.Read(ref _shadowDropped), Interlocked.Read(ref _shadowStale),
        Interlocked.Read(ref _shadowCompleted), Interlocked.Read(ref _shadowFailures), Interlocked.Read(ref _shadowNoSnapshot), Interlocked.Read(ref _observerFailures));
}

public sealed record RecommendationMetricsSnapshot(
    long ImpressionListsQueued, long ImpressionListsDropped, long ImpressionRowsWritten, long ImpressionWriteFailures,
    long ShadowQueued, long ShadowDropped, long ShadowStale, long ShadowCompleted, long ShadowFailures, long ShadowNoSnapshot, long ObserverFailures);
