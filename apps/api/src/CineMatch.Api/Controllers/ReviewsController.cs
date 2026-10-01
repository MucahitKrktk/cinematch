using CineMatch.Api.Infrastructure;
using CineMatch.Application.Interactions;
using CineMatch.Application.Reviews;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CineMatch.Api.Controllers;

/// <summary>
/// Ratings and reviews. Reading is public; every write belongs to the signed-in member and is addressed by title
/// ("my rating / my review of this title"), so no request can name another member's rating or review.
/// </summary>
[ApiController]
[Route("api/v1")]
public sealed class ReviewsController(
    IInteractionService interactions,
    IReviewService reviews,
    IValidator<SetRatingRequest> ratingValidator) : ControllerBase
{
    /// <summary>Sets the caller's 1–10 rating. Implies watched. Returns the resulting interaction state.</summary>
    [Authorize]
    [HttpPut("media/{mediaId:guid}/rating")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType<InteractionStateDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<InteractionStateDto> SetRating(Guid mediaId, SetRatingRequest request, CancellationToken cancellationToken)
    {
        await ratingValidator.ValidateAndThrowAsync(request, cancellationToken);
        return await interactions.RateAsync(User.GetRequiredUserId(), mediaId, (byte)request.Rating, cancellationToken);
    }

    /// <summary>Removes the caller's rating; the title stays watched.</summary>
    [Authorize]
    [HttpDelete("media/{mediaId:guid}/rating")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType<InteractionStateDto>(StatusCodes.Status200OK)]
    public Task<InteractionStateDto> ClearRating(Guid mediaId, CancellationToken cancellationToken) =>
        interactions.RateAsync(User.GetRequiredUserId(), mediaId, null, cancellationToken);

    /// <summary>Community rating summary (count, average, 1–10 distribution), review count and, when signed in, the viewer's own review.</summary>
    [AllowAnonymous]
    [HttpGet("media/{mediaId:guid}/community")]
    [ProducesResponseType<CommunityDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CommunityDto> Community(Guid mediaId, CancellationToken cancellationToken) =>
        reviews.CommunityAsync(mediaId, User.FindUserId(), cancellationToken);

    /// <summary>Reviews of a title, newest first. Spoiler reviews are flagged, not withheld: the client hides them until asked.</summary>
    [AllowAnonymous]
    [HttpGet("media/{mediaId:guid}/reviews")]
    [ProducesResponseType<ReviewPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ReviewPageDto> List(Guid mediaId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) =>
        reviews.ListAsync(mediaId, User.FindUserId(), new ReviewListQuery(page, pageSize), cancellationToken);

    /// <summary>Writes the caller's review of the title, or replaces it: one review per member and title.</summary>
    [Authorize]
    [HttpPut("media/{mediaId:guid}/review")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType<ReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ReviewDto> Save(Guid mediaId, SaveReviewRequest request, CancellationToken cancellationToken) =>
        reviews.SaveAsync(User.GetRequiredUserId(), mediaId, request, cancellationToken);

    [Authorize]
    [HttpDelete("media/{mediaId:guid}/review")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid mediaId, CancellationToken cancellationToken)
    {
        await reviews.DeleteAsync(User.GetRequiredUserId(), mediaId, cancellationToken);
        return NoContent();
    }

    /// <summary>The caller's own reviews, most recently changed first ("Yorumlarım").</summary>
    [Authorize]
    [HttpGet("users/me/reviews")]
    [ProducesResponseType<MyReviewPageDto>(StatusCodes.Status200OK)]
    public Task<MyReviewPageDto> Mine([FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken cancellationToken = default) =>
        reviews.MineAsync(User.GetRequiredUserId(), new MyReviewsQuery(page, pageSize), cancellationToken);

    /// <summary>Reports someone else's review for moderation. Idempotent; reporting your own review is refused (422).</summary>
    [Authorize]
    [HttpPost("reviews/{reviewId:guid}/report")]
    [EnableRateLimiting(AuthRateLimitOptions.DecisionPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Report(Guid reviewId, ReportReviewRequest request, CancellationToken cancellationToken)
    {
        await reviews.ReportAsync(User.GetRequiredUserId(), reviewId, request, cancellationToken);
        return NoContent();
    }
}
