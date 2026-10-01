using FluentValidation;

namespace CineMatch.Application.Browse;

public sealed class CatalogQueryValidator : AbstractValidator<CatalogQuery>
{
    public const int MaxPageSize = 48;
    public const int MaxPage = 200;
    public const int MaxQueryLength = 100;

    public CatalogQueryValidator(TimeProvider timeProvider)
    {
        var maxYear = timeProvider.GetUtcNow().Year + 5;

        RuleFor(x => x.Q).MaximumLength(MaxQueryLength);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Sort).IsInEnum();
        RuleFor(x => x.Page).InclusiveBetween(1, MaxPage);
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(x => x.Genres).Must(g => g is null || g.Count <= 5).WithMessage("At most 5 genres.");
        RuleForEach(x => x.Genres).Matches("^[a-z0-9-]{1,64}$");
        RuleFor(x => x.Mood).Must(m => m is null || CatalogPresets.Moods.ContainsKey(m)).WithMessage("Unknown mood.");
        RuleFor(x => x.Collection).Must(c => c is null || CatalogPresets.All.ContainsKey(c)).WithMessage("Unknown collection.");
        RuleFor(x => x.YearFrom).InclusiveBetween(1870, maxYear);
        RuleFor(x => x.YearTo).InclusiveBetween(1870, maxYear);
        RuleFor(x => x).Must(x => x.YearFrom is null || x.YearTo is null || x.YearFrom <= x.YearTo).WithName("yearTo").WithMessage("yearFrom must not exceed yearTo.");
        RuleFor(x => x.MinRating).InclusiveBetween(0, 10);
        RuleFor(x => x.RuntimeMin).InclusiveBetween(0, 1000);
        RuleFor(x => x.RuntimeMax).InclusiveBetween(1, 1000);
        RuleFor(x => x).Must(x => x.RuntimeMin is null || x.RuntimeMax is null || x.RuntimeMin <= x.RuntimeMax).WithName("runtimeMax").WithMessage("runtimeMin must not exceed runtimeMax.");
        RuleFor(x => x.Language).Matches("^[a-z]{2}$");
        RuleFor(x => x.Country).Matches("^[A-Z]{2}$");
    }
}
