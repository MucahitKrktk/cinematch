namespace CineMatch.Application.Recommendations.V2;

/// <summary>How the list a user was served relates to the list V2 would have served (pure, order-aware).</summary>
public sealed record ListComparison(int K, int Shared, double Overlap, double? RankCorrelation);

public static class ShadowMetrics
{
    /// <summary>Fewer shared titles than this give no meaningful rank correlation.</summary>
    public const int MinSharedForCorrelation = 3;

    /// <summary>
    /// overlap = |A ∩ B| / K with K the served list's length; rank correlation = Spearman ρ of the shared titles' positions
    /// (1 = same order, −1 = reversed), null below <see cref="MinSharedForCorrelation"/> shared titles.
    /// </summary>
    public static ListComparison Compare(IReadOnlyList<Guid> served, IReadOnlyList<Guid> shadow)
    {
        var k = served.Count;
        if (k == 0) return new ListComparison(0, 0, 0, null);
        var shadowPositions = new Dictionary<Guid, int>();
        for (var i = 0; i < shadow.Count; i++) shadowPositions.TryAdd(shadow[i], i);

        // Rank the shared titles within each list (1..m) so a list with gaps still correlates by order alone.
        var shared = served.Select((id, i) => (Id: id, ServedPos: i)).Where(x => shadowPositions.ContainsKey(x.Id)).DistinctBy(x => x.Id).ToList();
        var byServed = shared.OrderBy(x => x.ServedPos).Select((x, r) => (x.Id, Rank: r + 1)).ToDictionary(x => x.Id, x => x.Rank);
        var byShadow = shared.OrderBy(x => shadowPositions[x.Id]).Select((x, r) => (x.Id, Rank: r + 1)).ToDictionary(x => x.Id, x => x.Rank);

        double? rho = null;
        var m = shared.Count;
        if (m >= MinSharedForCorrelation)
        {
            double d2 = shared.Sum(x => Math.Pow(byServed[x.Id] - byShadow[x.Id], 2));
            rho = 1 - 6 * d2 / (m * ((double)m * m - 1));
        }
        return new ListComparison(k, m, m / (double)k, rho);
    }

    /// <summary>0 = no signals, 1 = 1–9, 2 = 10–49, 3 = 50+ (anonymous evidence bucket).</summary>
    public static int EvidenceBucket(int interactionsWithState) => interactionsWithState switch
    {
        <= 0 => 0,
        < 10 => 1,
        < 50 => 2,
        _ => 3,
    };

    /// <summary>(min, median, max) of the values, or null when there are none.</summary>
    public static (int Min, int Median, int Max)? Spread(IEnumerable<int> values)
    {
        var ordered = values.Order().ToList();
        return ordered.Count == 0 ? null : (ordered[0], ordered[ordered.Count / 2], ordered[^1]);
    }
}
