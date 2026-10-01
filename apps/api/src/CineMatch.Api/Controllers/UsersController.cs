using CineMatch.Api.Infrastructure;
using CineMatch.Application.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>Finding and following other members. Members only; responses carry public fields only (never e-mail).</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize]
public sealed class UsersController(ISocialService social) : ControllerBase
{
    /// <summary>People search by display name.</summary>
    [HttpGet]
    [ProducesResponseType<UserPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UserPageDto> Search([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        social.SearchAsync(User.GetRequiredUserId(), new UserSearchQuery(q, page, pageSize), cancellationToken);

    /// <summary>Who the caller follows (most recent first) and the caller's own follower/following counts.</summary>
    [HttpGet("me/following")]
    [ProducesResponseType<FollowingPageDto>(StatusCodes.Status200OK)]
    public Task<FollowingPageDto> Following([FromQuery] int page = 1, [FromQuery] int pageSize = 24, CancellationToken cancellationToken = default) =>
        social.FollowingAsync(User.GetRequiredUserId(), new FollowingQuery(page, pageSize), cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PublicProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PublicProfileDto> Profile(Guid id, CancellationToken cancellationToken) =>
        social.ProfileAsync(User.GetRequiredUserId(), id, cancellationToken);

    [HttpPut("{id:guid}/follow")]
    [ProducesResponseType<FollowStateDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<FollowStateDto> Follow(Guid id, CancellationToken cancellationToken) =>
        social.FollowAsync(User.GetRequiredUserId(), id, cancellationToken);

    [HttpDelete("{id:guid}/follow")]
    [ProducesResponseType<FollowStateDto>(StatusCodes.Status200OK)]
    public Task<FollowStateDto> Unfollow(Guid id, CancellationToken cancellationToken) =>
        social.UnfollowAsync(User.GetRequiredUserId(), id, cancellationToken);
}
