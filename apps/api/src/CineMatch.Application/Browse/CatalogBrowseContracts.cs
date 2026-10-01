using CineMatch.Application.Catalog;

namespace CineMatch.Application.Browse;

public enum CatalogTypeFilter
{
    All = 0,
    Movie = 1,
    TvShow = 2,
}

public enum CatalogSort
{
    /// <summary>Text relevance (exact → prefix → word prefix → contains), popularity as tie-breaker. Needs a query.</summary>
    Relevance = 0,
    Popularity = 1,
    Rating = 2,
    Newest = 3,
    /// <summary>Personal match via the recommendation engine; signed-in users only.</summary>
    Match = 4,
}

public sealed record CatalogQuery(
    string? Q = null,
    CatalogTypeFilter Type = CatalogTypeFilter.All,
    IReadOnlyList<string>? Genres = null,
    string? Mood = null,
    int? YearFrom = null,
    int? YearTo = null,
    decimal? MinRating = null,
    int? RuntimeMin = null,
    int? RuntimeMax = null,
    string? Language = null,
    string? Country = null,
    Guid? PersonId = null,
    string? Collection = null,
    CatalogSort? Sort = null,
    int Page = 1,
    int PageSize = 24);

/// <param name="MatchPercent">Only for signed-in users (never a fake personal score for guests).</param>
public sealed record CatalogItemDto(MediaSummaryDto Media, int? MatchPercent);

public sealed record PersonSummaryDto(Guid Id, string Name, string? ProfileUrl, IReadOnlyList<string> KnownFor, int Credits);

/// <param name="Sort">The sort actually applied (e.g. Match falls back to Popularity for guests).</param>
/// <param name="Person">Echo of the person filter, for the UI chip.</param>
public sealed record CatalogPageDto(
    IReadOnlyList<CatalogItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    bool HasMore,
    CatalogSort Sort,
    bool Personalized,
    PersonSummaryDto? Person);

public sealed record SearchResultsDto(IReadOnlyList<CatalogItemDto> Media, IReadOnlyList<PersonSummaryDto> People);

public sealed record FacetDto(string Value, string Label, int Count);

public sealed record CatalogFacetsDto(IReadOnlyList<FacetDto> Genres, IReadOnlyList<FacetDto> Languages, IReadOnlyList<FacetDto> Countries);
