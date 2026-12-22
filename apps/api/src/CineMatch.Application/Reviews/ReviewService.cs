using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Common.Exceptions;
using CineMatch.Application.Moderation;
using CineMatch.Application.Social;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Reviews;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineMatch.Application.Reviews;

public interface IReviewService
{
    /// <summary>Creates or replaces the caller's one review of the title (a second call edits it).</summary>
    Task<ReviewDto> SaveAsync(Guid userId, Guid mediaId, SaveReviewRequest request, CancellationToken cancellationToken);

    /// <summary>Removes the caller's own review of the title; nothing to remove is not an error.</summary>
    Task DeleteAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken);

    Task<ReviewPageDto> ListAsync(Guid mediaId, Guid? viewerId, ReviewListQuery query, CancellationToken cancellationToken);

    Task<CommunityDto> CommunityAsync(Guid mediaId, Guid? viewerId, CancellationToken cancellationToken);

    Task<MyReviewPageDto> MineAsync(Guid userId, MyReviewsQuery query, CancellationToken cancellationToken);

    /// <summary>Files a report on someone else's review. Reporting it again is accepted and changes nothing.</summary>
    Task ReportAsync(Guid userId, Guid reviewId, ReportReviewRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Ownership is structural: a member writes and deletes "their review of title X" — the route carries the title, never a
/// review id — so there is no way to name someone else's review in a write. Only reporting takes a review id, and it
/// refuses the author's own review.
/// </summary>
public sealed class ReviewService(
    IAppDbContext db,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider,
    IValidator<SaveReviewRequest> saveValidator,
    IValidator<ReportReviewRequest> reportValidator,
    IValidator<ReviewListQuery> listValidator,
    IValidator<MyReviewsQuery> mineValidator,
    IModeratorAlerts moderatorAlerts,
    ILogger<ReviewService> logger) : IReviewService
{
    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<ReviewDto> SaveAsync(Guid userId, Guid mediaId, SaveReviewRequest request, CancellationToken cancellationToken)
    {
        await saveValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureMediaAsync(mediaId, cancellationToken);

        var review = await db.Reviews.FirstOrDefaultAsync(r => r.UserId == userId && r.MediaId == mediaId, cancellationToken);
        var previousBody = review?.Body;
        if (review is null)
        {
            review = Review.Write(userId, mediaId, request.Body, request.ContainsSpoilers);
            db.Reviews.Add(review);
        }
        else review.Edit(request.Body, request.ContainsSpoilers);

        // Only new words are judged again, so a guess the author has overruled does not come back with the same text.
        if (request.NotSpoiler || request.ContainsSpoilers) review.SuspectSpoiler(false);
        else if (review.Body != previousBody) review.SuspectSpoiler(SpoilerDetector.Check(review.Body, await NamesAsync(mediaId, cancellationToken)).IsSuspected);

        // A concurrent first write for the same title hits the (user, media) unique index and surfaces as a 409.
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} saved a review of {MediaId}", userId, mediaId);
        return (await Query(mediaId, userId).Where(r => r.Id == review.Id).FirstAsync(cancellationToken)).ToDto();
    }

    public async Task DeleteAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken)
    {
        await EnsureMediaAsync(mediaId, cancellationToken);
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.UserId == userId && r.MediaId == mediaId, cancellationToken);
        if (review is null) return;

        db.Reviews.Remove(review); // its reports go with it (cascade)
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted their review of {MediaId}", userId, mediaId);
    }

    public async Task<ReviewPageDto> ListAsync(Guid mediaId, Guid? viewerId, ReviewListQuery query, CancellationToken cancellationToken)
    {
        await listValidator.ValidateAndThrowAsync(query, cancellationToken);
        await EnsureMediaAsync(mediaId, cancellationToken);

        var total = await db.VisibleReviews(viewerId).CountAsync(r => r.MediaId == mediaId, cancellationToken);
        var rows = await Query(mediaId, viewerId)
            .OrderByDescending(r => r.CreatedAtUtc).ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return new ReviewPageDto(rows.Select(r => r.ToDto()).ToList(), query.Page, query.PageSize, total, query.Page * query.PageSize < total);
    }

    public async Task<CommunityDto> CommunityAsync(Guid mediaId, Guid? viewerId, CancellationToken cancellationToken)
    {
        await EnsureMediaAsync(mediaId, cancellationToken);

        var counts = await db.UserMediaInteractions.AsNoTracking()
            .Where(i => i.MediaId == mediaId && i.Rating != null)
            .GroupBy(i => i.Rating!.Value)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var distribution = new int[10];
        foreach (var c in counts) distribution[c.Rating - 1] = c.Count;
        var ratingCount = distribution.Sum();
        double? average = ratingCount == 0 ? null : Math.Round(counts.Sum(c => (double)c.Rating * c.Count) / ratingCount, 1);

        var reviewCount = await db.VisibleReviews(viewerId).CountAsync(r => r.MediaId == mediaId, cancellationToken);
        ReviewDto? mine = null;
        if (viewerId is { } viewer)
            mine = (await Query(mediaId, viewer).Where(r => r.AuthorId == viewer).FirstOrDefaultAsync(cancellationToken))?.ToDto();

        return new CommunityDto(ratingCount, average, distribution, reviewCount, mine);
    }

    public async Task<MyReviewPageDto> MineAsync(Guid userId, MyReviewsQuery query, CancellationToken cancellationToken)
    {
        await mineValidator.ValidateAndThrowAsync(query, cancellationToken);

        var total = await db.Reviews.AsNoTracking().CountAsync(r => r.UserId == userId, cancellationToken);
        var rows = await (
            from r in db.Reviews.AsNoTracking()
            where r.UserId == userId
            join m in db.Media on r.MediaId equals m.Id
            join i in db.UserMediaInteractions on new { r.UserId, r.MediaId } equals new { i.UserId, i.MediaId } into own
            from i in own.DefaultIfEmpty()
            orderby r.UpdatedAtUtc descending, r.Id
            select new { r.Id, r.HiddenAtUtc, r.MediaId, m.Title, m.Type, Year = m.ReleaseYear, m.PosterPath, r.Body, r.ContainsSpoilers, Rating = (int?)i.Rating, r.CreatedAtUtc, r.UpdatedAtUtc })
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new MyReviewDto(
            r.Id, r.MediaId, r.Title, r.Type, r.Year, artwork.Poster(r.PosterPath, ArtworkSize.Small), r.Body, r.ContainsSpoilers, r.Rating,
            r.CreatedAtUtc, r.UpdatedAtUtc, ReviewRow.WasEdited(r.CreatedAtUtc, r.UpdatedAtUtc), r.HiddenAtUtc != null)).ToList();
        return new MyReviewPageDto(items, query.Page, query.PageSize, total, query.Page * query.PageSize < total);
    }

    public async Task ReportAsync(Guid userId, Guid reviewId, ReportReviewRequest request, CancellationToken cancellationToken)
    {
        await reportValidator.ValidateAndThrowAsync(request, cancellationToken);

        var review = await db.VisibleReviews(userId).Where(r => r.Id == reviewId).Select(r => new { r.Id, r.UserId }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Review", reviewId);
        var report = ReviewReport.File(review.Id, review.UserId, userId, request.Reason, request.Note, UtcNow);

        if (await db.ReviewReports.AnyAsync(r => r.ReviewId == reviewId && r.ReporterId == userId, cancellationToken)) return;
        db.ReviewReports.Add(report);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await moderatorAlerts.ReportFiledAsync(cancellationToken);
            logger.LogInformation("User {UserId} reported review {ReviewId} ({Reason})", userId, reviewId, request.Reason);
        }
        catch (DbUpdateException)
        {
            // The same member reported it in another tab at the same moment: it is on file either way.
            db.DiscardChanges();
        }
    }

    /// <summary>Cast and character names of the title, for <see cref="SpoilerDetector"/>.</summary>
    private async Task<IReadOnlyCollection<string>> NamesAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        var credits = await db.Media.AsNoTracking()
            .Where(m => m.Id == mediaId)
            .SelectMany(m => m.Credits)
            .Where(c => c.Role == CreditRole.Cast)
            .Select(c => new { c.Person.Name, c.Character })
            .ToListAsync(cancellationToken);
        return credits.SelectMany(c => new[] { c.Name, c.Character }).OfType<string>().ToList();
    }

    private async Task EnsureMediaAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        if (!await db.Media.AnyAsync(m => m.Id == mediaId && !m.IsAdult, cancellationToken))
            throw new NotFoundException("Media", mediaId);
    }

    /// <summary>Reviews of one title with the author's public name, their rating, and the viewer's own relation to each.</summary>
    private IQueryable<ReviewRow> Query(Guid mediaId, Guid? viewerId) =>
        from r in db.VisibleReviews(viewerId)
        where r.MediaId == mediaId
        join u in db.Users on r.UserId equals u.Id
        join i in db.UserMediaInteractions on new { r.UserId, r.MediaId } equals new { i.UserId, i.MediaId } into own
        from i in own.DefaultIfEmpty()
        select new ReviewRow
        {
            Id = r.Id,
            MediaId = r.MediaId,
            AuthorId = u.Id,
            AuthorName = u.DisplayName,
            Body = r.Body,
            ContainsSpoilers = r.ContainsSpoilers,
            SpoilerSuspected = r.AutoSpoiler,
            Rating = (int?)i.Rating,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
            IsMine = viewerId != null && u.Id == viewerId,
            IsHidden = r.HiddenAtUtc != null,
            ViewerReported = viewerId != null && db.ReviewReports.Any(x => x.ReviewId == r.Id && x.ReporterId == viewerId),
        };

    private sealed class ReviewRow
    {
        public Guid Id { get; init; }
        public Guid MediaId { get; init; }
        public Guid AuthorId { get; init; }
        public string AuthorName { get; init; } = "";
        public string Body { get; init; } = "";
        public bool ContainsSpoilers { get; init; }
        public bool SpoilerSuspected { get; init; }
        public int? Rating { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime UpdatedAtUtc { get; init; }
        public bool IsMine { get; init; }
        public bool IsHidden { get; init; }
        public bool ViewerReported { get; init; }

        /// <summary>The audit timestamps are set within the same save, so a few seconds apart still means "never edited".</summary>
        public static bool WasEdited(DateTime createdAtUtc, DateTime updatedAtUtc) => updatedAtUtc - createdAtUtc > TimeSpan.FromSeconds(2);

        public ReviewDto ToDto() => new(
            Id, MediaId, new ReviewAuthorDto(AuthorId, AuthorName), Body, ContainsSpoilers, Rating,
            CreatedAtUtc, UpdatedAtUtc, WasEdited(CreatedAtUtc, UpdatedAtUtc), IsMine, ViewerReported, IsHidden, SpoilerSuspected);
    }
}
