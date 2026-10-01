using CineMatch.Domain.Common;

namespace CineMatch.Domain.Reviews;

public enum ReportReason
{
    Spam = 1,
    Abuse = 2,
    /// <summary>A spoiler that is not marked as one.</summary>
    Spoiler = 3,
    Other = 4,
}

/// <summary>
/// A member's report of someone else's review. Reports never change a review by themselves: they wait in the table for
/// moderation (there is no admin tooling yet). One report per reporter and review.
/// </summary>
public sealed class ReviewReport : Entity
{
    public const int MaxNoteLength = 300;

    private ReviewReport() { }

    public Guid ReviewId { get; private set; }
    public Guid ReporterId { get; private set; }
    public ReportReason Reason { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static ReviewReport File(Guid reviewId, Guid reviewAuthorId, Guid reporterId, ReportReason reason, string? note, DateTime nowUtc)
    {
        if (reporterId == reviewAuthorId) throw new DomainException("You cannot report your own review.");
        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed?.Length > MaxNoteLength) throw new DomainException($"A report note holds at most {MaxNoteLength} characters.");
        return new ReviewReport { ReviewId = reviewId, ReporterId = reporterId, Reason = reason, Note = trimmed, CreatedAtUtc = nowUtc };
    }
}
