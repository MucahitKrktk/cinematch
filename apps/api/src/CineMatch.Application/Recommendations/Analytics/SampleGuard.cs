namespace CineMatch.Application.Recommendations.Analytics;

/// <summary>
/// A count over a denominator that refuses to be a rate when the denominator is too small: below <see cref="MinSample"/> the rate and its
/// interval are null (reports print "n/a (n=…)"), so nobody reads a percentage off twelve requests.
/// </summary>
public sealed record Proportion(int Count, int N, int MinSample)
{
    public const int DefaultMinSample = 30;

    public bool Sufficient => N >= MinSample && N > 0;
    public double? Rate => Sufficient ? Count / (double)N : null;
    public double? Low => Sufficient ? Wilson(Count, N).Low : null;
    public double? High => Sufficient ? Wilson(Count, N).High : null;

    /// <summary>95 % Wilson score interval (well behaved for small counts and rates near 0 or 1).</summary>
    public static (double Low, double High) Wilson(int successes, int n)
    {
        const double z = 1.959964;
        var p = successes / (double)n;
        var denominator = 1 + z * z / n;
        var centre = (p + z * z / (2 * n)) / denominator;
        var half = z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n)) / denominator;
        return (Math.Max(0, centre - half), Math.Min(1, centre + half));
    }
}

/// <summary>Mean / median / 95th percentile of a metric, null below the minimum sample.</summary>
public sealed record Summary(int N, double? Mean, double? P50, double? P95)
{
    public static Summary Of(IReadOnlyCollection<double> values, int minSample)
    {
        if (values.Count < Math.Max(1, minSample)) return new Summary(values.Count, null, null, null);
        var ordered = values.Order().ToArray();
        return new Summary(ordered.Length, ordered.Average(), Percentile(ordered, 0.5), Percentile(ordered, 0.95));
    }

    /// <summary>Linear interpolation between closest ranks.</summary>
    public static double Percentile(IReadOnlyList<double> ordered, double p)
    {
        if (ordered.Count == 1) return ordered[0];
        var position = p * (ordered.Count - 1);
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(ordered.Count - 1, lower + 1);
        return ordered[lower] + (ordered[upper] - ordered[lower]) * (position - lower);
    }
}
