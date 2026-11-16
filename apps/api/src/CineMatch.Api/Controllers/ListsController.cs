using CineMatch.Api.Infrastructure;
using CineMatch.Application.Lists;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineMatch.Api.Controllers;

/// <summary>The caller's own custom lists. Someone else's list answers 404, exactly like a missing one.</summary>
[ApiController]
[Route("api/v1/lists")]
[Authorize]
public sealed class ListsController(IUserListService lists) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<UserListPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UserListPageDto> GetLists(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 24, [FromQuery] Guid? mediaId = null, CancellationToken cancellationToken = default) =>
        lists.GetListsAsync(User.GetRequiredUserId(), new UserListsQuery(page, pageSize, mediaId), cancellationToken);

    [HttpPost]
    [ProducesResponseType<UserListSummaryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(UserListRequest request, CancellationToken cancellationToken)
    {
        var created = await lists.CreateAsync(User.GetRequiredUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserListDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UserListDetailDto> Get(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 48, CancellationToken cancellationToken = default) =>
        lists.GetAsync(User.GetRequiredUserId(), id, new UserListItemsQuery(page, pageSize), cancellationToken);

    /// <summary>A list by its share link: readable by anyone once its owner made it public (and always by the owner).</summary>
    [HttpGet("shared/{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<SharedListDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SharedListDto> GetShared(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 48, CancellationToken cancellationToken = default) =>
        lists.GetSharedAsync(User.FindUserId(), id, new UserListItemsQuery(page, pageSize), cancellationToken);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<UserListSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UserListSummaryDto> Update(Guid id, UserListRequest request, CancellationToken cancellationToken) =>
        lists.UpdateAsync(User.GetRequiredUserId(), id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await lists.DeleteAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>Adds a title (idempotent: already there → unchanged).</summary>
    [HttpPut("{id:guid}/items/{mediaId:guid}")]
    [ProducesResponseType<UserListItemChangeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UserListItemChangeDto> AddItem(Guid id, Guid mediaId, CancellationToken cancellationToken) =>
        lists.AddItemAsync(User.GetRequiredUserId(), id, mediaId, cancellationToken);

    /// <summary>Removes a title (idempotent: not there → unchanged).</summary>
    [HttpDelete("{id:guid}/items/{mediaId:guid}")]
    [ProducesResponseType<UserListItemChangeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UserListItemChangeDto> RemoveItem(Guid id, Guid mediaId, CancellationToken cancellationToken) =>
        lists.RemoveItemAsync(User.GetRequiredUserId(), id, mediaId, cancellationToken);
}
