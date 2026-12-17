using CineMatch.Api.Infrastructure;
using CineMatch.Application.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>What the people a member follows shared (feed) and what concerns the member directly (notifications). Members only.</summary>
[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class ActivityController(IActivityService activity) : ControllerBase
{
    /// <summary>Reviews by the members the caller follows, newest first.</summary>
    [HttpGet("feed")]
    [ProducesResponseType<FeedPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<FeedPageDto> Feed([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        activity.FeedAsync(User.GetRequiredUserId(), new FeedQuery(page, pageSize), cancellationToken);

    /// <summary>The latest notifications (new followers, reviews by followed members) and how many are unread.</summary>
    [HttpGet("notifications")]
    [ProducesResponseType<NotificationsDto>(StatusCodes.Status200OK)]
    public Task<NotificationsDto> Notifications(CancellationToken cancellationToken) =>
        activity.NotificationsAsync(User.GetRequiredUserId(), cancellationToken);

    [HttpGet("notifications/unread-count")]
    [ProducesResponseType<UnreadCountDto>(StatusCodes.Status200OK)]
    public Task<UnreadCountDto> UnreadCount(CancellationToken cancellationToken) =>
        activity.UnreadCountAsync(User.GetRequiredUserId(), cancellationToken);

    /// <summary>Marks everything up to now as read.</summary>
    [HttpPost("notifications/seen")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkSeen(CancellationToken cancellationToken)
    {
        await activity.MarkSeenAsync(User.GetRequiredUserId(), cancellationToken);
        return NoContent();
    }
}
