using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Swipe;

/// <param name="Type">Only films or only series; null (the default) is the usual mix. It narrows the candidate set before ranking: scoring is untouched.</param>
public sealed record SwipeBatchRequest(int Limit, IReadOnlyList<Guid> Exclude, MediaType? Type = null)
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
