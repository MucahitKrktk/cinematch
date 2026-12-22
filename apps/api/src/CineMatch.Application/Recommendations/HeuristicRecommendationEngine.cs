namespace CineMatch.Application.Recommendations;

/// <summary>
/// Explainable scoring: a quality/popularity prior blended with genre fit to the user's taste, lifted by how strongly
/// people who liked the same titles also liked this one. Without that last part a title stays in the low 80s, so a match of
/// 90 or more always means "close to what you liked", never just "the right genre and well rated".
/// The blend leans on taste only as far as the profile's confidence allows, so thin profiles
/// fall back gracefully to the prior instead of over-fitting a handful of signals.
/// </summary>
public sealed class HeuristicRecommendationEngine : IRecommendationEngine
{
    private const decimal DefaultRating = 6m;
    private const double QualityWeight = 0.8;
    private const double PopularityWeight = 0.2;
    private const double SimilarityWeight = 0.35;
    private const double TasteMatchThreshold = 0.25;
    private const decimal HighlyRatedThreshold = 8.0m;

    public IReadOnlyList<ScoredRecommendation> Rank(
        IReadOnlyCollection<RecommendationCandidate> candidates, TasteProfile taste, double? popularityCeiling = null)
    {
        if (candidates.Count == 0) return [];

        var maxPopularity = Math.Max(1, popularityCeiling ?? candidates.Max(c => c.Popularity));
        var tasteWeight = TasteWeight(taste.Confidence);

        return candidates
            .Select(c =>
            {
                var quality = Math.Clamp(((double)(c.Rating ?? DefaultRating) - 5) / 4, 0, 1);
                var popularity = Math.Min(1, Math.Log(1 + c.Popularity) / Math.Log(1 + maxPopularity));
                var prior = QualityWeight * quality + PopularityWeight * popularity;
                var fit = GenreFit(c.Genres, taste);
                var taught = (1 - tasteWeight) * prior + tasteWeight * (fit + 1) / 2;
                var similar = taste.Similar.GetValueOrDefault(c.MediaId)?.Strength ?? 0;
                var score = (1 - SimilarityWeight) * taught + SimilarityWeight * similar;
                return (Candidate: c, Score: score);
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Candidate.MediaId) // stable, deterministic tie-break
            .Select(x => new ScoredRecommendation(
                x.Candidate.MediaId,
                (int)Math.Clamp(Math.Round(50 + 49 * x.Score), 1, 99),
                taste.Confidence,
                Explain(x.Candidate, taste)) { Score = x.Score })
            .ToList();
    }

    private static double TasteWeight(MatchConfidence confidence) => confidence switch
    {
        MatchConfidence.Low => 0.35,
        MatchConfidence.Medium => 0.6,
        MatchConfidence.High => 0.8,
        _ => 0,
    };

    /// <summary>Position-weighted mean affinity of the candidate's genres, in [-1, 1].</summary>
    private static double GenreFit(IReadOnlyList<string> genres, TasteProfile taste)
    {
        if (genres.Count == 0) return 0;
        double sum = 0, weights = 0;
        for (var i = 0; i < genres.Count; i++)
        {
            var w = TasteProfile.PositionWeight(i);
            sum += taste.AffinityFor(genres[i]) * w;
            weights += w;
        }
        return sum / weights;
    }

    private static RecommendationReason Explain(RecommendationCandidate candidate, TasteProfile taste)
    {
        if (taste.Confidence != MatchConfidence.None)
        {
            var liked = candidate.Genres
                .Where(g => taste.AffinityFor(g) >= TasteMatchThreshold)
                .OrderByDescending(taste.AffinityFor)
                .ThenBy(g => g, StringComparer.Ordinal)
                .Take(2)
                .ToList();

            if (taste.Similar.TryGetValue(candidate.MediaId, out var similar))
                return new RecommendationReason(ReasonKind.BecauseYouLiked, liked, similar.Titles[0], similar.Titles);

            if (liked.Count > 0)
            {
                return new RecommendationReason(ReasonKind.TasteMatch, liked, taste.MostSimilarPositive(candidate.MediaId, candidate.Genres, minOverlap: 2));
            }
        }

        return candidate.Rating >= HighlyRatedThreshold
            ? new RecommendationReason(ReasonKind.HighlyRated, candidate.Genres.Take(1).ToList(), null)
            : new RecommendationReason(ReasonKind.Popular, candidate.Genres.Take(1).ToList(), null);
    }
}
