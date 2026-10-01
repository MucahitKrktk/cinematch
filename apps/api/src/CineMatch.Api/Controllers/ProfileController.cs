using CineMatch.Api.Infrastructure;
using CineMatch.Application.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/profile")]
[Authorize]
public sealed class ProfileController(IProfileService profiles) : ControllerBase
{
    /// <summary>The signed-in user's profile and Film DNA (taste profile from real interactions).</summary>
    [HttpGet]
    [ProducesResponseType<ProfileDto>(StatusCodes.Status200OK)]
    public Task<ProfileDto> Get(CancellationToken cancellationToken) => profiles.GetAsync(User.GetRequiredUserId(), cancellationToken);
}
