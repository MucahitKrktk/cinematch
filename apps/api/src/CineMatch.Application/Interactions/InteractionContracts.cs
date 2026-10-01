using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Interactions;

public enum InteractionAction
{
    Like = 1,
    Dislike = 2,
    ClearReaction = 3,
    /// <summary>"İzlemedim / Geç": recorded as an event only; never treated as dislike.</summary>
    Skip = 4,
    WatchlistAdd = 5,
    WatchlistRemove = 6,
    Watched = 7,
    Unwatched = 8,
    /// <summary>Favorite implies Like (domain rule).</summary>
    Favorite = 9,
    Unfavorite = 10,
    /// <summary>"Bunu İzle" on a recommendation: recorded as an event only; never treated as like or watched.</summary>
    AcceptRecommendation = 11,
}

public sealed record InteractionRequest(Guid MediaId, InteractionAction Action, InteractionSource Source);

public sealed record InteractionStateDto(
    Guid MediaId, bool IsWatched, bool InWatchlist, bool IsFavorite, Reaction Reaction, byte? Rating)
{
    public static InteractionStateDto From(UserMediaInteraction state) =>
        new(state.MediaId, state.IsWatched, state.InWatchlist, state.IsFavorite, state.Reaction, state.Rating);
}
