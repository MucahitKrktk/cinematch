using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Metrics;
using CineMatch.Evaluation.Recommenders;

namespace CineMatch.Evaluation.Evaluation;

/// <param name="Delta">Mean per-user NDCG@10 of <c>Candidate</c> minus <c>Baseline</c>.</param>
/// <param name="RelativeLift">Delta / baseline mean.</param>
/// <param name="CiLow">Lower bound of the 95 % paired-bootstrap interval of Delta (&gt; 0 = significantly better).</param>
public sealed record ComparisonResult(string Candidate, string Baseline, string Dataset, string Surface, int Users,
    double BaselineNdcg, double CandidateNdcg, double Delta, double RelativeLift, double CiLow, double CiHigh);

/// <param name="Bucket">Match % range, e.g. "80–89".</param>
/// <param name="RelevantRate">Share of recommended titles in the bucket that the user later liked/favourited.</param>
public sealed record CalibrationBucket(string Bucket, int Items, double RelevantRate);

/// <summary>Paired significance and match % calibration, computed on the same temporal splits as the main evaluation.</summary>
public static class Comparison
{
    public const int BootstrapSamples = 2_000;

    public static ComparisonResult Compare(IRecommender candidate, IRecommender baseline, EvalDataset data, Surface surface, IReadOnlyList<OfflineEvaluator.Split>? splits = null)
    {
        splits ??= OfflineEvaluator.Splits(data);
        var deltas = new double[splits.Count];
        double sumBase = 0, sumCand = 0;
        for (var i = 0; i < splits.Count; i++)
        {
            var s = splits[i];
            var b = RankingMetrics.Ndcg(baseline.Recommend(data, s.History, surface, 10, s.Now).Select(r => r.MediaId).ToList(), s.Relevant, 10);
            var c = RankingMetrics.Ndcg(candidate.Recommend(data, s.History, surface, 10, s.Now).Select(r => r.MediaId).ToList(), s.Relevant, 10);
            sumBase += b;
            sumCand += c;
            deltas[i] = c - b;
        }

        var rng = new Random(20260925);
        var means = new double[BootstrapSamples];
        for (var k = 0; k < BootstrapSamples; k++)
        {
            double sum = 0;
            for (var i = 0; i < deltas.Length; i++) sum += deltas[rng.Next(deltas.Length)];
            means[k] = sum / deltas.Length;
        }
        var n = Math.Max(1, splits.Count);
        var delta = deltas.Length == 0 ? 0 : deltas.Average();
        return new ComparisonResult(candidate.Name, baseline.Name, data.Name, surface.ToString(), splits.Count, sumBase / n, sumCand / n, delta,
            sumBase == 0 ? double.NaN : delta / (sumBase / n), RankingMetrics.Percentile(means, 0.025), RankingMetrics.Percentile(means, 0.975));
    }

    /// <summary>
    /// Is match % meaningful? For each user the top <paramref name="depth"/> "Sana özel" titles are bucketed by match %,
    /// and each bucket reports how often its titles were actually liked later. A calibrated score rises monotonically.
    /// Titles shown without a personal claim (V2, too little evidence) are counted apart as "no claim".
    /// </summary>
    public static IReadOnlyList<CalibrationBucket> Calibration(IRecommender engine, EvalDataset data, int depth = 50, IReadOnlyList<OfflineEvaluator.Split>? splits = null)
    {
        splits ??= OfflineEvaluator.Splits(data);
        var buckets = new SortedDictionary<int, (int Items, int Relevant)>();
        foreach (var s in splits)
            foreach (var r in engine.Recommend(data, s.History, Surface.ForYou, depth, s.Now))
            {
                var key = r.MatchClaimed ? Math.Min(9, r.MatchPercent / 10) : -1;
                var (items, relevant) = buckets.GetValueOrDefault(key);
                buckets[key] = (items + 1, relevant + (s.Relevant.Contains(r.MediaId) ? 1 : 0));
            }
        return buckets.Select(kv => new CalibrationBucket(kv.Key switch { -1 => "no claim", 9 => "90–99", _ => $"{kv.Key * 10}–{kv.Key * 10 + 9}" }, kv.Value.Items,
            kv.Value.Items == 0 ? 0 : (double)kv.Value.Relevant / kv.Value.Items)).ToList();
    }
}
