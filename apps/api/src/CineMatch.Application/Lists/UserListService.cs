using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Catalog;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Social;
using CineMatch.Domain.Common;
using CineMatch.Domain.Lists;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Lists;

public interface IUserListService
{
    Task<UserListPageDto> GetListsAsync(Guid userId, UserListsQuery query, CancellationToken cancellationToken);
    Task<UserListDetailDto> GetAsync(Guid userId, Guid listId, UserListItemsQuery query, CancellationToken cancellationToken);
    /// <summary>A public list for anyone (also its owner, public or not). A private list of someone else is a 404, like a missing one.</summary>
    Task<SharedListDto> GetSharedAsync(Guid? viewerId, Guid listId, UserListItemsQuery query, CancellationToken cancellationToken);
    Task<UserListSummaryDto> CreateAsync(Guid userId, UserListRequest request, CancellationToken cancellationToken);
    Task<UserListSummaryDto> UpdateAsync(Guid userId, Guid listId, UserListRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid userId, Guid listId, CancellationToken cancellationToken);

    /// <summary>Idempotent: adding a title the list already holds changes nothing.</summary>
    Task<UserListItemChangeDto> AddItemAsync(Guid userId, Guid listId, Guid mediaId, CancellationToken cancellationToken);

    /// <summary>Idempotent: removing a title the list does not hold changes nothing.</summary>
    Task<UserListItemChangeDto> RemoveItemAsync(Guid userId, Guid listId, Guid mediaId, CancellationToken cancellationToken);
}

/// <summary>
/// Custom lists. Every write is scoped to the caller, and so is every read except a list its owner made public
/// (<see cref="GetSharedAsync"/>): someone else's private list is indistinguishable from a missing one (404), so ids cannot be probed. Entries are keyed by (list, title), so a duplicate add — even a racing one — stays
/// one row; positions come from a database sequence (list order = order added). Adds to one list run behind its row
/// lock (<see cref="IListWriteGate"/>), so the item limit holds under any concurrency. Name/description edits are
/// last-writer-wins.
/// </summary>
public sealed class UserListService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider,
    IListWriteGate listWriteGate,
    IValidator<UserListRequest> requestValidator,
    IValidator<UserListsQuery> listsValidator,
    IValidator<UserListItemsQuery> itemsValidator) : IUserListService
{
    public const int MaxListsPerUser = 100;
    public const int PreviewCount = 4;
    private const int MaxAttempts = 3;

    public async Task<UserListPageDto> GetListsAsync(Guid userId, UserListsQuery query, CancellationToken cancellationToken)
    {
        await listsValidator.ValidateAndThrowAsync(query, cancellationToken);
        var owned = db.UserLists.AsNoTracking().Where(l => l.UserId == userId);
        var total = await owned.CountAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;
        var page = owned.OrderByDescending(l => l.UpdatedAtUtc).ThenBy(l => l.Id).Skip(skip).Take(query.PageSize);
        var items = await SummariesAsync(page, query.MediaId, cancellationToken);
        return new UserListPageDto(items, query.Page, query.PageSize, total, skip + items.Count < total);
    }

    public async Task<UserListDetailDto> GetAsync(Guid userId, Guid listId, UserListItemsQuery query, CancellationToken cancellationToken)
    {
        await itemsValidator.ValidateAndThrowAsync(query, cancellationToken);
        var summary = (await SummariesAsync(Owned(userId, listId).AsNoTracking(), null, cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException("List", listId);

        var (items, hasMore) = await ItemsAsync(userId, listId, summary.ItemCount, query, cancellationToken);
        return new UserListDetailDto(summary, items, query.Page, query.PageSize, summary.ItemCount, hasMore);
    }

    public async Task<SharedListDto> GetSharedAsync(Guid? viewerId, Guid listId, UserListItemsQuery query, CancellationToken cancellationToken)
    {
        await itemsValidator.ValidateAndThrowAsync(query, cancellationToken);
        var visible = db.UserLists.AsNoTracking().Where(l => l.Id == listId && (l.IsPublic || l.UserId == viewerId));
        var owner = await visible
            .Join(db.VisibleUsers(viewerId), l => l.UserId, u => u.Id, (l, u) => new { u.Id, u.DisplayName })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("List", listId);
        var summary = (await SummariesAsync(visible, null, cancellationToken)).Single();

        var (items, hasMore) = await ItemsAsync(viewerId, listId, summary.ItemCount, query, cancellationToken);
        return new SharedListDto(summary, owner.Id, owner.DisplayName, owner.Id == viewerId, items, query.Page, query.PageSize, summary.ItemCount, hasMore);
    }

    /// <summary>One page of a list's titles in list order. Matches are computed for <paramref name="viewerId"/>; none for a guest.</summary>
    private async Task<(List<UserListItemDto> Items, bool HasMore)> ItemsAsync(
        Guid? viewerId, Guid listId, int itemCount, UserListItemsQuery query, CancellationToken cancellationToken)
    {
        var skip = (query.Page - 1) * query.PageSize;
        var entries = await db.UserListItems.AsNoTracking()
            .Where(i => i.ListId == listId)
            .OrderBy(i => i.Position).ThenBy(i => i.MediaId)
            .Skip(skip).Take(query.PageSize)
            .Select(i => new { i.MediaId, i.AddedAtUtc })
            .ToListAsync(cancellationToken);
        var ids = entries.Select(e => e.MediaId).ToList();
        var rows = await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id) && !m.IsAdult).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);

        var matches = new Dictionary<Guid, int>();
        if (rows.Count > 0 && viewerId is { } viewer)
        {
            var taste = await tasteProfiles.BuildAsync(viewer, cancellationToken);
            var ceiling = await db.PopularityCeilingAsync(cancellationToken);
            matches = recommendationEngine
                .Rank(rows.Values.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList(), taste, ceiling)
                .ToDictionary(s => s.MediaId, s => s.MatchPercent);
        }

        var items = entries
            .Where(e => rows.ContainsKey(e.MediaId))
            .Select(e => new UserListItemDto(rows[e.MediaId].ToDto(artwork), matches.TryGetValue(e.MediaId, out var match) ? match : null, e.AddedAtUtc))
            .ToList();
        return (items, skip + entries.Count < itemCount);
    }

    public async Task<UserListSummaryDto> CreateAsync(Guid userId, UserListRequest request, CancellationToken cancellationToken)
    {
        await requestValidator.ValidateAndThrowAsync(request, cancellationToken);
        if (await db.UserLists.CountAsync(l => l.UserId == userId, cancellationToken) >= MaxListsPerUser)
            throw new DomainException($"You can have at most {MaxListsPerUser} lists.");

        var list = UserList.Create(userId, request.Name, request.Description);
        if (request.IsPublic is { } isPublic) list.SetVisibility(isPublic);
        db.UserLists.Add(list);
        await db.SaveChangesAsync(cancellationToken);
        return await SummaryAsync(userId, list.Id, cancellationToken);
    }

    public async Task<UserListSummaryDto> UpdateAsync(Guid userId, Guid listId, UserListRequest request, CancellationToken cancellationToken)
    {
        await requestValidator.ValidateAndThrowAsync(request, cancellationToken);
        await WithRetryAsync(async () =>
        {
            var list = await Owned(userId, listId).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("List", listId);
            list.Edit(request.Name, request.Description);
            if (request.IsPublic is { } isPublic) list.SetVisibility(isPublic);
            await db.SaveChangesAsync(cancellationToken);
            return list;
        });
        return await SummaryAsync(userId, listId, cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid listId, CancellationToken cancellationToken)
    {
        var list = await Owned(userId, listId).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("List", listId);
        db.UserLists.Remove(list); // items cascade
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.DiscardChanges(); // a parallel delete got there first: the list is gone either way
        }
    }

    public async Task<UserListItemChangeDto> AddItemAsync(Guid userId, Guid listId, Guid mediaId, CancellationToken cancellationToken)
    {
        await EnsureOwnedAsync(userId, listId, cancellationToken);
        if (!await db.Media.AnyAsync(m => m.Id == mediaId && !m.IsAdult, cancellationToken))
            throw new NotFoundException("Media", mediaId);

        // Count and insert behind the list's row lock: parallel adds cannot all see "499" and pass the limit together.
        return await listWriteGate.RunLockedAsync(userId, listId, async list =>
        {
            if (list is null) throw new NotFoundException("List", listId); // deleted meanwhile
            var items = db.UserListItems.Where(i => i.ListId == listId);
            if (!await items.AnyAsync(i => i.MediaId == mediaId, cancellationToken)) // already there: unchanged (even when full)
            {
                var count = await items.CountAsync(cancellationToken);
                db.UserListItems.Add(list.NewItem(mediaId, count, timeProvider.GetUtcNow().UtcDateTime));
                await db.SaveChangesAsync(cancellationToken);
            }
            return await ChangeAsync(list, mediaId, cancellationToken);
        }, cancellationToken);
    }

    public async Task<UserListItemChangeDto> RemoveItemAsync(Guid userId, Guid listId, Guid mediaId, CancellationToken cancellationToken)
    {
        await EnsureOwnedAsync(userId, listId, cancellationToken);
        return await WithRetryAsync(async () =>
        {
            var list = await Owned(userId, listId).FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("List", listId);
            var item = await db.UserListItems.FirstOrDefaultAsync(i => i.ListId == listId && i.MediaId == mediaId, cancellationToken);
            if (item is not null)
            {
                db.UserListItems.Remove(item);
                list.Touch(timeProvider.GetUtcNow().UtcDateTime);
                await db.SaveChangesAsync(cancellationToken);
            }
            return await ChangeAsync(list, mediaId, cancellationToken);
        });
    }

    private IQueryable<UserList> Owned(Guid userId, Guid listId) => db.UserLists.Where(l => l.Id == listId && l.UserId == userId);

    private async Task EnsureOwnedAsync(Guid userId, Guid listId, CancellationToken cancellationToken)
    {
        if (!await Owned(userId, listId).AnyAsync(cancellationToken)) throw new NotFoundException("List", listId);
    }

    private async Task<UserListItemChangeDto> ChangeAsync(UserList list, Guid mediaId, CancellationToken cancellationToken)
    {
        var items = db.UserListItems.Where(i => i.ListId == list.Id);
        return new UserListItemChangeDto(
            list.Id, mediaId, await items.AnyAsync(i => i.MediaId == mediaId, cancellationToken), await items.CountAsync(cancellationToken), list.UpdatedAtUtc);
    }

    /// <summary>A removal racing another write to the same entry → re-read and apply again.</summary>
    private async Task<T> WithRetryAsync<T>(Func<Task<T>> work)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await work();
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                db.DiscardChanges();
            }
        }
    }

    private async Task<UserListSummaryDto> SummaryAsync(Guid userId, Guid listId, CancellationToken cancellationToken) =>
        (await SummariesAsync(Owned(userId, listId).AsNoTracking(), null, cancellationToken)).Single();

    private async Task<List<UserListSummaryDto>> SummariesAsync(IQueryable<UserList> lists, Guid? mediaId, CancellationToken cancellationToken)
    {
        var rows = await lists
            .Select(l => new
            {
                l.Id,
                l.Name,
                l.Description,
                l.CreatedAtUtc,
                l.UpdatedAtUtc,
                l.IsPublic,
                Count = l.Items.Count(),
                Posters = l.Items.Where(i => i.Media.PosterPath != null).OrderBy(i => i.Position).Take(PreviewCount).Select(i => i.Media.PosterPath!).ToList(),
                Contains = mediaId != null && l.Items.Any(i => i.MediaId == mediaId),
            })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new UserListSummaryDto(
                r.Id, r.Name, r.Description, r.Count,
                r.Posters.Select(p => artwork.Poster(p, ArtworkSize.Small)).OfType<string>().ToList(),
                r.CreatedAtUtc, r.UpdatedAtUtc, mediaId is null ? null : r.Contains, r.IsPublic))
            .ToList();
    }
}
