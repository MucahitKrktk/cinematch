using CineMatch.Application.Catalog;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Reviews;

namespace CineMatch.Application.Reviews;

public sealed record SetRatingRequest(int Rating);

/// <param name="NotSpoiler">The author overrules our spoiler guess for this text.</param>
public sealed record SaveReviewRequest(string Body, bool ContainsSpoilers, bool NotSpoiler = false);

public sealed record ReportReviewRequest(ReportReason Reason, string? Note);

public sealed record ReviewListQuery(int Page = 1, int PageSize = 10);

public sealed record MyReviewsQuery(int Page = 1, int PageSize = 12);

/// <summary>What anyone may see of a review's author: the public name (and id, for the profile link). Never the e-mail.</summary>
public sealed record ReviewAuthorDto(Guid Id, string DisplayName);

/// <param name="Rating">The author's own 1–10 rating of the title, when they gave one.</param>
/// <param name="IsMine">The viewer wrote it (only ever true for a signed-in viewer).</param>
/// <param name="ViewerReported">The viewer has already reported it.</param>
/// <param name="IsHidden">A moderator removed it; only its author still gets it.</param>
/// <param name="SpoilerSuspected">Not marked by the author, but it reads like a spoiler: clients hide it the same way.</param>
public sealed record ReviewDto(
    Guid Id, Guid MediaId, ReviewAuthorDto Author, string Body, bool ContainsSpoilers, int? Rating,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, bool IsEdited, bool IsMine, bool ViewerReported, bool IsHidden = false, bool SpoilerSuspected = false);

public sealed record ReviewPageDto(IReadOnlyList<ReviewDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <param name="Average">Mean of the members' 1–10 ratings, one decimal; null without ratings.</param>
/// <param name="Distribution">Rating counts for 1…10 (index 0 = rating 1).</param>
/// <param name="Mine">The viewer's own review of this title, if any.</param>
public sealed record CommunityDto(int RatingCount, double? Average, IReadOnlyList<int> Distribution, int ReviewCount, ReviewDto? Mine);

public sealed record MyReviewDto(
    Guid Id, Guid MediaId, string Title, MediaType Type, int? Year, string? PosterSmallUrl, string Body, bool ContainsSpoilers, int? Rating,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, bool IsEdited, bool IsHidden = false);

public sealed record MyReviewPageDto(IReadOnlyList<MyReviewDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);
