using CineMatch.Domain.Common;

namespace CineMatch.Domain.Interactions;

/// <summary>
/// Append-only signal log consumed by the recommendation engine / taste profile.
/// Never updated or deleted by user actions; <see cref="UserMediaInteraction"/> holds current state.
/// </summary>
public sealed class InteractionEvent : Entity
{
    private InteractionEvent() { }

    public Guid UserId { get; private set; }
    public Guid MediaId { get; private set; }
    public InteractionType Type { get; private set; }
    public InteractionSource Source { get; private set; }
    public byte? Rating { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static InteractionEvent Record(
        Guid userId, Guid mediaId, InteractionType type, InteractionSource source, DateTime nowUtc, byte? rating = null) =>
        new()
        {
            UserId = userId,
            MediaId = mediaId,
            Type = type,
            Source = source,
            Rating = rating,
            OccurredAtUtc = nowUtc,
        };
}
