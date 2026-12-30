using CineMatch.Application.Browse;
using CineMatch.Application.Catalog;
using CineMatch.Application.Interactions;

namespace CineMatch.Application.Library;

public enum LibraryView
{
    Watchlist = 1,
    Watched = 2,
    /// <summary>Every like, seen or not.</summary>
    Liked = 4,
    /// <summary>Watched and liked: the hearts in the library.</summary>
    Loved = 5,
    /// <summary>Liked without having been watched ("bana göre"): it teaches the taste, it is not a library entry.</summary>
    Taste = 6,
}

public enum LibrarySort
{
    /// <summary>Most recently added to this view (watchlisted / watched / liked at).</summary>
    Recent = 0,
    Rating = 1,
    Year = 2,
    Title = 3,
    /// <summary>Personal match (engine); mostly useful for the watchlist.</summary>
    Match = 4,
}

public sealed record LibraryQuery(
    LibraryView View,
    CatalogTypeFilter Type = CatalogTypeFilter.All,
    IReadOnlyList<string>? Genres = null,
    int? YearFrom = null,
    int? YearTo = null,
    string? Q = null,
    LibrarySort Sort = LibrarySort.Recent,
    int Page = 1,
    int PageSize = 24);

public sealed record LibraryCountsDto(int Watchlist, int Watched, int Liked, int Loved);

/// <param name="AddedAtUtc">When the title entered this view.</param>
public sealed record LibraryItemDto(MediaSummaryDto Media, InteractionStateDto State, DateTime? AddedAtUtc, int? MatchPercent);

public sealed record LibraryPageDto(
    IReadOnlyList<LibraryItemDto> Items, int Page, int PageSize, int TotalCount, bool HasMore, LibraryCountsDto Counts);
