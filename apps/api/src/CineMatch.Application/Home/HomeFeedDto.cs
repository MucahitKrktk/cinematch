using CineMatch.Application.Catalog;

namespace CineMatch.Application.Home;

public sealed record RecommendedMediaDto(MediaSummaryDto Media, int MatchPercent);

public sealed record RankedMediaDto(int Rank, MediaSummaryDto Media);

/// <summary>Entry point into Discover. Labels are localized by the client from <see cref="Key"/>.</summary>
public sealed record DiscoveryCollectionDto(string Key, string? ImageUrl);

public sealed record HomeFeedDto(
    IReadOnlyList<RecommendedMediaDto> Featured,
    IReadOnlyList<RecommendedMediaDto> Recommendations,
    IReadOnlyList<RankedMediaDto> Trending,
    IReadOnlyList<DiscoveryCollectionDto> Collections,
    /// <summary>Feed titles already in the signed-in viewer's watchlist (empty for guests).</summary>
    IReadOnlyList<Guid> InWatchlist);
