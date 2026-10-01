using CineMatch.Api.Infrastructure;
using CineMatch.Application.Interactions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

[ApiController]
[Route("api/v1/interactions")]
[Authorize]
public sealed class InteractionsController(IInteractionService interactionService) : ControllerBase
{
    /// <summary>
    /// Single contract for user ↔ media actions (Like, Dislike, ClearReaction, Skip, WatchlistAdd, WatchlistRemove, Watched).
    /// Always applies to the signed-in user; returns the resulting state.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<InteractionStateDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<InteractionStateDto> Apply(InteractionRequest request, CancellationToken cancellationToken) =>
        interactionService.ApplyAsync(User.GetRequiredUserId(), request, cancellationToken);
}
