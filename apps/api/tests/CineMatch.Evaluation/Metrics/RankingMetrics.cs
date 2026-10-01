namespace CineMatch.Evaluation.Metrics;

/// <summary>Standard offline ranking metrics with binary relevance.</summary>
public static class RankingMetrics
{
    public static double Recall(IReadOnlyList<Guid> ranked, IReadOnlySet<Guid> relevant, int k) =>
        relevant.Count == 0 ? 0 : (double)ranked.Take(k).Count(relevant.Contains) / relevant.Count;

    public static double Ndcg(IReadOnlyList<Guid> ranked, IReadOnlySet<Guid> relevant, int k)
    {
        if (relevant.Count == 0) return 0;
        double dcg = 0, ideal = 0;
        for (var i = 0; i < Math.Min(k, ranked.Count); i++)
            if (relevant.Contains(ranked[i])) dcg += 1 / Math.Log2(i + 2);
        for (var i = 0; i < Math.Min(k, relevant.Count); i++) ideal += 1 / Math.Log2(i + 2);
        return dcg / ideal;
    }

    public static bool Hit(IReadOnlyList<Guid> ranked, IReadOnlySet<Guid> relevant, int k) => ranked.Take(k).Any(relevant.Contains);

    /// <summary>Mean pairwise genre distance (1 − Jaccard) within the list; 0 for fewer than two items.</summary>
    public static double IntraListDiversity(IReadOnlyList<IReadOnlyList<string>> genres)
    {
        if (genres.Count < 2) return 0;
        double sum = 0;
        var pairs = 0;
        for (var i = 0; i < genres.Count; i++)
            for (var j = i + 1; j < genres.Count; j++)
            {
                var a = genres[i];
                var b = genres[j];
                var union = a.Union(b).Count();
                sum += union == 0 ? 0 : 1 - (double)a.Intersect(b).Count() / union;
                pairs++;
            }
        return sum / pairs;
    }

    /// <summary>Gini coefficient of how often items are recommended (0 = evenly spread, 1 = one item everywhere).</summary>
    public static double Gini(IEnumerable<int> counts)
    {
        var sorted = counts.OrderBy(c => c).ToArray();
        var n = sorted.Length;
        if (n == 0) return 0;
        double cumulative = 0, weighted = 0;
        for (var i = 0; i < n; i++)
        {
            cumulative += sorted[i];
            weighted += (i + 1) * sorted[i];
        }
        return cumulative == 0 ? 0 : (2 * weighted) / (n * cumulative) - (n + 1.0) / n;
    }

    public static double Percentile(IReadOnlyList<double> values, double p)
    {
        if (values.Count == 0) return double.NaN;
        var sorted = values.OrderBy(v => v).ToArray();
        var rank = p * (sorted.Length - 1);
        var lo = (int)Math.Floor(rank);
        var hi = (int)Math.Ceiling(rank);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (rank - lo);
    }
}
