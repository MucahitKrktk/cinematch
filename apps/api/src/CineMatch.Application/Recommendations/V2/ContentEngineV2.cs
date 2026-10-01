namespace CineMatch.Application.Recommendations.V2;

/// <summary>Per-family contributions (already multiplied by the family weight); their sum is the personal affinity.</summary>
public readonly record struct AffinityBreakdown(double Genre, double Director, double Cast, double Era, double Language, double Type, double Runtime)
{
    public double Total => Genre + Director + Cast + Era + Language + Type + Runtime;
}

/// <param name="Prior">Quality/popularity prior ∈ [0, 1], identical for every user.</param>
/// <param name="Affinity">Personal affinity ∈ [−1, 1], from the user's taste only (0 = no opinion).</param>
/// <param name="PersonalMatch">Percentage shown to the user; null when <see cref="MatchState.NotEnoughEvidence"/>.</param>
public sealed record ScoredTitleV2(
    Guid MediaId, double Score, double Prior, double Affinity, AffinityBreakdown Breakdown,
    double Confidence, MatchState State, int? PersonalMatch);

/// <summary>
/// Multi-feature content engine (Phase 13B.1, shadow/evaluation only — not registered in production DI).
/// <para>score = (1 − w)·z(prior) + w·z(affinity), w = maxPersonal · confidence (continuous); z = standardised over the candidates.</para>
/// <para>prior = 0.8·quality(Bayesian rating) + 0.2·log-popularity; affinity = Σ family weight × centred family fit.</para>
/// </summary>
public sealed class ContentEngineV2
{
    /// <param name="isCore">
    /// Candidates that define the scale (popular head). When given (and at least <see cref="MinCoreRows"/> exist) the
    /// standardisation uses only them, so the scale does not depend on how many long-tail candidates were added.
    /// </param>
    public IReadOnlyList<ScoredTitleV2> Rank(IEnumerable<TitleFeatures> candidates, TasteProfileV2 profile, CatalogStatsV2 stats, Func<Guid, bool>? isCore = null)
    {
        var o = profile.Options;
        var w = o.MaxPersonalWeight * profile.Confidence;
        var state = profile.State;
        var rows = candidates
            .Where(c => !profile.Excluded.Contains(c.MediaId))
            .Select(c =>
            {
                var parts = Affinity(c, profile, stats);
                return (c.MediaId, Prior: Prior(c, stats, o), Parts: parts, Affinity: Math.Clamp(parts.Total, -1, 1));
            })
            .ToList();
        if (rows.Count == 0) return [];

        // Prior and affinity live on different scales (prior spread ≈ 0.3, affinity ≈ 0.1): both are standardised over
        // the candidate set before the confidence-weighted blend. Affinity differences below MinAffinitySpread are not
        // amplified (a flat or noisy profile stays close to the prior).
        var scale = isCore is null ? rows : rows.Where(r => isCore(r.MediaId)).ToList();
        if (scale.Count < MinCoreRows) scale = rows;
        var (priorMean, priorSd) = MeanSd(scale.Select(r => r.Prior));
        var (affinityMean, affinitySd) = MeanSd(scale.Select(r => r.Affinity));
        priorSd = Math.Max(priorSd, 1e-9);
        affinitySd = Math.Max(affinitySd, o.MinAffinitySpread);

        return rows
            .Select(r =>
            {
                var score = (1 - w) * (r.Prior - priorMean) / priorSd + w * (r.Affinity - affinityMean) / affinitySd;
                return new ScoredTitleV2(r.MediaId, score, r.Prior, r.Affinity, r.Parts, profile.Confidence, state, PersonalMatch(r.Affinity, state));
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.MediaId)
            .ToList();
    }

    public const int MinCoreRows = 20;

    private static (double Mean, double Sd) MeanSd(IEnumerable<double> values)
    {
        double n = 0, mean = 0, m2 = 0;
        foreach (var v in values)
        {
            n++;
            var d = v - mean;
            mean += d / n;
            m2 += d * (v - mean);
        }
        return (mean, n > 1 ? Math.Sqrt(m2 / n) : 0);
    }

    /// <summary>Bayesian quality (unknown vote count → rating as-is; unknown rating → catalog mean) plus log popularity.</summary>
    public static double Prior(TitleFeatures t, CatalogStatsV2 stats, EngineV2Options options)
    {
        var quality = Math.Clamp((ReliableRating(t, stats, options) - 5) / 4, 0, 1);
        var popularity = Math.Min(1, Math.Log(1 + Math.Max(0, t.Popularity)) / Math.Log(1 + Math.Max(1, stats.PopularityCeiling)));
        return options.QualityWeight * quality + options.PopularityWeight * popularity;
    }

    /// <summary>
    /// Bayesian rating: m pseudo-votes at the catalog mean. When the vote count is unknown, the title's popularity
    /// percentile stands in for its credibility (mean + r·(rating − mean)): the popular head keeps its rating, an
    /// obscure 9.0 of unknown reliability does not outrank established titles. Unknown rating → mean.
    /// </summary>
    public static double ReliableRating(TitleFeatures t, CatalogStatsV2 stats, EngineV2Options options)
    {
        var mean = stats.MeanRating;
        var rating = t.Rating is { } r ? (double)r : mean;
        return t.VoteCount is { } votes
            ? (Math.Max(0, votes) * rating + options.PriorVotes * mean) / (Math.Max(0, votes) + options.PriorVotes)
            : options.UsePopularityCredibility ? mean + stats.PopularityPercentile(t.Popularity) * (rating - mean) : rating;
    }

    public static AffinityBreakdown Affinity(TitleFeatures t, TasteProfileV2 p, CatalogStatsV2 stats)
    {
        var o = p.Options;
        double genre = 0;
        if (t.Genres.Count > 0)
        {
            foreach (var (g, weight) in TitleVectorsV2.GenreCredits(t.Genres, stats.GenreIdf)) genre += weight * p.Genres.Affinity(g);
            genre -= p.Genres.Baseline;
        }

        return new AffinityBreakdown(
            o.GenreWeight * Clamp(genre),
            o.DirectorWeight * Mean(TitleVectorsV2.Split(t.Directors, t.Directors.Count), p.Directors),
            o.CastWeight * Mean(TitleVectorsV2.Split(t.Cast, o.CastPerTitle), p.Cast),
            o.EraWeight * Single(TitleVectorsV2.Era(t.Year), p.Eras),
            o.LanguageWeight * Single(TitleVectorsV2.Language(t.Language), p.Languages),
            o.TypeWeight * Single<Domain.Catalog.MediaType>(t.Type, p.Types),
            o.RuntimeWeight * Single(TitleVectorsV2.RuntimeBucket(t.RuntimeMinutes), p.Runtimes));
    }

    /// <summary>50 = neutral; only claimed with enough evidence.</summary>
    public static int? PersonalMatch(double affinity, MatchState state) =>
        state == MatchState.NotEnoughEvidence ? null : (int)Math.Clamp(Math.Round(50 + 49 * affinity), 1, 99);

    /// <summary>
    /// Exploration genres for swipe: the quarter of catalog genres the user has explored least relative to their
    /// catalog share (never-touched genres first), excluding genres the user leans against. Relative, so a heavy
    /// user who has touched every genre still has somewhere new to go. Needs a profile to step outside of.
    /// </summary>
    public static IReadOnlySet<string> UnderExploredGenres(TasteProfileV2 p, CatalogStatsV2 stats)
    {
        if (p.State == MatchState.NotEnoughEvidence || p.Genres.Total <= 0) return new HashSet<string>();
        var take = (int)Math.Ceiling(stats.GenreShare.Count * ExplorationGenreShare);
        return stats.GenreShare
            .Select(kv =>
            {
                var (pos, neg) = p.Genres.EvidenceFor(kv.Key);
                return (Genre: kv.Key, Ratio: (pos + neg) / p.Genres.Total / Math.Max(kv.Value, 1e-9));
            })
            .OrderBy(x => x.Ratio).ThenBy(x => x.Genre, StringComparer.Ordinal)
            .Take(take)
            .Where(x => p.Genres.Affinity(x.Genre) >= 0)
            .Select(x => x.Genre)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Share of catalog genres treated as "least explored" for exploration picks.</summary>
    public const double ExplorationGenreShare = 0.25;

    private static double Mean<TKey>(IEnumerable<(TKey Key, double Weight)> values, FeatureFamily<TKey> family) where TKey : notnull
    {
        double sum = 0, weights = 0;
        foreach (var (key, weight) in values) { sum += weight * family.Affinity(key); weights += weight; }
        return weights > 0 ? Clamp(sum / weights - family.Baseline) : 0;
    }

    private static double Single<TKey>(TKey? key, FeatureFamily<TKey> family) where TKey : struct =>
        key is { } k ? Clamp(family.Affinity(k) - family.Baseline) : 0;

    private static double Single(string? key, FeatureFamily<string> family) =>
        key is null ? 0 : Clamp(family.Affinity(key) - family.Baseline);

    private static double Clamp(double v) => Math.Clamp(v, -1, 1);
}
