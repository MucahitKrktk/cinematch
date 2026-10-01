using CineMatch.Domain.Common;

namespace CineMatch.Domain.Interactions;

/// <summary>
/// Current library/taste state of one user for one media item.
/// Every state change also emits an <see cref="InteractionEvent"/> (see <see cref="PendingEvents"/>).
/// </summary>
public sealed class UserMediaInteraction : IAuditable
{
    public const byte MinRating = 1;
    public const byte MaxRating = 10;

    private readonly List<InteractionEvent> _pendingEvents = [];

    private UserMediaInteraction() { }

    public Guid UserId { get; private set; }
    public Guid MediaId { get; private set; }

    public bool IsWatched { get; private set; }
    public DateTime? WatchedAtUtc { get; private set; }
    public bool InWatchlist { get; private set; }
    public DateTime? WatchlistedAtUtc { get; private set; }
    public bool IsFavorite { get; private set; }
    public DateTime? FavoritedAtUtc { get; private set; }
    public Reaction Reaction { get; private set; }
    public DateTime? ReactedAtUtc { get; private set; }
    public byte? Rating { get; private set; }
    public DateTime? RatedAtUtc { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>True when the row carries any library/taste state worth persisting.</summary>
    public bool HasState => IsWatched || InWatchlist || IsFavorite || Reaction != Reaction.None || Rating is not null;

    /// <summary>Events produced since load; the application layer persists and clears them.</summary>
    public IReadOnlyList<InteractionEvent> PendingEvents => _pendingEvents;

    public static UserMediaInteraction Start(Guid userId, Guid mediaId) =>
        new() { UserId = userId, MediaId = mediaId };

    public void MarkWatched(InteractionSource source, DateTime nowUtc)
    {
        if (IsWatched) return;
        IsWatched = true;
        WatchedAtUtc = nowUtc;
        Emit(InteractionType.Watched, source, nowUtc);

        // Watching something fulfils the intent to watch it.
        if (InWatchlist) RemoveFromWatchlist(source, nowUtc);
    }

    public void MarkUnwatched(InteractionSource source, DateTime nowUtc)
    {
        if (!IsWatched) return;
        IsWatched = false;
        WatchedAtUtc = null;
        Emit(InteractionType.Unwatched, source, nowUtc);
    }

    public void AddToWatchlist(InteractionSource source, DateTime nowUtc)
    {
        if (InWatchlist) return;
        InWatchlist = true;
        WatchlistedAtUtc = nowUtc;
        Emit(InteractionType.WatchlistAdded, source, nowUtc);
    }

    public void RemoveFromWatchlist(InteractionSource source, DateTime nowUtc)
    {
        if (!InWatchlist) return;
        InWatchlist = false;
        WatchlistedAtUtc = null;
        Emit(InteractionType.WatchlistRemoved, source, nowUtc);
    }

    public void SetFavorite(bool favorite, InteractionSource source, DateTime nowUtc)
    {
        if (IsFavorite == favorite) return;
        IsFavorite = favorite;
        FavoritedAtUtc = favorite ? nowUtc : null;
        Emit(favorite ? InteractionType.Favorited : InteractionType.Unfavorited, source, nowUtc);

        // A favorite is by definition something the user liked.
        if (favorite) React(Reaction.Like, source, nowUtc);
    }

    public void React(Reaction reaction, InteractionSource source, DateTime nowUtc)
    {
        if (Reaction == reaction) return;
        Reaction = reaction;
        ReactedAtUtc = reaction == Reaction.None ? null : nowUtc;
        Emit(reaction switch
        {
            Reaction.Like => InteractionType.Liked,
            Reaction.Dislike => InteractionType.Disliked,
            _ => InteractionType.ReactionCleared,
        }, source, nowUtc);

        // The converse of "a favorite is liked": withdrawing the like withdraws the favorite, so an explicit dislike
        // is never outweighed by a stale favorite.
        if (reaction != Reaction.Like && IsFavorite) SetFavorite(false, source, nowUtc);
    }

    /// <summary>Records that the user passed on the item without judging it (e.g. swipe up).</summary>
    public void Skip(InteractionSource source, DateTime nowUtc) => Emit(InteractionType.Skipped, source, nowUtc);

    /// <summary>Records that the user accepted a recommendation; like <see cref="Skip"/>, an event without state.</summary>
    public void AcceptRecommendation(InteractionSource source, DateTime nowUtc) =>
        Emit(InteractionType.RecommendationAccepted, source, nowUtc);

    public void Rate(byte rating, InteractionSource source, DateTime nowUtc)
    {
        if (rating is < MinRating or > MaxRating)
            throw new DomainException($"Rating must be between {MinRating} and {MaxRating}.");

        // Rating implies the user has seen the title.
        MarkWatched(source, nowUtc);
        Rating = rating;
        RatedAtUtc = nowUtc;
        Emit(InteractionType.Rated, source, nowUtc, rating);
    }

    public void ClearRating(InteractionSource source, DateTime nowUtc)
    {
        if (Rating is null) return;
        Rating = null;
        RatedAtUtc = null;
        Emit(InteractionType.RatingCleared, source, nowUtc);
    }

    public void ClearPendingEvents() => _pendingEvents.Clear();

    private void Emit(InteractionType type, InteractionSource source, DateTime nowUtc, byte? rating = null) =>
        _pendingEvents.Add(InteractionEvent.Record(UserId, MediaId, type, source, nowUtc, rating));
}
