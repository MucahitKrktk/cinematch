using CineMatch.Application.Browse;
using CineMatch.Application.Taste;
using FluentValidation;

namespace CineMatch.Application.Tonight;

public sealed class TonightRequestValidator : AbstractValidator<TonightRequest>
{
    public TonightRequestValidator()
    {
        RuleFor(x => x.Mood).NotEmpty().Must(m => CatalogPresets.Moods.ContainsKey(m)).WithMessage("Unknown mood.");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Time).IsInEnum();
        RuleFor(x => x.Genre).Matches("^[a-z0-9-]{1,64}$").When(x => x.Genre is not null);
        RuleFor(x => x.Era).Must(e => FilmDna.EraBuckets.Any(b => b.Key == e)).When(x => x.Era is not null).WithMessage("Unknown era.");
        RuleFor(x => x.Round).InclusiveBetween(1, TonightService.MaxRounds);
        RuleFor(x => x.Exclude).Must(e => e is null || e.Count <= TonightService.MaxRounds * (1 + TonightDecision.MaxAlternatives))
            .WithMessage("Too many excluded titles.");
    }
}
