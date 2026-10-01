using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Recommendations.Analytics;

/// <summary>
/// Rebuilds what the system knew about a user at a past moment by replaying the append-only interaction log through the domain aggregate
/// (so watch → leaves the watchlist, favorite → like, etc. hold exactly as they did live). Used to compute, for an impression, the
/// V2 affinity the engine would have had then.
/// </summary>
public static class InteractionReplay
{
    /// <summary>State of every title the user touched before <paramref name="beforeUtc"/> (events strictly earlier), in event order.</summary>
    public static Dictionary<Guid, UserMediaInteraction> StatesBefore(IEnumerable<InteractionRow> events, DateTime beforeUtc)
    {
        var states = new Dictionary<Guid, UserMediaInteraction>();
        foreach (var e in events.Where(e => e.AtUtc < beforeUtc).OrderBy(e => e.AtUtc))
        {
            if (!states.TryGetValue(e.MediaId, out var s)) states[e.MediaId] = s = UserMediaInteraction.Start(Guid.Empty, e.MediaId);
            Apply(s, e);
        }
        return states;
    }

    public static UserStateV2 UserStateBefore(IEnumerable<InteractionRow> events, DateTime beforeUtc, string seedKey)
    {
        var states = StatesBefore(events, beforeUtc);
        return UserStateV2.From(states.Values, states.Values.SelectMany(s => s.PendingEvents), seedKey);
    }

    private static void Apply(UserMediaInteraction s, InteractionRow e)
    {
        switch (e.Type)
        {
            case InteractionType.Watched: s.MarkWatched(e.Source, e.AtUtc); break;
            case InteractionType.Unwatched: s.MarkUnwatched(e.Source, e.AtUtc); break;
            case InteractionType.WatchlistAdded: s.AddToWatchlist(e.Source, e.AtUtc); break;
            case InteractionType.WatchlistRemoved: s.RemoveFromWatchlist(e.Source, e.AtUtc); break;
            case InteractionType.Favorited: s.SetFavorite(true, e.Source, e.AtUtc); break;
            case InteractionType.Unfavorited: s.SetFavorite(false, e.Source, e.AtUtc); break;
            case InteractionType.Liked: s.React(Reaction.Like, e.Source, e.AtUtc); break;
            case InteractionType.Disliked: s.React(Reaction.Dislike, e.Source, e.AtUtc); break;
            case InteractionType.ReactionCleared: s.React(Reaction.None, e.Source, e.AtUtc); break;
            case InteractionType.Skipped: s.Skip(e.Source, e.AtUtc); break;
            case InteractionType.RecommendationAccepted: s.AcceptRecommendation(e.Source, e.AtUtc); break;
            // Rated / RatingCleared carry a value the log keeps separately; the product has no rating action yet, so nothing to replay.
        }
    }
}
