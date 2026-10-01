using CineMatch.Domain.Recommendations;

namespace CineMatch.Application.Recommendations.Analytics;

/// <summary>One stored shadow comparison (anonymous), reduced to what the report needs.</summary>
public sealed record ShadowRow(
    RecommendationSurface Surface, int K, double Overlap, int Shared, double? RankCorrelation, double ServedMs, double ShadowMs, int EvidenceBucket,
    int SourcePopular, int SourceGenre, int SourceDirector, int SourceCast, int SourceAttributes, int SourceTrend, int SourceNeighbor, int SourceExploration,
    int Tail, double ShadowConfidence, int LabelNone, int LabelEarly, int LabelPersonalized, int LabelStrong, string SnapshotVersion, DateTime CreatedAtUtc);

/// <summary>One stored operational sample (anonymous counters and gauges).</summary>
public sealed record HealthRow(
    DateTime SampledAtUtc, int WindowSeconds, bool ShadowEnabled, double SampleRate,
    int ImpressionQueued, int ImpressionDropped, int ImpressionRowsWritten, int ImpressionWriteFailures,
    int ShadowQueued, int ShadowDropped, int ShadowStale, int ShadowCompleted, int ShadowFailures, int ShadowNoSnapshot, int ObserverFailures,
    int ImpressionQueueMax, int ShadowQueueMax, int SnapshotTitles, int SnapshotAgeSeconds, int SnapshotBuildMilliseconds, int SnapshotRebuilds, int SnapshotFailures,
    double ManagedMemoryMegabytes);

/// <param name="Surface">"All" or a surface name.</param>
/// <param name="Evidence">"All" or "0" / "1–9" / "10–49" / "50+" interactions with a state.</param>
public sealed record ShadowGroup(
    string Surface, string Evidence, int Requests, Summary ServedLatencyMs, Summary ShadowLatencyMs, Summary Overlap, Summary RankCorrelation,
    double? MeanTailShare, IReadOnlyDictionary<string, double?> MeanSourceShare, double? NoMatchShare, double? EarlyLabelShare, double? PersonalizedLabelShare, Summary ShadowConfidence);

public sealed record ConfidenceBucket(string Range, Summary Overlap, int Requests);

public sealed record SnapshotUse(string Version, int Requests, double Share);

public sealed record HealthSummary(
    int Samples, double CoveredHours,
    Proportion ShadowDropped, Proportion ShadowNoSnapshot, Proportion ShadowStale, Proportion ShadowFailed, Proportion ShadowCompleted,
    Proportion ImpressionListsDropped, Proportion ImpressionWriteFailed, int ObserverFailures,
    int ShadowQueueMax, int ImpressionQueueMax, Summary ManagedMemoryMegabytes, int? SnapshotTitles, int SnapshotRebuilds, int SnapshotFailures);

public sealed record ShadowAnalyticsReport(
    int MinSample, int Requests, IReadOnlyList<ShadowGroup> Groups, IReadOnlyList<ConfidenceBucket> ByConfidence, IReadOnlyList<SnapshotUse> Snapshots, HealthSummary Health);

/// <summary>
/// Reduces stored shadow comparisons and health samples to the validation report: request counts, latency p50/p95 of both engines, top-K
/// overlap, rank correlation, source and label distribution, by surface and by evidence bucket (0 / 1–9 / 10–49 / 50+), plus failure, drop
/// and stale rates. Every figure carries its sample size and is withheld (null) below the minimum sample.
/// </summary>
public static class ShadowAnalytics
{
    public static readonly string[] EvidenceLabels = ["0", "1–9", "10–49", "50+"];

    public static ShadowAnalyticsReport Build(IReadOnlyList<ShadowRow> rows, IReadOnlyList<HealthRow> health, int minSample = Proportion.DefaultMinSample)
    {
        var groups = new List<ShadowGroup>();
        var surfaces = new[] { "All" }.Concat(Enum.GetNames<RecommendationSurface>()).ToList();
        foreach (var surface in surfaces)
            foreach (var evidence in new[] { "All" }.Concat(EvidenceLabels))
            {
                var slice = rows.Where(r => (surface == "All" || r.Surface.ToString() == surface) && (evidence == "All" || EvidenceLabels[Math.Clamp(r.EvidenceBucket, 0, 3)] == evidence)).ToList();
                if (slice.Count > 0 || evidence == "All") groups.Add(Group(surface, evidence, slice, minSample));
            }

        (string Range, double From, double To)[] ranges = [("0–0.25", 0, 0.25), ("0.25–0.5", 0.25, 0.5), ("0.5–0.75", 0.5, 0.75), ("0.75–1", 0.75, 1.0001)];
        var byConfidence = ranges.Select(r =>
        {
            var slice = rows.Where(x => x.ShadowConfidence >= r.From && x.ShadowConfidence < r.To).ToList();
            return new ConfidenceBucket(r.Range, Summary.Of(slice.Select(x => x.Overlap).ToList(), minSample), slice.Count);
        }).ToList();

        var snapshots = rows.GroupBy(r => r.SnapshotVersion).OrderByDescending(g => g.Count()).Take(10)
            .Select(g => new SnapshotUse(g.Key, g.Count(), rows.Count == 0 ? 0 : g.Count() / (double)rows.Count)).ToList();

        return new ShadowAnalyticsReport(minSample, rows.Count, groups, byConfidence, snapshots, Health(health, minSample));
    }

    private static ShadowGroup Group(string surface, string evidence, IReadOnlyList<ShadowRow> rows, int minSample)
    {
        double? Mean(Func<ShadowRow, double> f) => rows.Count >= minSample ? rows.Average(f) : null;
        double Share(int count, ShadowRow r) => r.K == 0 ? 0 : count / (double)r.K;
        var sources = new Dictionary<string, double?>
        {
            ["Popular"] = Mean(r => Share(r.SourcePopular, r)),
            ["Genre"] = Mean(r => Share(r.SourceGenre, r)),
            ["Director"] = Mean(r => Share(r.SourceDirector, r)),
            ["Cast"] = Mean(r => Share(r.SourceCast, r)),
            ["Attributes"] = Mean(r => Share(r.SourceAttributes, r)),
            ["Trend"] = Mean(r => Share(r.SourceTrend, r)),
            ["Neighbor"] = Mean(r => Share(r.SourceNeighbor, r)),
            ["Exploration"] = Mean(r => Share(r.SourceExploration, r)),
        };
        return new ShadowGroup(surface, evidence, rows.Count,
            Summary.Of(rows.Select(r => r.ServedMs).ToList(), minSample), Summary.Of(rows.Select(r => r.ShadowMs).ToList(), minSample),
            Summary.Of(rows.Select(r => r.Overlap).ToList(), minSample), Summary.Of(rows.Where(r => r.RankCorrelation is not null).Select(r => r.RankCorrelation!.Value).ToList(), minSample),
            Mean(r => Share(r.Tail, r)), sources,
            Mean(r => Share(r.LabelNone, r)), Mean(r => Share(r.LabelEarly, r)), Mean(r => Share(r.LabelPersonalized + r.LabelStrong, r)),
            Summary.Of(rows.Select(r => r.ShadowConfidence).ToList(), minSample));
    }

    private static HealthSummary Health(IReadOnlyList<HealthRow> h, int minSample)
    {
        var offered = h.Sum(x => x.ShadowQueued + x.ShadowDropped + x.ShadowNoSnapshot);
        var queued = h.Sum(x => x.ShadowQueued);
        var impressionLists = h.Sum(x => x.ImpressionQueued + x.ImpressionDropped);
        var latest = h.OrderByDescending(x => x.SampledAtUtc).FirstOrDefault();
        return new HealthSummary(
            h.Count, h.Sum(x => x.WindowSeconds) / 3600.0,
            new Proportion(h.Sum(x => x.ShadowDropped), offered, minSample), new Proportion(h.Sum(x => x.ShadowNoSnapshot), offered, minSample),
            new Proportion(h.Sum(x => x.ShadowStale), queued, minSample), new Proportion(h.Sum(x => x.ShadowFailures), queued, minSample),
            new Proportion(h.Sum(x => x.ShadowCompleted), queued, minSample),
            new Proportion(h.Sum(x => x.ImpressionDropped), impressionLists, minSample),
            new Proportion(h.Sum(x => x.ImpressionWriteFailures), h.Sum(x => x.ImpressionQueued), minSample),
            h.Sum(x => x.ObserverFailures), h.Count == 0 ? 0 : h.Max(x => x.ShadowQueueMax), h.Count == 0 ? 0 : h.Max(x => x.ImpressionQueueMax),
            Summary.Of(h.Select(x => x.ManagedMemoryMegabytes).ToList(), Math.Min(minSample, 3)), latest is { SnapshotTitles: > 0 } ? latest.SnapshotTitles : null,
            h.Sum(x => x.SnapshotRebuilds), h.Sum(x => x.SnapshotFailures));
    }
}
