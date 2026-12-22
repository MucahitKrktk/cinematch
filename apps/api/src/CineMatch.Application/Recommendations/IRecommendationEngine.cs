namespace CineMatch.Application.Recommendations;

/// <summary>Genres are canonical display names in provider order (most representative first).</summary>
public sealed record RecommendationCandidate(Guid MediaId, decimal? Rating, double Popularity, IReadOnlyList<string> Genres);

public enum MatchConfidence
{
    /// <summary>No personal signals: the score is a quality/popularity prior.</summary>
    None = 0,
    Low = 1,
    Medium = 2,
    High = 3,
}

public enum ReasonKind
{
    /// <summary>Candidate genres overlap the user's positive genres.</summary>
    TasteMatch = 1,
    /// <summary>Deliberately outside the known taste, to keep discovery broad.</summary>
    Exploration = 2,
    HighlyRated = 3,
    Popular = 4,
    /// <summary>People who liked the member's liked titles also liked this one.</summary>
    BecauseYouLiked = 5,
}

/// <summary>Language-neutral explanation; clients render the sentence.</summary>
/// <param name="LikedTitles"><see cref="ReasonKind.BecauseYouLiked"/> only: the one or two liked titles behind it.</param>
public sealed record RecommendationReason(ReasonKind Kind, IReadOnlyList<string> Genres, string? SimilarTitle, IReadOnlyList<string>? LikedTitles = null);

/// <summary>Match percentage in [1, 99]; identical inputs always produce identical output.</summary>
public sealed record ScoredRecommendation(
    Guid MediaId, int MatchPercent, MatchConfidence Confidence, RecommendationReason Reason)
{
    /// <summary>Unrounded score in [0, 1] behind <see cref="MatchPercent"/>, for callers that combine further signals.</summary>
    public double Score { get; init; }
}

public interface IRecommendationEngine
{
    /// <summary>Returns candidates ordered from best to worst match for <paramref name="taste"/>.</summary>
    /// <param name="popularityCeiling">
    /// Catalog-wide popularity maximum. Passing the same ceiling everywhere makes a title's match % identical
    /// on Home, Swipe and Detail regardless of which candidate set is ranked. Null = max of the candidates.
    /// </param>
    IReadOnlyList<ScoredRecommendation> Rank(
        IReadOnlyCollection<RecommendationCandidate> candidates, TasteProfile taste, double? popularityCeiling = null);
}
