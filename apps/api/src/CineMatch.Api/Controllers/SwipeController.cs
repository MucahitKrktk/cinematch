using CineMatch.Api.Infrastructure;
using CineMatch.Application.Swipe;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/swipe")]
[Authorize]
public sealed class SwipeController(ISwipeService swipeService) : ControllerBase
{
    /// <summary>Next batch of swipe candidates. <paramref name="exclude"/> lists ids the client already holds.</summary>
    [HttpGet]
    [ProducesResponseType<SwipeBatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<SwipeBatchDto> Get(
        [FromQuery] int limit = SwipeBatchRequest.DefaultLimit,
        [FromQuery] Guid[]? exclude = null,
        CancellationToken cancellationToken = default) =>
        swipeService.GetBatchAsync(User.GetRequiredUserId(), new SwipeBatchRequest(limit, exclude ?? []), cancellationToken);
}
