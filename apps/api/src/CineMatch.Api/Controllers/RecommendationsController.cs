using CineMatch.Api.Infrastructure;
using CineMatch.Application.Tonight;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/recommendations")]
[AllowAnonymous]
public sealed class RecommendationsController(ITonightService tonight) : ControllerBase
{
    /// <summary>"Bu akşam ne izlesem?": the server decides — one primary title and at most two alternatives.</summary>
    [HttpPost("tonight")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType<TonightDecisionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<TonightDecisionDto> Tonight(TonightRequest request, CancellationToken cancellationToken) =>
        tonight.DecideAsync(request, User.FindUserId(), cancellationToken);
}
