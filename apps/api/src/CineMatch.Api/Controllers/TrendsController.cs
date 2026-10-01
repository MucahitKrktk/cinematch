using CineMatch.Api.Infrastructure;
using CineMatch.Application.Browse;
using CineMatch.Application.Trends;
using CineMatch.Domain.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>Provider trending lists (TMDB day/week). Anonymous-friendly; match % and watchlist state only when signed in.</summary>
[ApiController]
[Route("api/v1/trends")]
[AllowAnonymous]
public sealed class TrendsController(ITrendsService trends) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<TrendPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<TrendPageDto> Get(
        [FromQuery] TrendWindow window = TrendWindow.Week,
        [FromQuery] CatalogTypeFilter type = CatalogTypeFilter.All,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        trends.GetAsync(new TrendQuery(window, type, page, pageSize), User.FindUserId(), cancellationToken);
}
