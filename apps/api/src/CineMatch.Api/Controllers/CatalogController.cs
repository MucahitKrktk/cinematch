using CineMatch.Api.Infrastructure;
using CineMatch.Application.Browse;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>Discover + Search over the local catalog. Anonymous-friendly; personal match only when signed in.</summary>
[ApiController]
[Route("api/v1")]
[AllowAnonymous]
public sealed class CatalogController(ICatalogBrowseService browse) : ControllerBase
{
    [HttpGet("catalog")]
    [ProducesResponseType<CatalogPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<CatalogPageDto> Query([FromQuery] CatalogQueryParameters parameters, CancellationToken cancellationToken) =>
        browse.QueryAsync(parameters.ToQuery(), User.FindUserId(), cancellationToken);

    [HttpGet("catalog/facets")]
    [ProducesResponseType<CatalogFacetsDto>(StatusCodes.Status200OK)]
    public Task<CatalogFacetsDto> Facets(CancellationToken cancellationToken) => browse.FacetsAsync(cancellationToken);

    /// <summary>Grouped quick results (titles + people) for the search palette.</summary>
    [HttpGet("search")]
    [ProducesResponseType<SearchResultsDto>(StatusCodes.Status200OK)]
    public Task<SearchResultsDto> Search([FromQuery] string q = "", [FromQuery] int limit = 8, CancellationToken cancellationToken = default) =>
        browse.SearchAsync(q.Length > CatalogQueryValidator.MaxQueryLength ? q[..CatalogQueryValidator.MaxQueryLength] : q, User.FindUserId(), limit, cancellationToken);
}

/// <summary>Query-string shape (<c>genre</c> may repeat). Binding only; validation lives in Application.</summary>
public sealed class CatalogQueryParameters
{
    public string? Q { get; set; }
    public CatalogTypeFilter Type { get; set; }
    public string[]? Genre { get; set; }
    public string? Mood { get; set; }
    public int? YearFrom { get; set; }
    public int? YearTo { get; set; }
    public decimal? Rating { get; set; }
    public int? RuntimeMin { get; set; }
    public int? RuntimeMax { get; set; }
    public string? Lang { get; set; }
    public string? Country { get; set; }
    public Guid? Person { get; set; }
    public string? Collection { get; set; }
    public CatalogSort? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;

    public CatalogQuery ToQuery() => new(
        Q, Type, Genre, Mood, YearFrom, YearTo, Rating, RuntimeMin, RuntimeMax,
        Lang?.ToLowerInvariant(), Country?.ToUpperInvariant(), Person, Collection, Sort, Page, PageSize);
}
