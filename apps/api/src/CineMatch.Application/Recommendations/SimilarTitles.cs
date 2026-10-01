namespace CineMatch.Application.Recommendations;

/// <summary>
/// "Similar for you": genre similarity to the source title decides relevance, the user's match % breaks it down
/// further, and the same media type gets a small nudge. Pure and deterministic.
/// </summary>
public static class SimilarTitles
{
    private const double GenreWeight = 0.65;
    private const double MatchWeight = 0.35;
    private const double SameTypeBonus = 0.05;

    public sealed record Candidate(ScoredRecommendation Score, IReadOnlyList<string> Genres, bool SameType);

    public static IReadOnlyList<ScoredRecommendation> Select(IReadOnlyList<string> sourceGenres, IEnumerable<Candidate> candidates, int limit)
    {
        if (sourceGenres.Count == 0) return [];

        return candidates
            .Select(c => (c.Score, Similarity: GenreSimilarity(sourceGenres, c.Genres), c.SameType))
            .Where(x => x.Similarity > 0)
            .Select(x => (x.Score, Value: GenreWeight * x.Similarity + MatchWeight * x.Score.MatchPercent / 100.0 + (x.SameType ? SameTypeBonus : 0)))
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Score.MediaId)
            .Take(limit)
            .Select(x => x.Score)
            .ToList();
    }

    /// <summary>Share of the source's (position-weighted) genres that the candidate also has, in [0, 1].</summary>
    public static double GenreSimilarity(IReadOnlyList<string> source, IReadOnlyList<string> candidate)
    {
        double shared = 0, total = 0;
        for (var i = 0; i < source.Count; i++)
        {
            var weight = TasteProfile.PositionWeight(i);
            total += weight;
            if (candidate.Contains(source[i])) shared += weight;
        }
        return total == 0 ? 0 : shared / total;
    }
}
