using CineMatch.Domain.Recommendations;

namespace CineMatch.Application.Recommendations.Analytics;

public enum QualityStatus
{
    Pass,
    Fail,

    /// <summary>Too little data to judge (below the minimum sample).</summary>
    InsufficientData,

    /// <summary>Reported for context; no threshold.</summary>
    Info,
}

public sealed record QualityCheck(string Name, Proportion Value, double? MaxAllowed, QualityStatus Status, string Note);

/// <param name="ExcludedTestUsers">Users left out of attribution by the test-account rule; <paramref name="ExcludedBotUsers"/> by the request-rate rule (counts only).</param>
public sealed record DataQualityReport(int ExcludedTestUsers, int ExcludedBotUsers, IReadOnlyList<QualityCheck> Checks, int SmallGroups, int Groups)
{
    public bool AllPass => Checks.All(c => c.Status is QualityStatus.Pass or QualityStatus.Info);
}

public sealed record DataQualityThresholds(
    double MaxDuplicateImpressions = 0.005, double MaxImpressionDrop = 0.01, double MaxShadowDrop = 0.01, double MaxStale = 0.02,
    double MaxNoSnapshot = 0.05, double MaxShadowFailure = 0.01);

/// <summary>
/// Data-quality guardrails for the validation numbers: duplicate impressions, queue drops, stale shadow jobs, missing snapshots, shadow
/// failures, interaction-before-impression, traffic excluded as test/bot, and how many report groups are too small to show a rate.
/// A check with too little data is <see cref="QualityStatus.InsufficientData"/>, never a silent pass.
/// </summary>
public static class DataQuality
{
    public static DataQualityReport Build(
        IReadOnlyList<ListedItem> served, OutcomeReport outcomes, ShadowAnalyticsReport analytics, int excludedTestUsers, int excludedBotUsers,
        DataQualityThresholds? thresholds = null, int minSample = Proportion.DefaultMinSample)
    {
        thresholds ??= new DataQualityThresholds();
        var duplicates = served.GroupBy(i => (i.UserId, i.MediaId, i.Surface, i.ShownAtUtc)).Where(g => g.Count() > 1).Sum(g => g.Count() - 1);
        var h = analytics.Health;
        var checks = new List<QualityCheck>
        {
            Check("Duplicate impressions (same user, title, surface, moment)", new Proportion(duplicates, served.Count, minSample), thresholds.MaxDuplicateImpressions, "a retry or double write would inflate counts"),
            Check("Impression lists dropped (queue full)", h.ImpressionListsDropped, thresholds.MaxImpressionDrop, "dropped lists are missing impressions"),
            Check("Shadow requests dropped (queue full)", h.ShadowDropped, thresholds.MaxShadowDrop, "sampled requests that got no comparison"),
            Check("Shadow jobs stale (older than MaxJobAge)", h.ShadowStale, thresholds.MaxStale, "the backlog was too long for the comparison to be meaningful"),
            Check("Shadow requests without a snapshot", h.ShadowNoSnapshot, thresholds.MaxNoSnapshot, "expected only right after startup or a first build"),
            Check("Shadow jobs failed", h.ShadowFailed, thresholds.MaxShadowFailure, "errors while computing or storing a comparison"),
            new("Observer failures (counted)", new Proportion(h.ObserverFailures, h.ObserverFailures, 1), 0, h.ObserverFailures == 0 ? QualityStatus.Pass : QualityStatus.Fail, "the measurement hook must never fail"),
            new("Served items already evaluated before the moment (interaction-before-impression)", new Proportion(outcomes.ServedItemsBeforeImpression, outcomes.ServedItems, minSample), null, QualityStatus.Info,
                "excluded from outcome rates; Home hides most of them by rule, Discover \"Sana özel\" does not"),
        };
        var small = outcomes.Groups.Count(g => !g.Liked.Sufficient) + analytics.Groups.Count(g => g.Requests < minSample);
        return new DataQualityReport(excludedTestUsers, excludedBotUsers, checks, small, outcomes.Groups.Count + analytics.Groups.Count);
    }

    private static QualityCheck Check(string name, Proportion value, double max, string note) =>
        new(name, value, max, !value.Sufficient ? QualityStatus.InsufficientData : value.Rate <= max ? QualityStatus.Pass : QualityStatus.Fail, note);
}
