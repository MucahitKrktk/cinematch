using CineMatch.Application.Catalog;
using CineMatch.Domain.Lists;
using FluentValidation;

namespace CineMatch.Application.Lists;

public sealed record UserListRequest(string Name, string? Description);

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
    bool? ContainsMedia);

public sealed record UserListPageDto(IReadOnlyList<UserListSummaryDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <param name="MatchPercent">The owner's personal match (same engine as every surface).</param>
public sealed record UserListItemDto(MediaSummaryDto Media, int? MatchPercent, DateTime AddedAtUtc);

public sealed record UserListDetailDto(
    UserListSummaryDto List, IReadOnlyList<UserListItemDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <summary>Result of an add/remove: the title's membership and the list's new size, so clients reconcile without a refetch.</summary>
public sealed record UserListItemChangeDto(Guid ListId, Guid MediaId, bool InList, int ItemCount, DateTime UpdatedAtUtc);

public sealed class UserListRequestValidator : AbstractValidator<UserListRequest>
{
    public UserListRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name is required.")
            .Must(n => n is null || n.Trim().Length <= UserList.MaxNameLength).WithMessage($"Name must be at most {UserList.MaxNameLength} characters.");
        RuleFor(x => x.Description).Must(d => d is null || d.Trim().Length <= UserList.MaxDescriptionLength)
            .WithMessage($"Description must be at most {UserList.MaxDescriptionLength} characters.");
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
