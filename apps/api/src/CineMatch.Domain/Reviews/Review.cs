using CineMatch.Domain.Common;

namespace CineMatch.Domain.Reviews;

public sealed class Review : Entity, IAuditable
{
    public const int MaxBodyLength = 5000;

    private Review() { }

    public Guid UserId { get; private set; }
    public Guid MediaId { get; private set; }
    public string Body { get; private set; } = null!;
    public bool ContainsSpoilers { get; private set; }
    /// <summary>Our own guess that an unmarked review gives the plot away; kept apart from the author's mark, who may overrule it.</summary>
    public bool AutoSpoiler { get; private set; }
    /// <summary>Set when a moderator removed it: only its author still sees it. Editing does not bring it back.</summary>
    public DateTime? HiddenAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public static Review Write(Guid userId, Guid mediaId, string body, bool containsSpoilers)
    {
        var review = new Review { UserId = userId, MediaId = mediaId };
        review.Edit(body, containsSpoilers);
        return review;
    }

    public void Edit(string body, bool containsSpoilers)
    {
        var trimmed = body.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxBodyLength)
            throw new DomainException($"Review body must be 1-{MaxBodyLength} characters.");
        Body = trimmed;
        ContainsSpoilers = containsSpoilers;
    }

    public void SuspectSpoiler(bool suspected) => AutoSpoiler = suspected && !ContainsSpoilers;

    public void Hide(DateTime nowUtc) => HiddenAtUtc ??= nowUtc;

    public void Restore() => HiddenAtUtc = null;
}
