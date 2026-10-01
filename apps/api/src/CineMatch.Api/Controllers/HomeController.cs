using CineMatch.Api.Infrastructure;
using CineMatch.Application.Home;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/home")]
[AllowAnonymous]
public sealed class HomeController(IHomeFeedService homeFeedService) : ControllerBase
{
    /// <summary>Home feed. Anonymous users get the cold-start feed; signed-in users never see titles they already watched, liked, favorited, disliked or rated (watchlist stays).</summary>
    [HttpGet]
    [ProducesResponseType<HomeFeedDto>(StatusCodes.Status200OK)]
    public Task<HomeFeedDto> Get(CancellationToken cancellationToken) =>
        homeFeedService.GetAsync(User.FindUserId(), cancellationToken);
}
