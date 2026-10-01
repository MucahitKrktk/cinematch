namespace CineMatch.Application.Recommendations.Analytics;

public enum CriterionStatus
{
    Pass,
    Fail,
    InsufficientData,

    /// <summary>Context only: never approves or blocks a rollout.</summary>
    Info,
}

public sealed record Criterion(string Group, string Name, string Requirement, string Measured, CriterionStatus Status);

public enum RolloutVerdict
{
    /// <summary>A safety or behaviour criterion failed: fix before any wider exposure.</summary>
    NoGo,

    /// <summary>Nothing failed, but the data is not enough to judge yet: keep the shadow sample running.</summary>
    NotEnoughData,

    /// <summary>Every gating criterion passed on enough data: a limited, controlled exposure experiment may be designed.</summary>
    Go,
}

public sealed record RolloutAssessment(RolloutVerdict Verdict, IReadOnlyList<Criterion> Criteria);

/// <summary>Measurements the stored data cannot provide (they come from load tests / offline runs) and the deployment's queue size.</summary>
/// <param name="RequestP95NoiseMs">Run-to-run standard deviation of request p95 without shadow: the smallest p95 difference a load test can resolve.</param>
/// <param name="Context">Extra measured facts (e.g. behaviour under saturation) shown as context rows; they never gate.</param>
public sealed record RolloutInputs(
    int ShadowQueueCapacity = 256, double? SnapshotMegabytes = null, double? RequestOverheadP50Ms = null, double? RequestOverheadP95Ms = null,
    double? RequestP95NoiseMs = null, IReadOnlyList<(string Name, string Measured)>? Context = null);

/// <summary>
/// Go / no-go criteria for taking V2 from shadow to a limited, controlled exposure (a later phase; nothing here starts an experiment).
/// Gating criteria are safety (failures, drops, stale jobs, missing snapshot, observer failures, queue depth, latency, request overhead), data
/// sufficiency (comparisons per evidence bucket, days of coverage, mature outcome samples) and behaviour (V2 shows no match at cold start).
/// The counterfactual outcome comparison is context only — V2 was never shown, so it cannot approve a rollout.
/// </summary>
public static class RolloutCriteria
{
    public const int MinComparisonsPerBucket = 300;
    public const double MinCoverageHours = 14 * 24;
    public const int MinMatureEligibleItems = 2_000;
    public const int MinPositives = 50;

    /// <summary>Above this run-to-run p95 noise a load test cannot resolve a p95 overhead worth gating on: the criterion then asks for a quieter measurement instead of passing.</summary>
    public const double MaxResolvableP95NoiseMs = 25;

    public static RolloutAssessment Evaluate(ShadowAnalyticsReport analytics, OutcomeReport outcomes, RolloutInputs? inputs = null)
    {
        inputs ??= new RolloutInputs();
        var h = analytics.Health;
        var criteria = new List<Criterion>
        {
            Rate("Safety", "Shadow job failure rate", h.ShadowFailed, 0.01),
            Rate("Safety", "Shadow drop rate (queue full)", h.ShadowDropped, 0.01),
            Rate("Safety", "Stale shadow jobs", h.ShadowStale, 0.02),
            Rate("Safety", "Sampled requests without a snapshot", h.ShadowNoSnapshot, 0.05),
            Rate("Safety", "Impression lists dropped", h.ImpressionListsDropped, 0.01),
            Rate("Safety", "Impression write failures", h.ImpressionWriteFailed, 0.01),
            new("Safety", "Observer failures", "= 0", h.ObserverFailures.ToString(), h.Samples == 0 ? CriterionStatus.InsufficientData : h.ObserverFailures == 0 ? CriterionStatus.Pass : CriterionStatus.Fail),
            new("Safety", "Shadow queue depth", $"peak ≤ 50 % of {inputs.ShadowQueueCapacity}", $"peak {h.ShadowQueueMax}",
                h.Samples == 0 ? CriterionStatus.InsufficientData : h.ShadowQueueMax <= inputs.ShadowQueueCapacity / 2 ? CriterionStatus.Pass : CriterionStatus.Fail),
        };

        var all = analytics.Groups.FirstOrDefault(g => g.Surface == "All" && g.Evidence == "All");
        criteria.Add(all is { ShadowLatencyMs.P95: { } p95 }
            ? new Criterion("Safety", "V2 shadow latency (incl. loading the user's state)", "p95 < 150 ms", $"p95 {p95:F0} ms (n={all.Requests})", p95 < 150 ? CriterionStatus.Pass : CriterionStatus.Fail)
            : new Criterion("Safety", "V2 shadow latency (incl. loading the user's state)", "p95 < 150 ms", $"n={all?.Requests ?? 0} (< {analytics.MinSample})", CriterionStatus.InsufficientData));
        // p50 is stable run to run and gates. p95 is noisy in a load test: its tolerance is at least twice the measured noise (never below 10 ms),
        // and when the noise itself exceeds what can be resolved the p95 half cannot be judged (a quieter or longer measurement is needed).
        var noise = inputs.RequestP95NoiseMs ?? 0;
        var p95Limit = Math.Max(10, 2 * noise);
        const string Name = "Request latency with shadow on vs off (paced load test, worst-case 100 % sampling)";
        if (inputs.RequestOverheadP50Ms is { } p50 && inputs.RequestOverheadP95Ms is { } o95)
        {
            var status = p50 > 2 || o95 > p95Limit ? CriterionStatus.Fail : noise > MaxResolvableP95NoiseMs ? CriterionStatus.InsufficientData : CriterionStatus.Pass;
            criteria.Add(new Criterion("Safety", Name, $"p50 ≤ +2 ms; p95 ≤ +{p95Limit:0} ms (twice the noise, at least 10) and noise sd ≤ {MaxResolvableP95NoiseMs:0} ms to be resolvable",
                $"p50 {p50:+0.0;-0.0} ms, p95 {o95:+0.0;-0.0} ms, noise sd {noise:0} ms{(noise > MaxResolvableP95NoiseMs ? " — too noisy to resolve p95" : "")}", status));
        }
        else criteria.Add(new Criterion("Safety", Name, "p50 ≤ +2 ms and p95 within resolvable noise", "not measured", CriterionStatus.InsufficientData));
        criteria.Add(inputs.SnapshotMegabytes is { } mb
            ? new Criterion("Safety", "V2 snapshot memory", "≤ 100 MB", $"{mb:F0} MB", mb <= 100 ? CriterionStatus.Pass : CriterionStatus.Fail)
            : new Criterion("Safety", "V2 snapshot memory", "≤ 100 MB", "not measured", CriterionStatus.InsufficientData));

        foreach (var evidence in ShadowAnalytics.EvidenceLabels.Skip(1))
        {
            var n = analytics.Groups.FirstOrDefault(g => g.Surface == "All" && g.Evidence == evidence)?.Requests ?? 0;
            criteria.Add(new Criterion("Data", $"Comparisons with evidence {evidence}", $"≥ {MinComparisonsPerBucket}", n.ToString(), n >= MinComparisonsPerBucket ? CriterionStatus.Pass : CriterionStatus.InsufficientData));
        }
        criteria.Add(new Criterion("Data", "Days of health coverage", $"≥ {MinCoverageHours / 24:0} days", $"{h.CoveredHours / 24:F1} days", h.CoveredHours >= MinCoverageHours ? CriterionStatus.Pass : CriterionStatus.InsufficientData));

        var v2Only = outcomes.Groups.FirstOrDefault(g => g.Engine == "v2-b3" && g.Surface == "All" && g.Subset == "only");
        var enoughOutcomes = v2Only is { Eligible: >= MinMatureEligibleItems } && v2Only.Liked.Count >= MinPositives;
        criteria.Add(new Criterion("Data", "Mature eligible V2-only suggestions with later likes", $"≥ {MinMatureEligibleItems} items and ≥ {MinPositives} likes",
            $"{v2Only?.Eligible ?? 0} items, {v2Only?.Liked.Count ?? 0} likes", enoughOutcomes ? CriterionStatus.Pass : CriterionStatus.InsufficientData));

        var cold = analytics.Groups.FirstOrDefault(g => g.Surface == "All" && g.Evidence == "0");
        criteria.Add(cold?.NoMatchShare is { } none
            ? new Criterion("Behaviour", "Cold start: V2 shows no personal match", "≥ 99 % of cold-start titles unlabelled", $"{none:P1} (n={cold.Requests})", none >= 0.99 ? CriterionStatus.Pass : CriterionStatus.Fail)
            : new Criterion("Behaviour", "Cold start: V2 shows no personal match", "≥ 99 % of cold-start titles unlabelled", $"n={cold?.Requests ?? 0}", CriterionStatus.InsufficientData));

        var v1Only = outcomes.Groups.FirstOrDefault(g => g.Engine == "v1" && g.Surface == "All" && g.Subset == "only");
        criteria.Add(new Criterion("Context (not a gate)", "Later-like rate: V2-only suggestions (never shown) vs V1-only titles (shown)", "context only",
            $"V2-only {Fmt(v2Only?.Liked)} vs V1-only {Fmt(v1Only?.Liked)}", CriterionStatus.Info));

        foreach (var (name, measured) in inputs.Context ?? []) criteria.Add(new Criterion("Context (not a gate)", name, "context only", measured, CriterionStatus.Info));

        var gating = criteria.Where(c => c.Status != CriterionStatus.Info).ToList();
        var verdict = gating.Any(c => c.Status == CriterionStatus.Fail) ? RolloutVerdict.NoGo
            : gating.Any(c => c.Status == CriterionStatus.InsufficientData) ? RolloutVerdict.NotEnoughData
            : RolloutVerdict.Go;
        return new RolloutAssessment(verdict, criteria);
    }

    private static string Fmt(Proportion? p) => p is { Rate: { } r } ? $"{r:P2} (n={p.N})" : $"n/a (n={p?.N ?? 0})";

    private static Criterion Rate(string group, string name, Proportion p, double max) =>
        new(group, name, $"≤ {max:P0} (n ≥ {p.MinSample})", p.Sufficient ? $"{p.Rate:P2} ({p.Count}/{p.N})" : $"n/a (n={p.N})",
            !p.Sufficient ? CriterionStatus.InsufficientData : p.Rate <= max ? CriterionStatus.Pass : CriterionStatus.Fail);
}
