using System.Text;
using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Evaluation.Latency;

namespace CineMatch.Evaluation.Reporting;

public sealed record ValidationInputs(
    string Source, DateTime FromUtc, DateTime ToUtc, int MinSample, IReadOnlyList<ListedItem> Served, ShadowAnalyticsReport Analytics, IReadOnlyList<OutcomeReport> Outcomes,
    DataQualityReport Quality, CalibrationDataset Dataset, RolloutAssessment Assessment, IReadOnlyList<LoadRun>? LoadRuns, double? SnapshotMegabytes, string? Note = null);

/// <summary>Markdown for the Phase 13D shadow validation: rollout design, analytics, outcome attribution, data quality, operations, sufficiency, go / no-go.</summary>
public static class ShadowValidationReport
{
    public static string Build(ValidationInputs r)
    {
        var md = new StringBuilder("# Shadow validation (Phase 13D)\n\n");
        md.Append($"Source: `{r.Source}` · period {r.FromUtc:yyyy-MM-dd HH:mm} → {r.ToUtc:yyyy-MM-dd HH:mm} UTC · minimum sample per figure: {r.MinSample} (below it a figure is shown as `n/a (n=…)`).\n\n");
        if (!string.IsNullOrWhiteSpace(r.Note)) md.Append($"> **{r.Note}**\n\n");
        md.Append("> B3 is frozen and production still serves V1. Shadow V2 is never shown to a user: everything below about V2 is an **offline diagnostic**, never a click-through rate or a causal claim.\n\n");

        Rollout(md, r);
        Analytics(md, r.Analytics);
        Outcomes(md, r.Outcomes);
        Quality(md, r.Quality);
        Operations(md, r);
        Sufficiency(md, r);
        Verdict(md, r);
        return md.ToString();
    }

    private static void Rollout(StringBuilder md, ValidationInputs r)
    {
        md.Append("## 1. Shadow rollout design\n\n");
        md.Append("| Setting (`Recommendations:Shadow:…`) | Meaning |\n|---|---|\n");
        md.Append("| `Enabled` | Master switch, **off by default**. Read live: setting it to `false` stops new comparisons at once, queued jobs are dropped, the snapshot is released within ~10 s. |\n");
        md.Append("| `SampleRate` | Share of **users** (0–1). Default 0.05 — enabling shadow never means 100 %. |\n");
        md.Append("| `SamplingSalt` | Cohort selector: a user is in the sample when `hash(salt, userId) < SampleRate`. Deterministic: the same user stays in (or out) across requests, restarts and instances; raising the rate only adds users; a new salt draws a different cohort. |\n");
        md.Append("| `MaxJobAge` | A queued comparison older than this is dropped (state has moved on). |\n");
        md.Append("| `RecordLists` | Also store what V2 would have suggested (user-linked, 30 days, cascades with the user) so later interactions can be checked against it; off = anonymous comparison rows only. |\n\n");
        md.Append("**Recommended rollout** (nothing here enables anything automatically): start with `Enabled=true, SampleRate=0.01` for at least 7 days; move to 5 % only if every *Safety* criterion in section 7 passes; hold 5 % for 14 days; 25 % only with data-sufficiency criteria passing; no step to 100 % is proposed by this phase. ")
          .Append("Abort at any step by setting `Enabled=false` (no restart) — expected effect is immediate on new requests. Each step needs its own `shadow-validation` run on a restored copy or replica of the database.\n\n");
    }

    private static void Analytics(StringBuilder md, ShadowAnalyticsReport a)
    {
        md.Append($"## 2. Shadow analytics ({a.Requests} stored comparison(s))\n\n");
        md.Append("Comparison rows are anonymous, so they include every sampled request (test accounts cannot be removed from them; their share is counted in section 4).\n\n");
        md.Append("| Surface | Evidence | Requests | V1 p50 / p95 ms | V2 shadow p50 / p95 ms | Top-K overlap mean (p50) | Rank corr. mean | Tail share | No-match share |\n|---|---|---|---|---|---|---|---|---|\n");
        foreach (var g in a.Groups.Where(g => g.Requests > 0 || g is { Surface: "All", Evidence: "All" }))
            md.Append($"| {g.Surface} | {g.Evidence} | {g.Requests} | {Lat(g.ServedLatencyMs)} | {Lat(g.ShadowLatencyMs)} | {N(g.Overlap.Mean)} ({N(g.Overlap.P50)}) | {N(g.RankCorrelation.Mean)} | {Pct(g.MeanTailShare)} | {Pct(g.NoMatchShare)} |\n");

        md.Append("\nCandidate-source distribution (mean share of the shadow list produced by each source; a title can have several):\n\n| Surface | Evidence | ");
        var names = a.Groups.First().MeanSourceShare.Keys.ToList();
        md.Append(string.Join(" | ", names)).Append(" |\n|---|---|").Append(string.Concat(names.Select(_ => "---|"))).Append('\n');
        foreach (var g in a.Groups.Where(g => g.Surface == "All"))
            md.Append($"| {g.Surface} | {g.Evidence} | {string.Join(" | ", names.Select(n => Pct(g.MeanSourceShare[n])))} |\n");

        md.Append("\nBy V2 profile confidence:\n\n| Confidence | Requests | Overlap mean |\n|---|---|---|\n");
        foreach (var c in a.ByConfidence) md.Append($"| {c.Range} | {c.Requests} | {N(c.Overlap.Mean)} |\n");
        md.Append("\nSnapshot versions used:\n\n| Version | Requests | Share |\n|---|---|---|\n");
        foreach (var s in a.Snapshots) md.Append($"| `{s.Version}` | {s.Requests} | {s.Share:P1} |\n");
        if (a.Snapshots.Count == 0) md.Append("| – | 0 | – |\n");
        md.Append('\n');
    }

    private static void Outcomes(StringBuilder md, IReadOnlyList<OutcomeReport> reports)
    {
        md.Append("## 3. Outcome attribution\n\n");
        md.Append("Interaction events joined to list items strictly after the moment the list was served, inside the window. **V1 rows are exposure outcomes** (the user saw the title). ")
          .Append("**V2 rows are a counterfactual diagnostic**: \"did the user later engage with a title V2 would have suggested?\" — V2 was never shown, so these are not click-through rates and say nothing causal. ")
          .Append("Only the paired-moment groups (same user, surface and moment) compare like with like; titles the user already had a state on before the moment, and items whose window is still open, are excluded.\n\n");
        foreach (var report in reports)
        {
            md.Append($"### Window {report.Window.TotalHours:0.##} h (as of {report.AsOfUtc:yyyy-MM-dd HH:mm} UTC) — {report.ServedMoments} served moment(s), {report.ShadowMoments} shadow moment(s), {report.PairedMoments} paired\n\n");
            md.Append("| Surface | Engine | Subset | Exposed? | Listed | Immature | Prior state | Eligible | Like / item | Dislike / item | Watchlist / item | Swipe like | Swipe dislike | Any outcome | Hours to first (p50 / p95) |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (var g in report.Groups.Where(g => g.Listed > 0 || g.Surface == "All"))
                md.Append($"| {g.Surface} | {g.Engine} | {g.Subset} | {(g.Exposed ? "yes" : "no (counterfactual)")} | {g.Listed} | {g.Immature} | {g.Ineligible} | {g.Eligible} | {Rate(g.Liked)} | {Rate(g.Disliked)} | {Rate(g.Watchlisted)} | {Rate(g.SwipeLiked)} | {Rate(g.SwipeDisliked)} | {Rate(g.AnyOutcome)} | {H(g.HoursToFirstOutcome)} |\n");
            md.Append('\n');
        }
    }

    private static void Quality(StringBuilder md, DataQualityReport q)
    {
        md.Append("## 4. Data-quality guardrails\n\n");
        md.Append($"Traffic left out of user-linked figures: {q.ExcludedTestUsers} test account(s) (e-mail suffix rule, nothing printed), {q.ExcludedBotUsers} request-rate outlier(s). Groups too small to show a rate: {q.SmallGroups} of {q.Groups}.\n\n");
        md.Append("| Check | Value | Limit | Status | Note |\n|---|---|---|---|---|\n");
        foreach (var c in q.Checks)
            md.Append($"| {c.Name} | {(c.Value.Sufficient ? $"{c.Value.Rate:P2} ({c.Value.Count}/{c.Value.N})" : $"n/a (n={c.Value.N})")} | {(c.MaxAllowed is { } m ? $"≤ {m:P1}" : "–")} | {c.Status} | {c.Note} |\n");
        md.Append('\n');
    }

    private static void Operations(StringBuilder md, ValidationInputs r)
    {
        var h = r.Analytics.Health;
        md.Append("## 5. Operational metrics\n\n### From the stored health samples\n\n");
        md.Append($"{h.Samples} sample(s) covering {h.CoveredHours:F1} h.\n\n| Metric | Value |\n|---|---|\n");
        md.Append($"| Shadow drop rate (queue full) | {Rate(h.ShadowDropped)} |\n| Shadow sampled requests without snapshot | {Rate(h.ShadowNoSnapshot)} |\n| Shadow stale jobs | {Rate(h.ShadowStale)} |\n| Shadow job failures | {Rate(h.ShadowFailed)} |\n| Shadow jobs completed | {Rate(h.ShadowCompleted)} |\n");
        md.Append($"| Impression lists dropped | {Rate(h.ImpressionListsDropped)} |\n| Impression write failures | {Rate(h.ImpressionWriteFailed)} |\n| Observer failures | {h.ObserverFailures} |\n");
        md.Append($"| Deepest queues (shadow / impressions) | {h.ShadowQueueMax} / {h.ImpressionQueueMax} |\n| Managed heap MB (min / p50 / p95) | {(h.ManagedMemoryMegabytes.P50 is null ? $"n/a (n={h.ManagedMemoryMegabytes.N})" : $"{h.ManagedMemoryMegabytes.P50:F0} / {h.ManagedMemoryMegabytes.P95:F0}")} |\n| Snapshot titles / rebuilds / failed rebuilds | {h.SnapshotTitles?.ToString() ?? "–"} / {h.SnapshotRebuilds} / {h.SnapshotFailures} |\n\n");

        if (r.LoadRuns is not { Count: > 0 } runs)
        {
            md.Append("### Load test\n\nNot run for this report (`shadow-loadtest`).\n\n");
            return;
        }
        md.Append("### Load test (12K perf database, real services and workers in process)\n\n");
        md.Append("Same request script per row (Home 50 %, Swipe 30 %, \"Sana özel\" 20 %, many users), mean of the rounds. Database figures are `pg_stat_database` deltas per request (they include the script's own queries; compare rows).\n\n");
        md.Append("| Scenario | Configuration | Runs | Request p50 / p95 ms | DB xacts / req | DB tuples returned / req | DB tuples inserted / req | DB buffer hits / req | Shadow queued / completed | Dropped | Stale | Failed | Queue max (shadow / impr.) | Shadow job p50 / p95 ms | Snapshot MB |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var g in runs.GroupBy(x => (x.Scenario, x.Config)).OrderBy(g => g.Key.Scenario).ThenBy(g => g.Key.Config))
        {
            double M(Func<LoadRun, double> f) => g.Average(f);
            md.Append($"| {g.Key.Scenario} | {g.Key.Config} | {g.Count()} | {M(x => x.P50Ms):F1} / {M(x => x.P95Ms):F1} | {M(x => x.DbTransactionsPerRequest):F1} | {M(x => x.DbTuplesReturnedPerRequest):F0} | {M(x => x.DbTuplesInsertedPerRequest):F1} | {M(x => x.DbBufferHitsPerRequest):F0} | {M(x => x.ShadowQueued):F0} / {M(x => x.ShadowCompleted):F0} | {M(x => x.ShadowDropped):F0} | {M(x => x.ShadowStale):F0} | {M(x => x.ShadowFailures):F0} | {g.Max(x => x.ShadowQueueMax)} / {g.Max(x => x.ImpressionQueueMax)} | {M(x => x.ShadowJobP50Ms):F1} / {M(x => x.ShadowJobP95Ms):F1} | {M(x => x.SnapshotMegabytes):F0} |\n");
        }
        md.Append('\n');
    }

    private static void Sufficiency(StringBuilder md, ValidationInputs r)
    {
        var d = r.Dataset;
        var lists = r.Served.Select(i => (i.UserId, i.Surface, i.ShownAtUtc)).Distinct().Count();
        var days = Math.Max(1, (r.ToUtc - r.FromUtc).TotalDays);
        var users = r.Served.Select(i => i.UserId).Distinct().Count();
        md.Append("## 6. Real-data sufficiency\n\n");
        md.Append($"Served (V1) impressions in the period: {r.Served.Count} items in {lists} list(s) from {users} user(s) — {lists / days:F1} lists/day.\n\n");
        md.Append("| Evidence bucket | Share of served lists | Comparisons/day at 1 % | at 5 % | at 25 % | at 100 % | Days to 300 comparisons at 5 % |\n|---|---|---|---|---|---|---|\n");
        var rows = d.Rows.Where(x => x.Position == 1).ToList(); // one row per list
        for (var b = 0; b < 4; b++)
        {
            var share = rows.Count == 0 ? 0 : rows.Count(x => x.EvidenceBucket == b) / (double)rows.Count;
            double PerDay(double rate) => lists / days * share * rate;
            md.Append($"| {ShadowAnalytics.EvidenceLabels[b]} | {(rows.Count == 0 ? "n/a" : share.ToString("P0"))} | {PerDay(0.01):F1} | {PerDay(0.05):F1} | {PerDay(0.25):F1} | {PerDay(1):F1} | {(PerDay(0.05) <= 0 ? "no traffic" : (300 / PerDay(0.05)).ToString("F0"))} |\n");
        }
        md.Append($"\nProjection assumes today's traffic and evidence mix stay the same; with no traffic the days are undefined.\n\n");
        md.Append("### Match-calibration dataset (collect only — nothing is fitted, no percentage is produced)\n\n");
        var s = d.Sufficiency;
        md.Append($"Rows (one per served item): {s.Rows}, from {s.Users} pseudonymous user key(s); usable (window over, no prior state): {s.Usable}; usable in V2's *confident* state: {s.UsableConfident} with {s.PositivesConfident} later likes. ")
          .Append($"Fitting bar (mirrors `MatchCalibrationTable.Assess`): ≥ {s.RequiredConfident} confident rows and ≥ {s.RequiredPositives} positives → **{(s.EnoughToConsiderFitting ? "enough to consider fitting" : "not enough, keep collecting")}** ({Math.Min(100, 100.0 * s.UsableConfident / s.RequiredConfident):F0} % of rows, {Math.Min(100, 100.0 * s.PositivesConfident / s.RequiredPositives):F0} % of positives).\n\n");
    }

    private static void Verdict(StringBuilder md, ValidationInputs r)
    {
        var a = r.Assessment;
        md.Append("## 7. Go / no-go for a limited V2 rollout\n\n");
        md.Append($"**Verdict: {a.Verdict switch { RolloutVerdict.Go => "GO — a limited, controlled exposure experiment may be designed (not started by this phase)", RolloutVerdict.NoGo => "NO-GO — a criterion failed", _ => "NOT ENOUGH DATA — keep the shadow sample running" }}**\n\n");
        md.Append("| Group | Criterion | Requirement | Measured | Status |\n|---|---|---|---|---|\n");
        foreach (var c in a.Criteria) md.Append($"| {c.Group} | {c.Name} | {c.Requirement} | {c.Measured} | {c.Status} |\n");
        md.Append("\nThe counterfactual comparison is context only. \"Go\" here means \"safe and measurable enough to design a controlled exposure test\", never \"V2 is better\": only exposing V2 to real users, with a proper experiment, can show that.\n");
    }

    private static string Lat(Summary s) => s.P50 is null ? $"n/a (n={s.N})" : $"{s.P50:F0} / {s.P95:F0}";
    private static string N(double? v) => v is { } x ? x.ToString("F2") : "n/a";
    private static string Pct(double? v) => v is { } x ? x.ToString("P0") : "n/a";
    private static string Rate(Proportion p) => p.Rate is { } r ? $"{r:P2} [{p.Low:P1}–{p.High:P1}] ({p.Count}/{p.N})" : $"n/a (n={p.N})";
    private static string H(Summary s) => s.P50 is null ? $"n/a (n={s.N})" : $"{s.P50:F1} / {s.P95:F1}";
}
