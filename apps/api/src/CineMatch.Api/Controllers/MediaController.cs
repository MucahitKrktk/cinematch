using CineMatch.Api.Infrastructure;
using CineMatch.Application.Details;
using CineMatch.Application.Home;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>Movie/TV detail. Anonymous viewers get the page; personal fields appear when signed in.</summary>
[ApiController]
[Route("api/v1/media/{id:guid}")]
[AllowAnonymous]
public sealed class MediaController(IMediaDetailService detailService, ITrailerService trailers) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<MediaDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<MediaDetailDto> Get(Guid id, CancellationToken cancellationToken) =>
        detailService.GetAsync(id, User.FindUserId(), cancellationToken);

    [HttpGet("similar")]
    [ProducesResponseType<IReadOnlyList<RecommendedMediaDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<RecommendedMediaDto>> Similar(Guid id, [FromQuery] int limit = 12, CancellationToken cancellationToken = default) =>
        detailService.GetSimilarAsync(id, User.FindUserId(), limit, cancellationToken);

    /// <summary>"Where to watch" via IStreamingProvider; NotConfigured until a source is integrated.</summary>
    [HttpGet("availability")]
    [ProducesResponseType<AvailabilityDto>(StatusCodes.Status200OK)]
    public Task<AvailabilityDto> Availability(Guid id, [FromQuery] string country = "TR", CancellationToken cancellationToken = default) =>
        detailService.GetAvailabilityAsync(id, country, cancellationToken);

    /// <summary>The title's trailer (a YouTube video id) via ITrailerProvider.</summary>
    [HttpGet("trailer")]
    [ProducesResponseType<TrailerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TrailerDto> Trailer(Guid id, CancellationToken cancellationToken) => trailers.GetAsync(id, cancellationToken);
}
