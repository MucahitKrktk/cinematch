using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Metrics;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.Evaluation.Evaluation;

/// <param name="Signals">Interactions in the history (likes, dislikes, watched, watchlist, skips…).</param>
/// <param name="Confidence">Profile confidence per user (V1: level; V2: match state and mean continuous confidence).</param>
/// <param name="TopGenreShare">Share of the top 10 sharing its most common primary genre (1 = one genre only).</param>
public sealed record LevelResult(
    int Signals,
    int Users,
    string Confidence,
    double NdcgAt10,
    double RecallAt10,
    double HitRateAt10,
    double NegativeHitAt10,
    double IntraListDiversity,
    double TopGenreShare,
    double PopularityPercentile,
    Distribution MatchTop10,
    Distribution MatchAllCandidates);

/// <summary>
/// Same users, same test window, growing history: for users with at least <c>500 + window</c> interactions the test set
/// is fixed to the titles first met in interactions 500…500+window, and only the history length changes
/// (0 / 5 / 10 / 20 / 50 / 500). Isolates how the engine behaves as a profile deepens.
/// </summary>
public static class LevelsExperiment
{
    public static readonly int[] Levels = [0, 5, 10, 20, 50, 500];
    public const int TestStart = 500;
    public const int Window = 60;

    public static IReadOnlyList<LevelResult> Run(IRecommender engine, EvalDataset data)
    {
        var users = data.Users.Where(u => u.Events.Count >= TestStart + Window).ToList();
        var results = new List<LevelResult>();
        foreach (var level in Levels)
        {
            var ndcg = new List<double>();
            var recall = new List<double>();
            var hit = new List<double>();
            var neg = new List<double>();
            var ild = new List<double>();
            var topShare = new List<double>();
            var pop = new List<double>();
            var matchTop = new List<double>();
            var matchAll = new List<double>();
            var confidence = new Dictionary<string, int>();
            var confidenceValues = new List<double>();

            foreach (var user in users)
            {
                var seenBefore = user.Events.Take(TestStart).Select(e => e.MediaId).ToHashSet();
                var window = user.Events.Skip(TestStart).Take(Window).Where(e => !seenBefore.Contains(e.MediaId)).ToList();
                var relevant = window.Where(e => e.Action is EvalAction.Like or EvalAction.Favorite).Select(e => e.MediaId).ToHashSet();
                var negative = window.Where(e => e.Action == EvalAction.Dislike).Select(e => e.MediaId).ToHashSet();
                if (relevant.Count == 0) continue;

                var history = user.Events.Take(level).ToList();
                var now = user.Events[TestStart].AtUtc;
                var recs = engine.Recommend(data, history, Surface.Home, 20, now);
                var ids = recs.Select(r => r.MediaId).ToList();
                var top10 = ids.Take(10).ToList();

                ndcg.Add(RankingMetrics.Ndcg(ids, relevant, 10));
                recall.Add(RankingMetrics.Recall(ids, relevant, 10));
                hit.Add(RankingMetrics.Hit(ids, relevant, 10) ? 1 : 0);
                if (negative.Count > 0) neg.Add(RankingMetrics.Hit(ids, negative, 10) ? 1 : 0);
                ild.Add(RankingMetrics.IntraListDiversity(top10.Select(id => data.ById[id].Genres).ToList()));
                topShare.Add(top10.Count == 0 ? 0 : top10.GroupBy(id => data.ById[id].Genres.FirstOrDefault() ?? "-").Max(g => g.Count()) / (double)top10.Count);
                pop.AddRange(top10.Select(id => 100.0 * (1 - (data.PopularityRank[id] - 1.0) / data.Catalog.Count)));
                matchTop.AddRange(recs.Take(10).Select(r => (double)r.MatchPercent));
                matchAll.AddRange(engine.Recommend(data, history, Surface.ForYou, V1Recommender.CandidatePoolSize, now).Select(r => (double)r.MatchPercent));

                var label = engine switch
                {
                    V1Recommender => V1Recommender.Profile(data, history).Confidence.ToString(),
                    V2Recommender v2 => v2.Profile(data, history, now).State.ToString(),
                    _ => null,
                };
                if (label is not null) confidence[label] = confidence.GetValueOrDefault(label) + 1;
                if (recs.FirstOrDefault()?.Confidence is { } c) confidenceValues.Add(c);
            }

            results.Add(new LevelResult(level, ndcg.Count,
                string.Join(", ", confidence.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}×{kv.Value}"))
                    + (confidenceValues.Count > 0 ? $" (c̄ {confidenceValues.Average():F2})" : ""),
                Mean(ndcg), Mean(recall), Mean(hit), Mean(neg), Mean(ild), Mean(topShare), Mean(pop),
                Distribution.Of(matchTop), Distribution.Of(matchAll)));
        }
        return results;
    }

    private static double Mean(IReadOnlyCollection<double> v) => v.Count == 0 ? double.NaN : v.Average();
}
