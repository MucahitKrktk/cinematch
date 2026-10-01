using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Metrics;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.Evaluation.Evaluation;

public sealed record Distribution(double Min, double Median, double P90, double Max)
{
    public static Distribution Of(IReadOnlyList<double> values) => values.Count == 0
        ? new(double.NaN, double.NaN, double.NaN, double.NaN)
        : new(values.Min(), RankingMetrics.Percentile(values, 0.5), RankingMetrics.Percentile(values, 0.9), values.Max());
}

/// <summary>Aggregated accuracy + beyond-accuracy metrics for one engine, dataset and surface.</summary>
public sealed record EvaluationResult(
    string Engine,
    string Dataset,
    string Surface,
    int Users,
    double RecallAt10,
    double RecallAt20,
    double NdcgAt10,
    double HitRateAt10,
    /// <summary>Share of users (with held-out dislikes) whose top 10 contains at least one of them. Lower is better.</summary>
    double NegativeHitAt10,
    int UsersWithNegatives,
    double IntraListDiversity,
    /// <summary>Distinct titles in any user's top 10 / catalog size.</summary>
    double CatalogCoverage,
    /// <summary>Mean popularity percentile of recommended titles (100 = most popular). Higher = more popularity-biased.</summary>
    double PopularityPercentile,
    /// <summary>Concentration of recommendations over titles (0 even … 1 one title for everyone).</summary>
    double ExposureGini,
    /// <summary>Mean self-information −log2 p(item) of recommended titles (p = share of users who interacted). Higher = less obvious.</summary>
    double Novelty,
    Distribution MatchPercentTop10,
    /// <summary>Share of held-out relevant titles inside V1's 500-title candidate pool: the recall ceiling of any top-500 policy.</summary>
    double RelevantInTop500Pool);

/// <summary>
/// Temporal hold-out per user: the first 80 % of a user's interactions are the history, and titles first met in the
/// last 20 % are the test set — liked/favourited = relevant, disliked = negative. A title seen in the history is never
/// a test item, so only genuinely new titles count.
/// </summary>
public static class OfflineEvaluator
{
    public const double TrainShare = 0.8;
    public const int ListSize = 20;

    public sealed record Split(EvalUser User, IReadOnlyList<EvalEvent> History, HashSet<Guid> Relevant, HashSet<Guid> Negative, DateTime Now);

    public static IReadOnlyList<Split> Splits(EvalDataset data, int minHistory = 1)
    {
        var splits = new List<Split>();
        foreach (var user in data.Users)
        {
            if (user.Events.Count < 2) continue;
            var cut = (int)Math.Floor(user.Events.Count * TrainShare);
            var history = user.Events.Take(cut).ToList();
            if (history.Count < minHistory) continue;
            var seen = history.Select(e => e.MediaId).ToHashSet();
            var future = user.Events.Skip(cut).Where(e => !seen.Contains(e.MediaId) && data.ById.ContainsKey(e.MediaId)).ToList();
            var relevant = future.Where(e => e.Action is EvalAction.Like or EvalAction.Favorite).Select(e => e.MediaId).ToHashSet();
            var negative = future.Where(e => e.Action == EvalAction.Dislike).Select(e => e.MediaId).ToHashSet();
            if (relevant.Count == 0) continue;
            splits.Add(new Split(user, history, relevant, negative, user.Events[cut].AtUtc));
        }
        return splits;
    }

    public static EvaluationResult Evaluate(IRecommender engine, EvalDataset data, Surface surface, IReadOnlyList<Split>? splits = null)
    {
        splits ??= Splits(data);
        var interactionsPerItem = new Dictionary<Guid, int>();
        foreach (var s in splits)
            foreach (var id in s.History.Select(e => e.MediaId).Distinct())
                interactionsPerItem[id] = interactionsPerItem.GetValueOrDefault(id) + 1;

        var recall10 = new List<double>();
        var recall20 = new List<double>();
        var ndcg = new List<double>();
        var hits = new List<double>();
        var negHits = new List<double>();
        var ild = new List<double>();
        var popularity = new List<double>();
        var novelty = new List<double>();
        var matches = new List<double>();
        var exposure = new Dictionary<Guid, int>();

        foreach (var s in splits)
        {
            var recs = engine.Recommend(data, s.History, surface, ListSize, s.Now);
            var ids = recs.Select(r => r.MediaId).ToList();
            var top10 = ids.Take(10).ToList();

            recall10.Add(RankingMetrics.Recall(ids, s.Relevant, 10));
            recall20.Add(RankingMetrics.Recall(ids, s.Relevant, 20));
            ndcg.Add(RankingMetrics.Ndcg(ids, s.Relevant, 10));
            hits.Add(RankingMetrics.Hit(ids, s.Relevant, 10) ? 1 : 0);
            if (s.Negative.Count > 0) negHits.Add(RankingMetrics.Hit(ids, s.Negative, 10) ? 1 : 0);
            ild.Add(RankingMetrics.IntraListDiversity(top10.Select(id => data.ById[id].Genres).ToList()));
            foreach (var id in top10)
            {
                exposure[id] = exposure.GetValueOrDefault(id) + 1;
                popularity.Add(100.0 * (1 - (data.PopularityRank[id] - 1.0) / data.Catalog.Count));
                novelty.Add(-Math.Log2((interactionsPerItem.GetValueOrDefault(id) + 1.0) / (splits.Count + 1.0)));
            }
            matches.AddRange(recs.Take(10).Select(r => (double)r.MatchPercent));
        }

        var pool = data.ByPopularity.Take(V1Recommender.CandidatePoolSize).Select(m => m.Id).ToHashSet();
        var reachable = splits.Sum(s => s.Relevant.Count(pool.Contains)) / (double)Math.Max(1, splits.Sum(s => s.Relevant.Count));
        var catalogExposure = data.Catalog.Select(m => exposure.GetValueOrDefault(m.Id));
        return new EvaluationResult(
            engine.Name, data.Name, surface.ToString(), splits.Count,
            Mean(recall10), Mean(recall20), Mean(ndcg), Mean(hits), Mean(negHits), negHits.Count,
            Mean(ild), (double)exposure.Count / data.Catalog.Count, Mean(popularity), RankingMetrics.Gini(catalogExposure), Mean(novelty),
            Distribution.Of(matches), reachable);
    }

    private static double Mean(IReadOnlyCollection<double> values) => values.Count == 0 ? double.NaN : values.Average();
}
