using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations;

namespace CineMatch.Application.Home;

public sealed record RecommendedMediaDto(MediaSummaryDto Media, int MatchPercent);

/// <summary>Why a title is tonight's pick.</summary>
public enum TonightSource
{
    /// <summary>The member put it on the watchlist.</summary>
    Watchlist = 1,
    /// <summary>The member said this kind of title is for them, and has not seen it.</summary>
    Taste = 2,
    /// <summary>The engine's own suggestion.</summary>
    Recommendation = 3,
}

public sealed record TonightPickDto(MediaSummaryDto Media, int MatchPercent, TonightSource Source, RecommendationReason Reason);

public sealed record RankedMediaDto(int Rank, MediaSummaryDto Media);

/// <summary>Entry point into Discover. Labels are localized by the client from <see cref="Key"/>.</summary>
public sealed record DiscoveryCollectionDto(string Key, string? ImageUrl);

public sealed record HomeFeedDto(
    /// <summary>What everyone is watching today: a handful of films and series from the daily trend list.</summary>
    IReadOnlyList<MediaSummaryDto> Today,
    /// <summary>Tonight's picks, best first: the watchlist, then liked but unseen titles, then recommendations.</summary>
    IReadOnlyList<TonightPickDto> Featured,
    IReadOnlyList<RecommendedMediaDto> Recommendations,
    IReadOnlyList<RankedMediaDto> Trending,
    IReadOnlyList<DiscoveryCollectionDto> Collections,
    /// <summary>Feed titles already in the signed-in viewer's watchlist (empty for guests).</summary>
    IReadOnlyList<Guid> InWatchlist);
