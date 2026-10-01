using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Interactions;
using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Metrics;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.Evaluation.Evaluation;

/// <summary>Share of the Home top-10 that the user had already evaluated (state in the history the engine sees).</summary>
public sealed record StateShare(string Engine, int Items, double Favorite, double LikeOnly, double Dislike, double Watched, double WatchlistOnly,
    double SkippedOnly, double LikedOrFavorite, double AnyState);

/// <summary>Level-protocol attribution for one engine at one history depth (same users and test window as <see cref="LevelsExperiment"/>).</summary>
/// <param name="KnownState">Top-10 titles with a state in the engine's history (already evaluated by the user, known to the engine).</param>
/// <param name="HiddenSeen">Top-10 titles the user interacted with in events the engine does not see (after the history, before the test window):
/// the protocol counts them as misses, though they are not "unknown" to the user.</param>
/// <param name="NdcgWithoutSeen">Diagnostic only: NDCG@10 after removing every title the user met in the first 500 interactions.</param>
public sealed record LevelAttribution(string Engine, int Level, int Users, double Ndcg, double DeltaVsV1, double CiLow, double CiHigh,
    double KnownState, double HiddenSeen, double HiddenSeenLiked, double Fresh, double NdcgWithoutSeen, double DeltaWithoutSeenVsV1, double CiLowWithoutSeen, double CiHighWithoutSeen);

/// <summary>How informative is each score component? Mean per-user AUC of relevant vs. other unseen titles in the fixed pool.</summary>
public sealed record SignalAuc(int Level, int Users, double MeanConfidence, double ActualPersonalWeight, double AucPrior, double AucAffinity,
    IReadOnlyDictionary<string, double> AucByPersonalWeight);

/// <summary>Where the relevant (later liked) titles of the level protocol sit.</summary>
public sealed record RelevantDistribution(int Level, int Users, double RelevantPerUser, double InTop100Popular, double InTop500Popular, double InTop1500Popular,
    double MedianPopularityRank, double InV2CandidatePool);

public sealed record RankBucket(string Ranks, int Items, double RelevantRate);

/// <summary>Later-liked rate of Home list items by position group, slot role and candidate lane (head = popular pool, tail = long tail).</summary>
public sealed record ClassHitRate(string Engine, string Positions, string Slot, string Lane, int Items, double HitRate);

/// <summary>One composition variant on the main benchmark (sensitivity / diagnostic; never selected by score).</summary>
public sealed record VariantResult(string Name, string Description, EvaluationResult Home, ComparisonResult VsB1, ComparisonResult VsV1);

/// <summary>Later-liked rate by decile of personal affinity (items shown in "Sana özel", top-50), with the match % range the decile maps to.</summary>
public sealed record AffinityDecile(int Decile, int Items, double AffinityMin, double AffinityMax, int MatchMin, int MatchMax, double RelevantRate);

public sealed record SlotReport(IReadOnlyList<ClassHitRate> ClassHitRates, IReadOnlyList<VariantResult> Sensitivity, IReadOnlyList<VariantResult> FamilyDiagnostics,
    IReadOnlyList<AffinityDecile> AffinityDeciles);

public sealed record AttributionReport(
    IReadOnlyList<StateShare> ExistingInteractions,
    IReadOnlyList<EvaluationResult> WhatIfExcluded,
    IReadOnlyList<ComparisonResult> WhatIfComparisons,
    IReadOnlyList<LevelAttribution> Levels,
    IReadOnlyList<SignalAuc> Auc,
    IReadOnlyList<RelevantDistribution> Relevant,
    IReadOnlyDictionary<string, IReadOnlyList<RankBucket>> RankCalibration);

/// <summary>Removes titles the user has already evaluated from an engine's list (what-if measurement, not a production rule).</summary>
public sealed class ExcludingRecommender(IRecommender inner, Func<UserMediaInteraction, bool> exclude, string suffix) : IRecommender
{
    public string Name => inner.Name + suffix;

    public IReadOnlyList<Recommendation> Recommend(EvalDataset data, IReadOnlyList<EvalEvent> history, Surface surface, int count, DateTime nowUtc)
    {
        var banned = V1Recommender.BuildStates(history).Values.Where(exclude).Select(s => s.MediaId).ToHashSet();
        return inner.Recommend(data, history, surface, count * 3 + 40, nowUtc).Where(r => !banned.Contains(r.MediaId)).Take(count).ToList();
    }
}

/// <summary>
/// Phase 13B.3 attribution: measured before any design change. Diagnostics use engine variants that are never adopted
/// (single feature family, other personal weights) purely to attribute where a difference comes from.
/// </summary>
public static class Attribution
{
    public static readonly int[] Levels = [5, 50, 500];
    private const int BootstrapSamples = 2_000;

    public static IReadOnlyList<StateShare> ExistingInteractions(EvalDataset data, IReadOnlyList<OfflineEvaluator.Split> splits, IEnumerable<IRecommender> engines)
    {
        var result = new List<StateShare>();
        foreach (var engine in engines)
        {
            double fav = 0, like = 0, dislike = 0, watched = 0, watchlist = 0, skipped = 0;
            var items = 0;
            foreach (var s in splits)
            {
                var states = V1Recommender.BuildStates(s.History);
                var skips = s.History.Where(e => e.Action == EvalAction.Skip).Select(e => e.MediaId).ToHashSet();
                foreach (var r in engine.Recommend(data, s.History, Surface.Home, 10, s.Now))
                {
                    items++;
                    if (states.TryGetValue(r.MediaId, out var st))
                    {
                        if (st.IsFavorite) fav++;
                        else if (st.Reaction == Reaction.Like) like++;
                        else if (st.Reaction == Reaction.Dislike) dislike++;
                        else if (st.IsWatched) watched++;
                        else if (st.InWatchlist) watchlist++;
                    }
                    else if (skips.Contains(r.MediaId)) skipped++;
                }
            }
            double P(double x) => items == 0 ? 0 : x / items;
            result.Add(new StateShare(engine.Name, items, P(fav), P(like), P(dislike), P(watched), P(watchlist), P(skipped), P(fav + like), P(fav + like + dislike + watched + watchlist)));
        }
        return result;
    }

    public static IReadOnlyList<RankBucket> RankCalibration(IRecommender engine, EvalDataset data, IReadOnlyList<OfflineEvaluator.Split> splits)
    {
        (int From, int To)[] ranges = [(1, 3), (4, 10), (11, 20), (21, 50)];
        var counts = new (int Items, int Hits)[ranges.Length];
        foreach (var s in splits)
        {
            var recs = engine.Recommend(data, s.History, Surface.ForYou, 50, s.Now);
            for (var i = 0; i < recs.Count; i++)
            {
                var b = Array.FindIndex(ranges, r => i + 1 >= r.From && i + 1 <= r.To);
                counts[b] = (counts[b].Items + 1, counts[b].Hits + (s.Relevant.Contains(recs[i].MediaId) ? 1 : 0));
            }
        }
        return ranges.Select((r, i) => new RankBucket($"{r.From}–{r.To}", counts[i].Items, counts[i].Items == 0 ? 0 : (double)counts[i].Hits / counts[i].Items)).ToList();
    }

    public static IReadOnlyList<ClassHitRate> ClassHitRates(EvalDataset data, IReadOnlyList<OfflineEvaluator.Split> splits, V2Recommender engine)
    {
        var counts = new Dictionary<(string Positions, string Slot, string Lane), (int Items, int Hits)>();
        var pattern = engine.Options.UseHybridComposition ? engine.Options.SlotPattern : null;
        foreach (var s in splits)
        {
            var recs = engine.RecommendDetailed(data, s.History, Surface.Home, 20, s.Now);
            for (var i = 0; i < recs.Count; i++)
            {
                var r = recs[i];
                var slot = r.Exploration ? "E" : pattern is null ? "-" : pattern[i % 10] == 'D' ? "D" : "R";
                var key = (i < 10 ? "1–10" : "11–20", slot, r.Sources.HasFlag(CandidateSource.Popular) ? "head" : "tail");
                var (items, hits) = counts.GetValueOrDefault(key);
                counts[key] = (items + 1, hits + (s.Relevant.Contains(r.Score.MediaId) ? 1 : 0));
            }
        }
        return counts.OrderBy(kv => kv.Key.Positions).ThenBy(kv => kv.Key.Slot).ThenBy(kv => kv.Key.Lane)
            .Select(kv => new ClassHitRate(engine.Name, kv.Key.Positions, kv.Key.Slot, kv.Key.Lane, kv.Value.Items, kv.Value.Items == 0 ? 0 : (double)kv.Value.Hits / kv.Value.Items)).ToList();
    }

    /// <summary>
    /// Is the personal signal behind match % informative even though the displayed percentage is not calibrated? Items of the
    /// engine's "Sana özel" top-50 are grouped by affinity decile; a rising rate with a match % range that hardly moves means the
    /// problem is the scale mapping (50 + 49·affinity), not the ranking or the signal.
    /// </summary>
    public static IReadOnlyList<AffinityDecile> AffinityDeciles(EvalDataset data, IReadOnlyList<OfflineEvaluator.Split> splits, V2Recommender engine)
    {
        var items = new List<(double Affinity, int Match, bool Relevant)>();
        foreach (var s in splits)
            foreach (var r in engine.RecommendDetailed(data, s.History, Surface.ForYou, 50, s.Now))
                if (r.Score.PersonalMatch is { } match) items.Add((r.Score.Affinity, match, s.Relevant.Contains(r.Score.MediaId)));
        var ordered = items.OrderBy(i => i.Affinity).ToList();
        return Enumerable.Range(0, 10).Select(d =>
        {
            var slice = ordered.Skip(d * ordered.Count / 10).Take((d + 1) * ordered.Count / 10 - d * ordered.Count / 10).ToList();
            return new AffinityDecile(d + 1, slice.Count, slice.Min(i => i.Affinity), slice.Max(i => i.Affinity), slice.Min(i => i.Match), slice.Max(i => i.Match),
                slice.Count(i => i.Relevant) / (double)slice.Count);
        }).ToList();
    }

    private sealed record Case(EvalUser User, HashSet<Guid> SeenBefore, HashSet<Guid> Relevant, DateTime Now);

    /// <summary>The users and test windows of <see cref="LevelsExperiment"/> (same protocol).</summary>
    private static List<Case> Cases(EvalDataset data)
    {
        var cases = new List<Case>();
        foreach (var user in data.Users.Where(u => u.Events.Count >= LevelsExperiment.TestStart + LevelsExperiment.Window))
        {
            var seenBefore = user.Events.Take(LevelsExperiment.TestStart).Select(e => e.MediaId).ToHashSet();
            var window = user.Events.Skip(LevelsExperiment.TestStart).Take(LevelsExperiment.Window).Where(e => !seenBefore.Contains(e.MediaId)).ToList();
            var relevant = window.Where(e => e.Action is EvalAction.Like or EvalAction.Favorite).Select(e => e.MediaId).ToHashSet();
            if (relevant.Count > 0) cases.Add(new Case(user, seenBefore, relevant, user.Events[LevelsExperiment.TestStart].AtUtc));
        }
        return cases;
    }

    public static IReadOnlyList<LevelAttribution> LevelAttributions(EvalDataset data, IReadOnlyList<IRecommender> engines)
    {
        var cases = Cases(data);
        var result = new List<LevelAttribution>();
        foreach (var level in Levels)
        {
            var perEngine = new Dictionary<string, (double[] Ndcg, double[] Fair, LevelAttribution Stats)>();
            foreach (var engine in engines)
            {
                var ndcg = new double[cases.Count];
                var fair = new double[cases.Count];
                double known = 0, hidden = 0, hiddenLiked = 0, fresh = 0;
                var items = 0;
                for (var i = 0; i < cases.Count; i++)
                {
                    var c = cases[i];
                    var history = c.User.Events.Take(level).ToList();
                    var states = V1Recommender.BuildStates(history);
                    var historyTitles = history.Select(e => e.MediaId).ToHashSet();
                    var hiddenEvents = c.User.Events.Skip(level).Take(LevelsExperiment.TestStart - level).ToList();
                    var hiddenLikedTitles = hiddenEvents.Where(e => e.Action is EvalAction.Like or EvalAction.Favorite).Select(e => e.MediaId).ToHashSet();

                    var recs = engine.Recommend(data, history, Surface.Home, 20, c.Now).Select(r => r.MediaId).ToList();
                    ndcg[i] = RankingMetrics.Ndcg(recs, c.Relevant, 10);
                    foreach (var id in recs.Take(10))
                    {
                        items++;
                        if (states.ContainsKey(id)) known++;
                        else if (c.SeenBefore.Contains(id) && !historyTitles.Contains(id))
                        {
                            hidden++;
                            if (hiddenLikedTitles.Contains(id)) hiddenLiked++;
                        }
                        else fresh++;
                    }
                    var longer = engine.Recommend(data, history, Surface.Home, 60, c.Now).Select(r => r.MediaId).Where(id => !c.SeenBefore.Contains(id)).ToList();
                    fair[i] = RankingMetrics.Ndcg(longer, c.Relevant, 10);
                }
                double P(double x) => items == 0 ? 0 : x / items;
                perEngine[engine.Name] = (ndcg, fair, new LevelAttribution(engine.Name, level, cases.Count, ndcg.Average(), 0, 0, 0,
                    P(known), P(hidden), hidden == 0 ? 0 : hiddenLiked / hidden, P(fresh), fair.Average(), 0, 0, 0));
            }

            var v1 = perEngine["V1"];
            foreach (var engine in engines)
            {
                var (ndcg, fair, stats) = perEngine[engine.Name];
                var (d, lo, hi) = PairedBootstrap(ndcg, v1.Ndcg);
                var (dFair, loFair, hiFair) = PairedBootstrap(fair, v1.Fair);
                result.Add(stats with { DeltaVsV1 = d, CiLow = lo, CiHigh = hi, DeltaWithoutSeenVsV1 = dFair, CiLowWithoutSeen = loFair, CiHighWithoutSeen = hiFair });
            }
        }
        return result;
    }

    /// <summary>AUC of the prior, the personal affinity and blends of the two, on the fixed top-500 pool (13B.1 scoring, no composition).</summary>
    public static IReadOnlyList<SignalAuc> SignalAucs(EvalDataset data, V2Recommender scoring)
    {
        var cases = Cases(data);
        double[] weights = [0, 0.2, 0.4, 0.6, 0.8, 1.0];
        var result = new List<SignalAuc>();
        foreach (var level in Levels)
        {
            var prior = new List<double>();
            var affinity = new List<double>();
            var blends = weights.ToDictionary(w => w, _ => new List<double>());
            var confidence = new List<double>();
            foreach (var c in cases)
            {
                var history = c.User.Events.Take(level).ToList();
                var list = scoring.RecommendDetailed(data, history, Surface.ForYou, 500, c.Now).Select(r => r.Score).Where(s => !c.SeenBefore.Contains(s.MediaId)).ToList();
                var labels = list.Select(s => c.Relevant.Contains(s.MediaId)).ToArray();
                if (!labels.Any(l => l) || labels.All(l => l)) continue;
                confidence.Add(list[0].Confidence);
                var (pm, ps) = MeanSd(list.Select(s => s.Prior));
                var (am, asd) = MeanSd(list.Select(s => s.Affinity));
                ps = Math.Max(ps, 1e-9);
                asd = Math.Max(asd, scoring.Options.MinAffinitySpread);
                prior.Add(Auc(list.Select(s => s.Prior).ToArray(), labels));
                affinity.Add(Auc(list.Select(s => s.Affinity).ToArray(), labels));
                foreach (var w in weights)
                    blends[w].Add(Auc(list.Select(s => (1 - w) * (s.Prior - pm) / ps + w * (s.Affinity - am) / asd).ToArray(), labels));
            }
            var meanConfidence = confidence.Count == 0 ? 0 : confidence.Average();
            result.Add(new SignalAuc(level, prior.Count, meanConfidence, scoring.Options.MaxPersonalWeight * meanConfidence,
                prior.Average(), affinity.Average(), blends.ToDictionary(kv => $"w={kv.Key:0.0}", kv => kv.Value.Average())));
        }
        return result;
    }

    public static IReadOnlyList<RelevantDistribution> RelevantDistributions(EvalDataset data, V2Recommender generator)
    {
        var cases = Cases(data);
        var result = new List<RelevantDistribution>();
        foreach (var level in Levels)
        {
            double n = 0, in100 = 0, in500 = 0, in1500 = 0, inPool = 0;
            var ranks = new List<double>();
            foreach (var c in cases)
            {
                var pool = generator.Candidates(data, c.User.Events.Take(level).ToList(), c.Now);
                foreach (var id in c.Relevant)
                {
                    n++;
                    var rank = data.PopularityRank[id];
                    ranks.Add(rank);
                    if (rank <= 100) in100++;
                    if (rank <= 500) in500++;
                    if (rank <= 1_500) in1500++;
                    if (pool.ContainsKey(id)) inPool++;
                }
            }
            result.Add(new RelevantDistribution(level, cases.Count, n / cases.Count, in100 / n, in500 / n, in1500 / n, RankingMetrics.Percentile(ranks, 0.5), inPool / n));
        }
        return result;
    }

    private static (double Delta, double Lo, double Hi) PairedBootstrap(double[] candidate, double[] baseline)
    {
        var deltas = candidate.Zip(baseline, (c, b) => c - b).ToArray();
        var rng = new Random(20260925);
        var means = new double[BootstrapSamples];
        for (var k = 0; k < BootstrapSamples; k++)
        {
            double sum = 0;
            for (var i = 0; i < deltas.Length; i++) sum += deltas[rng.Next(deltas.Length)];
            means[k] = sum / deltas.Length;
        }
        return (deltas.Average(), RankingMetrics.Percentile(means, 0.025), RankingMetrics.Percentile(means, 0.975));
    }

    /// <summary>Probability that a random relevant title scores above a random other title (ties count half).</summary>
    private static double Auc(double[] scores, bool[] labels)
    {
        var order = Enumerable.Range(0, scores.Length).OrderBy(i => scores[i]).ToArray();
        double rankSum = 0;
        var positives = 0;
        for (var i = 0; i < order.Length;)
        {
            var j = i;
            while (j + 1 < order.Length && scores[order[j + 1]] == scores[order[i]]) j++;
            var averageRank = (i + j) / 2.0 + 1;
            for (var k = i; k <= j; k++)
                if (labels[order[k]])
                {
                    rankSum += averageRank;
                    positives++;
                }
            i = j + 1;
        }
        var negatives = scores.Length - positives;
        return (rankSum - positives * (positives + 1) / 2.0) / (positives * (double)negatives);
    }

    private static (double Mean, double Sd) MeanSd(IEnumerable<double> values)
    {
        var v = values.ToArray();
        var mean = v.Average();
        return (mean, Math.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / v.Length));
    }
}
