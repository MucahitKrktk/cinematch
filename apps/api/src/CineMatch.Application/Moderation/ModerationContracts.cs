using CineMatch.Domain.Reviews;
using FluentValidation;

namespace CineMatch.Application.Moderation;

public enum ModerationView
{
    /// <summary>Reports nobody has dealt with yet.</summary>
    Open = 1,
    /// <summary>What moderators removed (hidden reviews, suspended members), so a mistake can be undone.</summary>
    Removed = 2,
}

public enum ModerationTarget { Review = 1, Member = 2 }

public enum ModerationAction
{
    /// <summary>Hide the review, or suspend the member. Closes the open reports.</summary>
    Remove = 1,
    /// <summary>Nothing wrong: close the open reports and leave the content as it is.</summary>
    Dismiss = 2,
    /// <summary>Undo an earlier removal.</summary>
    Restore = 3,
}

public sealed record ModerationRequest(ModerationAction Action);

/// <summary>A report as a moderator sees it. Who filed it is deliberately left out.</summary>
/// <param name="ListName">The shared list a member was reported from, if any (with its description).</param>
public sealed record ModerationReportDto(ReportReason Reason, string? Note, DateTime CreatedAtUtc, string? ListName, string? ListDescription);

/// <param name="Id">The review's id, or the member's for <see cref="ModerationTarget.Member"/>.</param>
/// <param name="MediaTitle">Reviews only: the title it is about, and the review text.</param>
public sealed record ModerationItemDto(
    ModerationTarget Target, Guid Id, Guid MemberId, string MemberName, bool MemberSuspended,
    string? MediaTitle, string? Body, bool IsRemoved, IReadOnlyList<ModerationReportDto> Reports);

/// <param name="Items">Oldest first in the open view, most recently removed first otherwise; at most <see cref="ModerationService.MaxItems"/>.</param>
/// <param name="HasMore">There is more than fits; it appears once these are dealt with.</param>
public sealed record ModerationQueueDto(IReadOnlyList<ModerationItemDto> Items, bool HasMore);

public sealed class ModerationRequestValidator : AbstractValidator<ModerationRequest>
{
    public ModerationRequestValidator() => RuleFor(x => x.Action).IsInEnum();
}
