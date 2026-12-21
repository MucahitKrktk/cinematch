using CineMatch.Api.Infrastructure;
using CineMatch.Application.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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

    /// <summary>Members the caller has blocked.</summary>
    [HttpGet("me/blocked")]
    [ProducesResponseType<IReadOnlyList<BlockedUserDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BlockedUserDto>> Blocked(CancellationToken cancellationToken) =>
        social.BlockedAsync(User.GetRequiredUserId(), cancellationToken);

    /// <summary>Blocks a member: neither sees the other's content any more, and follows between them end. Idempotent.</summary>
    [HttpPut("{id:guid}/block")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Block(Guid id, CancellationToken cancellationToken)
    {
        await social.BlockAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/block")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unblock(Guid id, CancellationToken cancellationToken)
    {
        await social.UnblockAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>Reports a member (name, behaviour, or a shared list of theirs) for moderation. Idempotent while open.</summary>
    [HttpPost("{id:guid}/report")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Report(Guid id, ReportMemberRequest request, CancellationToken cancellationToken)
    {
        await social.ReportAsync(User.GetRequiredUserId(), id, request, cancellationToken);
        return NoContent();
    }
}
