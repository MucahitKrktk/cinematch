using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Domain.Recommendations;

namespace CineMatch.UnitTests.Recommendations;

/// <summary>Phase 13D: the aggregation never shows a figure below the minimum sample and never mixes up groups.</summary>
public sealed class ShadowAnalyticsTests
{
    private static ShadowRow Row(RecommendationSurface surface = RecommendationSurface.Home, int evidence = 3, double overlap = 0.4, double shadowMs = 30, double servedMs = 20,
        double confidence = 0.8, int tail = 2, string version = "v1", int none = 0, int early = 0, int personalized = 10) =>
        new(surface, 10, overlap, (int)(overlap * 10), 0.5, servedMs, shadowMs, evidence, 10, 6, 1, 0, 3, 0, 4, 1, tail, confidence, none, early, personalized, 0, version, DateTime.UtcNow);

    private static HealthRow Health(int queued = 100, int dropped = 0, int stale = 0, int completed = 100, int failures = 0, int noSnapshot = 0, int observer = 0,
        int impressionQueued = 100, int impressionDropped = 0, int impressionFailures = 0, int shadowMax = 3, double memory = 200, int window = 300) =>
        new(DateTime.UtcNow, window, true, 0.05, impressionQueued, impressionDropped, 1_000, impressionFailures, queued, dropped, stale, completed, failures, noSnapshot, observer,
            5, shadowMax, 30, 60, 500, 1, 0, memory);

    [Fact]
    public void A_proportion_is_withheld_below_the_minimum_sample()
    {
        var small = new Proportion(3, 20, 30);
        Assert.False(small.Sufficient);
        Assert.Null(small.Rate);
        Assert.Null(small.Low);

        var enough = new Proportion(6, 60, 30);
        Assert.Equal(0.1, enough.Rate!.Value, 9);
        Assert.InRange(enough.Low!.Value, 0.04, 0.08);
        Assert.InRange(enough.High!.Value, 0.19, 0.25);
        Assert.False(new Proportion(0, 0, 0).Sufficient); // an empty denominator is never a rate
    }

    [Fact]
    public void The_wilson_interval_is_sensible_at_the_edges()
    {
        var (low, high) = Proportion.Wilson(5, 100);
        Assert.Equal(0.0215, low, 3);
        Assert.Equal(0.1118, high, 3);
        var (zeroLow, zeroHigh) = Proportion.Wilson(0, 50);
        Assert.Equal(0, zeroLow, 9);
        Assert.InRange(zeroHigh, 0.05, 0.09); // zero events in 50 still leaves room for ~7 %
    }

    [Fact]
    public void A_summary_reports_percentiles_only_with_enough_values()
    {
        var values = Enumerable.Range(1, 100).Select(i => (double)i).ToList();
        var summary = Summary.Of(values, 30);
        Assert.Equal(50.5, summary.P50!.Value, 9);
        Assert.Equal(95.05, summary.P95!.Value, 9);
        Assert.Equal(50.5, summary.Mean!.Value, 9);
        Assert.Null(Summary.Of(values.Take(10).ToList(), 30).P50);
    }

    [Fact]
    public void Groups_split_by_surface_and_evidence_and_small_groups_show_counts_only()
    {
        var rows = Enumerable.Range(0, 40).Select(_ => Row(evidence: 3, overlap: 0.5))
            .Concat(Enumerable.Range(0, 10).Select(_ => Row(RecommendationSurface.Swipe, evidence: 0, overlap: 0.1, none: 10, personalized: 0)))
            .ToList();

        var report = ShadowAnalytics.Build(rows, [], 30);

        Assert.Equal(50, report.Requests);
        var all = report.Groups.Single(g => g is { Surface: "All", Evidence: "All" });
        Assert.Equal(50, all.Requests);
        var homeVeteran = report.Groups.Single(g => g is { Surface: "Home", Evidence: "50+" });
        Assert.Equal(40, homeVeteran.Requests);
        Assert.Equal(0.5, homeVeteran.Overlap.Mean!.Value, 9);
        Assert.Equal(1.0, homeVeteran.MeanSourceShare["Popular"]!.Value, 9);
        var swipeCold = report.Groups.Single(g => g is { Surface: "Swipe", Evidence: "0" });
        Assert.Equal(10, swipeCold.Requests);
        Assert.Null(swipeCold.Overlap.Mean); // 10 < 30: no figure
        Assert.Null(swipeCold.NoMatchShare);
        Assert.DoesNotContain(report.Groups, g => g is { Surface: "Home", Evidence: "0" }); // empty groups are not invented
    }

    [Fact]
    public void Latency_percentiles_and_snapshot_shares_are_computed_per_group()
    {
        var rows = Enumerable.Range(1, 100).Select(i => Row(shadowMs: i, servedMs: 10, version: i <= 75 ? "A" : "B")).ToList();
        var report = ShadowAnalytics.Build(rows, [], 30);
        var all = report.Groups.Single(g => g is { Surface: "All", Evidence: "All" });
        Assert.Equal(50.5, all.ShadowLatencyMs.P50!.Value, 9);
        Assert.Equal(10, all.ServedLatencyMs.P50!.Value, 9);
        Assert.Equal(("A", 0.75), (report.Snapshots[0].Version, report.Snapshots[0].Share));
        Assert.Equal(4, report.ByConfidence.Count);
        Assert.Equal(100, report.ByConfidence.Single(c => c.Range == "0.75–1").Requests);
    }

    [Fact]
    public void Health_rates_use_the_right_denominators_and_are_withheld_when_small()
    {
        var health = new[] { Health(queued: 90, dropped: 5, stale: 2, completed: 85, failures: 3, noSnapshot: 5, impressionQueued: 190, impressionDropped: 10, impressionFailures: 1, shadowMax: 40) };
        var report = ShadowAnalytics.Build([], health, 30);
        var h = report.Health;

        Assert.Equal(0.05, h.ShadowDropped.Rate!.Value, 9);        // 5 / (90 + 5 + 5)
        Assert.Equal(0.05, h.ShadowNoSnapshot.Rate!.Value, 9);
        Assert.Equal(2 / 90.0, h.ShadowStale.Rate!.Value, 9);      // of the queued jobs
        Assert.Equal(3 / 90.0, h.ShadowFailed.Rate!.Value, 9);
        Assert.Equal(0.05, h.ImpressionListsDropped.Rate!.Value, 9); // 10 / (190 + 10)
        Assert.Equal(40, h.ShadowQueueMax);

        var tiny = ShadowAnalytics.Build([], [Health(queued: 5, completed: 5, dropped: 0, noSnapshot: 0)], 30);
        Assert.Null(tiny.Health.ShadowFailed.Rate);
        Assert.False(tiny.Health.ShadowFailed.Sufficient);
    }
}
