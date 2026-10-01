using CineMatch.Application.Taste;
using FluentValidation;

namespace CineMatch.Application.Social;

public sealed record UserSearchQuery(string? Q, int Page = 1, int PageSize = 20);

public sealed record FollowingQuery(int Page = 1, int PageSize = 24);

/// <summary>
/// Everything another member may see about a user in a list: the public name and follower count. Never the e-mail,
/// sign-in data or interaction history.
/// </summary>
public sealed record UserCardDto(Guid Id, string DisplayName, int FollowerCount, bool IsFollowing);

public sealed record UserPageDto(IReadOnlyList<UserCardDto> Items, int Page, int PageSize, int TotalCount, bool HasMore);

/// <param name="FollowerCount">The viewer's own followers.</param>
/// <param name="FollowingCount">How many the viewer follows (= total of the page set).</param>
public sealed record FollowingPageDto(
    IReadOnlyList<UserCardDto> Items, int Page, int PageSize, int TotalCount, bool HasMore, int FollowerCount, int FollowingCount);

public sealed record PublicGenreDto(string Slug, string Name, double Share);

/// <summary>
/// The shareable part of Film DNA: which genres someone leans towards, movie/series balance and favourite era.
/// No titles, ratings, counts or dislikes — nothing that reconstructs what they watched or how they judged it.
/// </summary>
public sealed record PublicTasteDto(TasteStage Stage, IReadOnlyList<PublicGenreDto> TopGenres, TypeShare? Types, string? FavoriteEra);

/// <param name="Taste">Null while the profile is still starting (too few signals to say anything meaningful).</param>
public sealed record PublicProfileDto(
    Guid Id, string DisplayName, int FollowerCount, int FollowingCount, bool IsFollowing, bool IsSelf, PublicTasteDto? Taste);

public sealed record FollowStateDto(Guid UserId, bool IsFollowing, int FollowerCount);

public sealed class UserSearchQueryValidator : AbstractValidator<UserSearchQuery>
{
    public const int MinQueryLength = 2;
    public const int MaxQueryLength = 50;

    public UserSearchQueryValidator()
    {
        RuleFor(x => x.Q).Must(q => q is not null && q.Trim().Length is >= MinQueryLength and <= MaxQueryLength)
            .WithMessage($"Query must be {MinQueryLength}-{MaxQueryLength} characters.");
        RuleFor(x => x.Page).InclusiveBetween(1, 50);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 40);
    }
}

public sealed class FollowingQueryValidator : AbstractValidator<FollowingQuery>
{
    public FollowingQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 500);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 48);
    }
}
