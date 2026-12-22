using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Reviews;
using CineMatch.Domain.Catalog;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Social;

public sealed record FeedQuery(int Page = 1, int PageSize = 20);

/// <summary>The title a feed entry or notification is about: enough for a row and a link.</summary>
public sealed record ActivityMediaDto(Guid Id, string Title, MediaType Type, int? Year, string? PosterSmallUrl);

/// <summary>
/// Something a followed member shared: a review, with the rating they gave. Reviews are already public on the title's
/// page; watch history, likes and lists never appear here.
/// </summary>
/// <param name="Body">The whole review up to <see cref="ActivityService.MaxBodyLength"/> characters; clients hide it behind a tap when it has spoilers.</param>
public sealed record FeedItemDto(
    Guid ReviewId, ReviewAuthorDto Author, ActivityMediaDto Media, string Body, bool BodyTruncated, bool ContainsSpoilers, int? Rating, DateTime CreatedAtUtc);

public sealed record FeedPageDto(IReadOnlyList<FeedItemDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

public enum NotificationKind
{
    /// <summary>Someone started following the member.</summary>
    NewFollower = 1,
    /// <summary>Someone the member follows reviewed a title.</summary>
    FolloweeReview = 2,
}

/// <param name="Media">Only for <see cref="NotificationKind.FolloweeReview"/>.</param>
public sealed record NotificationDto(NotificationKind Kind, ReviewAuthorDto Actor, ActivityMediaDto? Media, DateTime OccurredAtUtc, bool IsUnread);

public sealed record NotificationsDto(IReadOnlyList<NotificationDto> Items, int UnreadCount);

public sealed record UnreadCountDto(int UnreadCount);

public sealed class FeedQueryValidator : AbstractValidator<FeedQuery>
{
    public FeedQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 200);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 40);
    }
}

public interface IActivityService
{
    Task<FeedPageDto> FeedAsync(Guid viewerId, FeedQuery query, CancellationToken cancellationToken);
    Task<NotificationsDto> NotificationsAsync(Guid viewerId, CancellationToken cancellationToken);
    Task<UnreadCountDto> UnreadCountAsync(Guid viewerId, CancellationToken cancellationToken);

    /// <summary>Everything up to now counts as read. Idempotent.</summary>
    Task MarkSeenAsync(Guid viewerId, CancellationToken cancellationToken);
}

/// <summary>
/// The feed and notifications are read models over what already exists (follows and reviews): nothing is fanned out or
/// stored per recipient, so an unfollow, a deleted review or a deleted account disappears from them at once. "Unread" is
/// anything newer than the member's last visit (<c>users.notifications_seen_at_utc</c>).
/// </summary>
public sealed class ActivityService(
    IAppDbContext db,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider,
    IValidator<FeedQuery> feedValidator) : IActivityService
{
    public const int MaxBodyLength = 600;
    public const int MaxNotifications = 30;
    /// <summary>The badge stops counting here ("99+").</summary>
    public const int MaxUnreadCount = 99;

    public async Task<FeedPageDto> FeedAsync(Guid viewerId, FeedQuery query, CancellationToken cancellationToken)
    {
        await feedValidator.ValidateAndThrowAsync(query, cancellationToken);
        var reviews = FolloweeReviews(viewerId);
        var total = await reviews.CountAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;

        var rows = await (
                from r in reviews
                join u in db.Users on r.UserId equals u.Id
                join m in db.Media on r.MediaId equals m.Id
                join i in db.UserMediaInteractions on new { r.UserId, r.MediaId } equals new { i.UserId, i.MediaId } into ratings
                from i in ratings.DefaultIfEmpty()
                orderby r.CreatedAtUtc descending, r.Id
                select new { r.Id, r.UserId, u.DisplayName, r.MediaId, m.Title, m.Type, Year = m.ReleaseYear, m.PosterPath, r.Body, ContainsSpoilers = r.ContainsSpoilers || r.AutoSpoiler, Rating = (int?)i.Rating, r.CreatedAtUtc })
            .Skip(skip).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new FeedItemDto(
                r.Id, new ReviewAuthorDto(r.UserId, r.DisplayName),
                new ActivityMediaDto(r.MediaId, r.Title, r.Type, r.Year, artwork.Poster(r.PosterPath, ArtworkSize.Small)),
                r.Body.Length > MaxBodyLength ? r.Body[..MaxBodyLength].TrimEnd() : r.Body, r.Body.Length > MaxBodyLength,
                r.ContainsSpoilers, r.Rating, r.CreatedAtUtc))
            .ToList();
        return new FeedPageDto(items, query.Page, query.PageSize, total, skip + items.Count < total);
    }

    public async Task<NotificationsDto> NotificationsAsync(Guid viewerId, CancellationToken cancellationToken)
    {
        var seenAt = await SeenAtAsync(viewerId, cancellationToken);

        var followers = await (
                from f in db.UserFollows.AsNoTracking()
                where f.FolloweeId == viewerId
                join u in db.VisibleUsers(viewerId) on f.FollowerId equals u.Id
                orderby f.CreatedAtUtc descending
                select new { u.Id, u.DisplayName, f.CreatedAtUtc })
            .Take(MaxNotifications)
            .ToListAsync(cancellationToken);

        var reviews = await (
                from r in FolloweeReviews(viewerId)
                join u in db.Users on r.UserId equals u.Id
                join m in db.Media on r.MediaId equals m.Id
                orderby r.CreatedAtUtc descending
                select new { r.UserId, u.DisplayName, r.MediaId, m.Title, m.Type, Year = m.ReleaseYear, m.PosterPath, r.CreatedAtUtc })
            .Take(MaxNotifications)
            .ToListAsync(cancellationToken);

        var items = followers
            .Select(f => new NotificationDto(NotificationKind.NewFollower, new ReviewAuthorDto(f.Id, f.DisplayName), null, f.CreatedAtUtc, IsUnread(f.CreatedAtUtc, seenAt)))
            .Concat(reviews.Select(r => new NotificationDto(
                NotificationKind.FolloweeReview, new ReviewAuthorDto(r.UserId, r.DisplayName),
                new ActivityMediaDto(r.MediaId, r.Title, r.Type, r.Year, artwork.Poster(r.PosterPath, ArtworkSize.Small)),
                r.CreatedAtUtc, IsUnread(r.CreatedAtUtc, seenAt))))
            .OrderByDescending(n => n.OccurredAtUtc)
            .Take(MaxNotifications)
            .ToList();
        return new NotificationsDto(items, await CountUnreadAsync(viewerId, seenAt, cancellationToken));
    }

    public async Task<UnreadCountDto> UnreadCountAsync(Guid viewerId, CancellationToken cancellationToken) =>
        new(await CountUnreadAsync(viewerId, await SeenAtAsync(viewerId, cancellationToken), cancellationToken));

    public async Task MarkSeenAsync(Guid viewerId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == viewerId, cancellationToken) ?? throw new NotFoundException("User", viewerId);
        user.MarkNotificationsSeen(timeProvider.GetUtcNow().UtcDateTime);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.DiscardChanges(); // another request changed the account at the same moment; the next visit marks again
        }
    }

    /// <summary>Reviews of non-adult titles by the members the viewer follows.</summary>
    private IQueryable<Domain.Reviews.Review> FolloweeReviews(Guid viewerId) =>
        db.VisibleReviews(viewerId).Where(r =>
            db.UserFollows.Any(f => f.FollowerId == viewerId && f.FolloweeId == r.UserId)
            && db.Media.Any(m => m.Id == r.MediaId && !m.IsAdult));

    private async Task<DateTime?> SeenAtAsync(Guid viewerId, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => u.Id == viewerId).Select(u => u.NotificationsSeenAtUtc).FirstOrDefaultAsync(cancellationToken);

    private static bool IsUnread(DateTime occurredAtUtc, DateTime? seenAt) => seenAt is null || occurredAtUtc > seenAt;

    private async Task<int> CountUnreadAsync(Guid viewerId, DateTime? seenAt, CancellationToken cancellationToken)
    {
        var visible = db.VisibleUsers(viewerId);
        var followers = db.UserFollows.Where(f => f.FolloweeId == viewerId && visible.Any(u => u.Id == f.FollowerId));
        var reviews = FolloweeReviews(viewerId);
        if (seenAt is { } since)
        {
            followers = followers.Where(f => f.CreatedAtUtc > since);
            reviews = reviews.Where(r => r.CreatedAtUtc > since);
        }

        // Each side is capped in the database: the badge never needs more than "99+".
        var count = await followers.Take(MaxUnreadCount).CountAsync(cancellationToken) + await reviews.Take(MaxUnreadCount).CountAsync(cancellationToken);
        return Math.Min(count, MaxUnreadCount);
    }
}
