using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Taste;
using CineMatch.Domain.Common;
using CineMatch.Domain.Social;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Social;

public interface ISocialService
{
    Task<UserPageDto> SearchAsync(Guid viewerId, UserSearchQuery query, CancellationToken cancellationToken);
    Task<FollowingPageDto> FollowingAsync(Guid viewerId, FollowingQuery query, CancellationToken cancellationToken);
    Task<PublicProfileDto> ProfileAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Idempotent: following someone already followed changes nothing (also under a race).</summary>
    Task<FollowStateDto> FollowAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Idempotent: unfollowing someone not followed changes nothing.</summary>
    Task<FollowStateDto> UnfollowAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// Follows and public profiles. Members only (the API requires a session). People are found by display name only; a
/// profile shows a small, deliberately shareable projection of Film DNA and never private data.
/// </summary>
public sealed class SocialService(
    IAppDbContext db,
    ITasteSignalReader signals,
    TimeProvider timeProvider,
    IValidator<UserSearchQuery> searchValidator,
    IValidator<FollowingQuery> followingValidator) : ISocialService
{
    public const int PublicTopGenres = 5;
    /// <summary>Each failed insert means another request committed in between, so this bounds by concurrency.</summary>
    private const int MaxAttempts = 8;

    public async Task<UserPageDto> SearchAsync(Guid viewerId, UserSearchQuery query, CancellationToken cancellationToken)
    {
        await searchValidator.ValidateAndThrowAsync(query, cancellationToken);
        var normalized = SearchText.Normalize(query.Q);
        var terms = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var matches = db.Users.AsNoTracking().Where(u => u.Id != viewerId);
        foreach (var term in terms) matches = matches.Where(u => u.SearchText.Contains(term));

        var total = await matches.CountAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;
        var items = await Cards(
                matches
                    .OrderByDescending(u => u.SearchText == normalized)
                    .ThenByDescending(u => u.SearchText.StartsWith(normalized))
                    .ThenByDescending(u => db.UserFollows.Count(f => f.FolloweeId == u.Id))
                    .ThenBy(u => u.DisplayName).ThenBy(u => u.Id),
                viewerId)
            .Skip(skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return new UserPageDto(items, query.Page, query.PageSize, total, skip + items.Count < total);
    }

    public async Task<FollowingPageDto> FollowingAsync(Guid viewerId, FollowingQuery query, CancellationToken cancellationToken)
    {
        await followingValidator.ValidateAndThrowAsync(query, cancellationToken);
        var followed = db.UserFollows.AsNoTracking().Where(f => f.FollowerId == viewerId);
        var followingCount = await followed.CountAsync(cancellationToken);
        var followerCount = await db.UserFollows.CountAsync(f => f.FolloweeId == viewerId, cancellationToken);

        var skip = (query.Page - 1) * query.PageSize;
        // Most recently followed first.
        var items = await Cards(
                db.Users.AsNoTracking()
                    .Join(followed, u => u.Id, f => f.FolloweeId, (u, f) => new { User = u, f.CreatedAtUtc })
                    .OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.User.Id)
                    .Select(x => x.User),
                viewerId)
            .Skip(skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return new FollowingPageDto(items, query.Page, query.PageSize, followingCount, skip + items.Count < followingCount, followerCount, followingCount);
    }

    public async Task<PublicProfileDto> ProfileAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken)
    {
        var card = await Cards(db.Users.AsNoTracking().Where(u => u.Id == userId), viewerId).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("User", userId);
        var followingCount = await db.UserFollows.CountAsync(f => f.FollowerId == userId, cancellationToken);

        var dna = FilmDna.Calculate(await signals.ReadAsync(userId, cancellationToken));
        var taste = dna.Stage == TasteStage.Starting
            ? null
            : new PublicTasteDto(
                dna.Stage,
                dna.TopGenres.Take(PublicTopGenres).Select(g => new PublicGenreDto(g.Slug, g.Name, Math.Round(g.Share, 3))).ToList(),
                dna.Types is { Movie: > 0 } or { TvShow: > 0 } ? dna.Types : null, // no net lean either way: say nothing
                dna.Eras?.Where(e => e.Share > 0).MaxBy(e => e.Share)?.Key);

        return new PublicProfileDto(card.Id, card.DisplayName, card.FollowerCount, followingCount, card.IsFollowing, userId == viewerId, taste);
    }

    public async Task<FollowStateDto> FollowAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken)
    {
        if (userId == viewerId) throw new DomainException("You cannot follow yourself.");
        await EnsureUserAsync(userId, cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            if (await IsFollowingAsync(viewerId, userId, cancellationToken)) break;
            db.UserFollows.Add(UserFollow.Create(viewerId, userId, timeProvider.GetUtcNow().UtcDateTime));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                break; // created; a later parallel unfollow is a later request, not a reason to insert again
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                // A parallel request (double tap, second tab) got there first. Look again: usually the follow now
                // exists (done); if a parallel unfollow removed it meanwhile, following again is still what was asked.
                db.DiscardChanges();
            }
        }
        return await StateAsync(viewerId, userId, cancellationToken);
    }

    public async Task<FollowStateDto> UnfollowAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureUserAsync(userId, cancellationToken);
        var follow = await db.UserFollows.FirstOrDefaultAsync(f => f.FollowerId == viewerId && f.FolloweeId == userId, cancellationToken);
        if (follow is not null)
        {
            db.UserFollows.Remove(follow);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.DiscardChanges(); // already removed by a parallel request
            }
        }
        return await StateAsync(viewerId, userId, cancellationToken);
    }

    private IQueryable<UserCardDto> Cards(IQueryable<Domain.Users.User> users, Guid viewerId) =>
        users.Select(u => new UserCardDto(
            u.Id,
            u.DisplayName,
            db.UserFollows.Count(f => f.FolloweeId == u.Id),
            db.UserFollows.Any(f => f.FollowerId == viewerId && f.FolloweeId == u.Id)));

    private Task<bool> IsFollowingAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken) =>
        db.UserFollows.AnyAsync(f => f.FollowerId == viewerId && f.FolloweeId == userId, cancellationToken);

    private async Task EnsureUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId, cancellationToken)) throw new NotFoundException("User", userId);
    }

    private async Task<FollowStateDto> StateAsync(Guid viewerId, Guid userId, CancellationToken cancellationToken) =>
        new(userId, await IsFollowingAsync(viewerId, userId, cancellationToken),
            await db.UserFollows.CountAsync(f => f.FolloweeId == userId, cancellationToken));
}
