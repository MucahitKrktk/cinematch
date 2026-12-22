namespace CineMatch.Domain.Interactions;

public enum InteractionType
{
    Watched = 1,
    Unwatched = 2,
    WatchlistAdded = 3,
    WatchlistRemoved = 4,
    /// <summary>History only: favorites were merged into likes; no new events of these two types are written.</summary>
    Favorited = 5,
    Unfavorited = 6,
    Liked = 7,
    Disliked = 8,
    ReactionCleared = 9,
    Rated = 10,
    RatingCleared = 11,
    Skipped = 12,
    /// <summary>The user chose a presented recommendation ("Bunu İzle"). Intent only: not a like, not watched.</summary>
    RecommendationAccepted = 13,
}
