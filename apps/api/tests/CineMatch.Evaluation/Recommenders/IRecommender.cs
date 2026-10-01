using CineMatch.Evaluation.Data;

namespace CineMatch.Evaluation.Recommenders;

/// <summary>The surfaces a recommender serves; each has its own candidate policy in production.</summary>
public enum Surface
{
    /// <summary>Home "Senin için önerilenler" (production shows 10).</summary>
    Home,
    /// <summary>Movie Swipe batch.</summary>
    Swipe,
    /// <summary>Discover "Sana özel" (sort=Match).</summary>
    ForYou,
}

/// <param name="MatchClaimed">False when the engine declines to show a personal match (V2: not enough evidence); MatchPercent is then 0.</param>
/// <param name="Confidence">Continuous profile confidence ∈ [0, 1] when the engine reports one (V2).</param>
public sealed record Recommendation(Guid MediaId, int MatchPercent, double Score, bool Exploration = false, bool MatchClaimed = true, double? Confidence = null);

/// <summary>
/// An engine under evaluation. V1 wraps the production code; V2 will implement the same contract, so every
/// dataset, metric and persona runs unchanged against both.
/// </summary>
public interface IRecommender
{
    string Name { get; }

    /// <param name="history">The user's interactions up to the evaluation moment (chronological).</param>
    /// <param name="nowUtc">The evaluation moment (skip cooldowns are relative to it).</param>
    IReadOnlyList<Recommendation> Recommend(EvalDataset data, IReadOnlyList<EvalEvent> history, Surface surface, int count, DateTime nowUtc);
}
