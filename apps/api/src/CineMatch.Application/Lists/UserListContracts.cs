using CineMatch.Application.Catalog;
using CineMatch.Domain.Common;
using CineMatch.Domain.Lists;
using FluentValidation;

namespace CineMatch.Application.Lists;

/// <param name="IsPublic">Null leaves the visibility as it is (a new list starts private).</param>
public sealed record UserListRequest(string Name, string? Description, bool? IsPublic = null);

/// <param name="MediaId">When set, every list reports whether it contains this title (the "Listeye ekle" picker).</param>
public sealed record UserListsQuery(int Page = 1, int PageSize = 24, Guid? MediaId = null);

public sealed record UserListItemsQuery(int Page = 1, int PageSize = 48);

/// <param name="PreviewPosters">Small posters of the first titles (list order), for the card cover.</param>
/// <param name="ContainsMedia">Only when the query asked about a title.</param>
public sealed record UserListSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    int ItemCount,
    IReadOnlyList<string> PreviewPosters,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    bool? ContainsMedia,
    bool IsPublic = false);

public sealed record UserListPageDto(IReadOnlyList<UserListSummaryDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <param name="MatchPercent">The owner's personal match (same engine as every surface).</param>
public sealed record UserListItemDto(MediaSummaryDto Media, int? MatchPercent, DateTime AddedAtUtc);

public sealed record UserListDetailDto(
    UserListSummaryDto List, IReadOnlyList<UserListItemDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <summary>A list opened through its link: what the owner chose to share, and who they are (public name only).</summary>
/// <param name="IsOwner">The viewer owns it (clients offer editing instead of a read-only page).</param>
/// <param name="Items">Match percentages are the viewer's own, or null for a guest; never the owner's.</param>
public sealed record SharedListDto(
    UserListSummaryDto List, Guid OwnerId, string OwnerName, bool IsOwner,
    IReadOnlyList<UserListItemDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <summary>Result of an add/remove: the title's membership and the list's new size, so clients reconcile without a refetch.</summary>
public sealed record UserListItemChangeDto(Guid ListId, Guid MediaId, bool InList, int ItemCount, DateTime UpdatedAtUtc);

public sealed class UserListRequestValidator : AbstractValidator<UserListRequest>
{
    public UserListRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name is required.")
            .Must(n => n is null || n.Trim().Length <= UserList.MaxNameLength).WithMessage($"Name must be at most {UserList.MaxNameLength} characters.")
            .Must(ContentFilter.IsAllowed).WithMessage(ContentFilter.Message);
        RuleFor(x => x.Description).Must(d => d is null || d.Trim().Length <= UserList.MaxDescriptionLength)
            .WithMessage($"Description must be at most {UserList.MaxDescriptionLength} characters.")
            .Must(ContentFilter.IsAllowed).WithMessage(ContentFilter.Message);
    }
}

public sealed class UserListsQueryValidator : AbstractValidator<UserListsQuery>
{
    public UserListsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100);
        // The picker shows every list in one request (a user has at most MaxListsPerUser).
        RuleFor(x => x.PageSize).InclusiveBetween(1, UserListService.MaxListsPerUser);
    }
}

public sealed class UserListItemsQueryValidator : AbstractValidator<UserListItemsQuery>
{
    public UserListItemsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, UserList.MaxItems);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 60);
    }
}
