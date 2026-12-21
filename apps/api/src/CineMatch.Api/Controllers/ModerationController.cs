using CineMatch.Api.Infrastructure;
using CineMatch.Application.Moderation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>Reported content, for moderators. Any other member gets 403.</summary>
[ApiController]
[Route("api/v1/moderation")]
[Authorize]
public sealed class ModerationController(IModerationService moderation) : ControllerBase
{
    [HttpGet("queue")]
    [ProducesResponseType<ModerationQueueDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<ModerationQueueDto> Queue([FromQuery] ModerationView view = ModerationView.Open, CancellationToken cancellationToken = default) =>
        moderation.QueueAsync(User.GetRequiredUserId(), view, cancellationToken);

    /// <summary>Hides a review, dismisses its reports, or restores it.</summary>
    [HttpPost("reviews/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Review(Guid id, ModerationRequest request, CancellationToken cancellationToken)
    {
        await moderation.ReviewAsync(User.GetRequiredUserId(), id, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Suspends a member (ends their sessions, hides what they shared), dismisses the reports, or reinstates them.</summary>
    [HttpPost("members/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Member(Guid id, ModerationRequest request, CancellationToken cancellationToken)
    {
        await moderation.MemberAsync(User.GetRequiredUserId(), id, request, cancellationToken);
        return NoContent();
    }
}
