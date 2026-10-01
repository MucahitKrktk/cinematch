using FluentValidation;

namespace CineMatch.Application.Library;

public sealed class LibraryQueryValidator : AbstractValidator<LibraryQuery>
{
    public LibraryQueryValidator()
    {
        RuleFor(x => x.View).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Sort).IsInEnum();
        RuleFor(x => x.Page).InclusiveBetween(1, 200);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 48);
        RuleFor(x => x.Q).MaximumLength(100);
        RuleFor(x => x.Genres).Must(g => g is null || g.Count <= 5);
        RuleForEach(x => x.Genres).Matches("^[a-z0-9-]{1,64}$");
        RuleFor(x => x.YearFrom).InclusiveBetween(1870, 2100);
        RuleFor(x => x.YearTo).InclusiveBetween(1870, 2100);
    }
}
