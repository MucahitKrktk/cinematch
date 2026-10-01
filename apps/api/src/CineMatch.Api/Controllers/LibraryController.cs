using CineMatch.Api.Infrastructure;
using CineMatch.Application.Browse;
using CineMatch.Application.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/library")]
[Authorize]
public sealed class LibraryController(ILibraryService library) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<LibraryPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<LibraryPageDto> Get([FromQuery] LibraryQueryParameters parameters, CancellationToken cancellationToken) =>
        library.QueryAsync(User.GetRequiredUserId(), parameters.ToQuery(), cancellationToken);
}

public sealed class LibraryQueryParameters
{
    public LibraryView View { get; set; } = LibraryView.Watchlist;
    public CatalogTypeFilter Type { get; set; }
    public string[]? Genre { get; set; }
    public int? YearFrom { get; set; }
    public int? YearTo { get; set; }
    public string? Q { get; set; }
    public LibrarySort Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;

    public LibraryQuery ToQuery() => new(View, Type, Genre, YearFrom, YearTo, Q, Sort, Page, PageSize);
}
