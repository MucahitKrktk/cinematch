using CineMatch.Domain.Common;
using CineMatch.Domain.Reviews;

namespace CineMatch.Domain.Social;

/// <summary>
/// A member's report of another member: an offensive name, harassment, or a shared list (then <see cref="ListId"/> says
/// which). One open report per reporter and member.
/// </summary>
public sealed class MemberReport : Entity
{
    private MemberReport() { }

    public Guid ReportedUserId { get; private set; }
    public Guid ReporterId { get; private set; }
    /// <summary>The shared list the report was filed from, when there was one.</summary>
    public Guid? ListId { get; private set; }
    public ReportReason Reason { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    /// <summary>Set when a moderator has dealt with it.</summary>
    public DateTime? ResolvedAtUtc { get; private set; }

    public static MemberReport File(Guid reportedUserId, Guid reporterId, Guid? listId, ReportReason reason, string? note, DateTime nowUtc)
    {
        if (reportedUserId == reporterId) throw new DomainException("You cannot report yourself.");
        return new MemberReport
        {
            ReportedUserId = reportedUserId, ReporterId = reporterId, ListId = listId, Reason = reason,
            Note = ReviewReport.CleanNote(note), CreatedAtUtc = nowUtc,
        };
    }

    public void Resolve(DateTime nowUtc) => ResolvedAtUtc ??= nowUtc;
}
