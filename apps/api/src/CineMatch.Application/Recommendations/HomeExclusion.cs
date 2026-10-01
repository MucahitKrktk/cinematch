using System.Linq.Expressions;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Recommendations;

/// <summary>Which titles the Home "Senin için önerilenler" row never shows: the current policy or the pre-13C one (before/after measurement).</summary>
public enum HomeExclusionMode
{
    /// <summary>Watched, disliked, liked (favorites are likes) or explicitly rated. Watchlist is intent, not an evaluation: it stays.</summary>
    Current,

    /// <summary>Phase 13A/13B behaviour: watched or disliked only. Kept for the frozen before/after benchmark.</summary>
    Legacy,
}

/// <summary>
/// Single source of truth for Home's exclusions, shared by V1 (<see cref="Home.HomeFeedService"/>), the offline evaluator and the
/// V2 shadow pipeline so every engine is compared under the same rule. Only the Home recommendation row applies it: Discover,
/// Search, Library, Swipe (which has its own, wider rule) and Tonight are unaffected.
/// </summary>
public static class HomeExclusion
{
    /// <summary>The same rule as an EF-translatable predicate over the user's interaction rows.</summary>
    public static readonly Expression<Func<UserMediaInteraction, bool>> CurrentPredicate =
        i => i.IsWatched || i.Reaction != Reaction.None || i.IsFavorite || i.Rating != null;

    private static readonly Func<UserMediaInteraction, bool> CurrentCompiled = CurrentPredicate.Compile();

    public static bool IsExcluded(UserMediaInteraction state, HomeExclusionMode mode = HomeExclusionMode.Current) =>
        mode == HomeExclusionMode.Legacy ? state.IsWatched || state.Reaction == Reaction.Dislike : CurrentCompiled(state);
}
