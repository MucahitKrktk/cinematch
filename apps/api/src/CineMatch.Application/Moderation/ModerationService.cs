using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Account;
using CineMatch.Application.Common.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Moderation;

public interface IModerationService
{
    Task<ModerationQueueDto> QueueAsync(Guid moderatorId, ModerationView view, CancellationToken cancellationToken);
    Task ReviewAsync(Guid moderatorId, Guid reviewId, ModerationRequest request, CancellationToken cancellationToken);
    Task MemberAsync(Guid moderatorId, Guid memberId, ModerationRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// The moderation queue. Every call checks the database for the moderator flag (not the access token), so taking the
/// flag away works at once. Actions are idempotent: two moderators handling the same item end up in the same state.
/// </summary>
public sealed class ModerationService(
    IAppDbContext db,
    TimeProvider timeProvider,
    IValidator<ModerationRequest> validator,
    ILogger<ModerationService> logger) : IModerationService
{
    public const int MaxItems = 50;

    public async Task<ModerationQueueDto> QueueAsync(Guid moderatorId, ModerationView view, CancellationToken cancellationToken)
    {
        await EnsureModeratorAsync(moderatorId, cancellationToken);
        var open = view != ModerationView.Removed;

        // Which reviews and members, with the time that orders them.
        var reviewKeys = open
            ? await db.ReviewReports.Where(r => r.ResolvedAtUtc == null).GroupBy(r => r.ReviewId)
                .Select(g => new Key { Id = g.Key, At = g.Min(r => r.CreatedAtUtc) }).OrderBy(k => k.At).Take(MaxItems + 1).ToListAsync(cancellationToken)
            : await db.Reviews.Where(r => r.HiddenAtUtc != null)
                .Select(r => new Key { Id = r.Id, At = r.HiddenAtUtc!.Value }).OrderByDescending(k => k.At).Take(MaxItems + 1).ToListAsync(cancellationToken);
        var memberKeys = open
            ? await db.MemberReports.Where(r => r.ResolvedAtUtc == null).GroupBy(r => r.ReportedUserId)
                .Select(g => new Key { Id = g.Key, At = g.Min(r => r.CreatedAtUtc) }).OrderBy(k => k.At).Take(MaxItems + 1).ToListAsync(cancellationToken)
            : await db.Users.Where(u => u.SuspendedAtUtc != null)
                .Select(u => new Key { Id = u.Id, At = u.SuspendedAtUtc!.Value }).OrderByDescending(k => k.At).Take(MaxItems + 1).ToListAsync(cancellationToken);

        var all = reviewKeys.Select(k => (Target: ModerationTarget.Review, Key: k)).Concat(memberKeys.Select(k => (Target: ModerationTarget.Member, Key: k)));
        var ordered = (open ? all.OrderBy(x => x.Key.At) : all.OrderByDescending(x => x.Key.At)).ToList();
        var page = ordered.Take(MaxItems).ToList();
        var reviewIds = page.Where(x => x.Target == ModerationTarget.Review).Select(x => x.Key.Id).ToList();
        var memberIds = page.Where(x => x.Target == ModerationTarget.Member).Select(x => x.Key.Id).ToList();

        var reviews = await (
            from r in db.Reviews.AsNoTracking()
            where reviewIds.Contains(r.Id)
            join u in db.Users on r.UserId equals u.Id
            join m in db.Media on r.MediaId equals m.Id
            select new { r.Id, r.UserId, u.DisplayName, Suspended = u.SuspendedAtUtc != null, Title = m.LocalizedTitle ?? m.Title, r.Body, Hidden = r.HiddenAtUtc != null })
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        var members = await db.Users.AsNoTracking().Where(u => memberIds.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, Suspended = u.SuspendedAtUtc != null }).ToDictionaryAsync(u => u.Id, cancellationToken);

        // The open view shows open reports; the other shows them all, since those are why the content was removed.
        var reviewReports = (await db.ReviewReports.AsNoTracking()
                .Where(r => reviewIds.Contains(r.ReviewId) && (!open || r.ResolvedAtUtc == null)).OrderBy(r => r.CreatedAtUtc).ToListAsync(cancellationToken))
            .ToLookup(r => r.ReviewId, r => new ModerationReportDto(r.Reason, r.Note, r.CreatedAtUtc, null, null));
        var memberReports = (await (
                from r in db.MemberReports.AsNoTracking()
                where memberIds.Contains(r.ReportedUserId) && (!open || r.ResolvedAtUtc == null)
                join l in db.UserLists on r.ListId equals l.Id into lists
                from l in lists.DefaultIfEmpty()
                orderby r.CreatedAtUtc
                select new { r.ReportedUserId, r.Reason, r.Note, r.CreatedAtUtc, ListName = (string?)l.Name, ListDescription = l.Description }).ToListAsync(cancellationToken))
            .ToLookup(r => r.ReportedUserId, r => new ModerationReportDto(r.Reason, r.Note, r.CreatedAtUtc, r.ListName, r.ListDescription));

        var items = new List<ModerationItemDto>(page.Count);
        foreach (var (target, key) in page)
        {
            if (target == ModerationTarget.Review && reviews.TryGetValue(key.Id, out var review))
                items.Add(new ModerationItemDto(target, review.Id, review.UserId, review.DisplayName, review.Suspended, review.Title, review.Body, review.Hidden, reviewReports[review.Id].ToList()));
            else if (target == ModerationTarget.Member && members.TryGetValue(key.Id, out var member))
                items.Add(new ModerationItemDto(target, member.Id, member.Id, member.DisplayName, member.Suspended, null, null, member.Suspended, memberReports[member.Id].ToList()));
        }
        return new ModerationQueueDto(items, ordered.Count > MaxItems);
    }

    public async Task ReviewAsync(Guid moderatorId, Guid reviewId, ModerationRequest request, CancellationToken cancellationToken)
    {
        await EnsureModeratorAsync(moderatorId, cancellationToken);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken) ?? throw new NotFoundException("Review", reviewId);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (request.Action == ModerationAction.Remove) review.Hide(now);
        if (request.Action == ModerationAction.Restore) review.Restore();
        foreach (var report in await db.ReviewReports.Where(r => r.ReviewId == reviewId && r.ResolvedAtUtc == null).ToListAsync(cancellationToken))
            report.Resolve(now);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Moderator {ModeratorId}: {Action} review {ReviewId}", moderatorId, request.Action, reviewId);
    }

    public async Task MemberAsync(Guid moderatorId, Guid memberId, ModerationRequest request, CancellationToken cancellationToken)
    {
        await EnsureModeratorAsync(moderatorId, cancellationToken);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var member = await db.Users.FirstOrDefaultAsync(u => u.Id == memberId, cancellationToken) ?? throw new NotFoundException("User", memberId);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (request.Action == ModerationAction.Restore) member.Reinstate();
        if (request.Action == ModerationAction.Remove)
        {
            member.Suspend(now);
            await AccountSessions.EndAsync(db, memberId, null, cancellationToken);
            // Nothing they wrote is visible any more, so reports about their reviews are settled too.
            var aboutReviews = await db.ReviewReports
                .Where(r => r.ResolvedAtUtc == null && db.Reviews.Any(v => v.Id == r.ReviewId && v.UserId == memberId)).ToListAsync(cancellationToken);
            foreach (var report in aboutReviews) report.Resolve(now);
        }
        foreach (var report in await db.MemberReports.Where(r => r.ReportedUserId == memberId && r.ResolvedAtUtc == null).ToListAsync(cancellationToken))
            report.Resolve(now);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Moderator {ModeratorId}: {Action} member {MemberId}", moderatorId, request.Action, memberId);
    }

    private async Task EnsureModeratorAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsModerator && u.SuspendedAtUtc == null, cancellationToken))
            throw new ForbiddenException("Moderators only.");
    }

    /// <summary>Property initializers, not a constructor: EF orders by <see cref="At"/> in the database.</summary>
    private sealed class Key
    {
        public Guid Id { get; init; }
        public DateTime At { get; init; }
    }
}
