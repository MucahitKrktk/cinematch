using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Swipe;

public sealed record SwipeBatchRequest(int Limit, IReadOnlyList<Guid> Exclude)
{
    public const int DefaultLimit = 10;
}

public sealed record SwipeCardDto(
    MediaSummaryDto Media,
    string? Overview,
    int MatchPercent,
    MatchConfidence Confidence,
    RecommendationReason Reason);

public sealed record SwipeRecentDto(MediaSummaryDto Media, InteractionType Type, DateTime OccurredAtUtc);

public sealed record SwipeProfileDto(int SignalCount, MatchConfidence Confidence);

/// <param name="HasMore">More unseen candidates exist beyond this batch.</param>
public sealed record SwipeBatchDto(
    IReadOnlyList<SwipeCardDto> Items,
    bool HasMore,
    SwipeProfileDto Profile,
    IReadOnlyList<SwipeRecentDto> Recent);
