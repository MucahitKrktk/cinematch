using FluentValidation;

namespace CineMatch.Application.Onboarding;

public sealed class CompleteOnboardingRequestValidator : AbstractValidator<CompleteOnboardingRequest>
{
    public const int MaxSelections = 100;

    public CompleteOnboardingRequestValidator()
    {
        RuleFor(x => x.Selections)
            .NotNull()
            .Must(s => s.Count <= MaxSelections).WithMessage($"At most {MaxSelections} titles can be submitted.")
            .Must(s => s.All(i => i is not null)).WithMessage("Selections cannot contain empty items.")
            // Null items are reported by the rule above; this one must not throw on them.
            .Must(s => s.Where(i => i is not null).Select(i => i.MediaId).Distinct().Count() == s.Count(i => i is not null))
            .WithMessage("Each title can be submitted only once.");

        RuleForEach(x => x.Selections).ChildRules(selection =>
        {
            selection.RuleFor(s => s.MediaId).NotEmpty();
            selection.RuleFor(s => s.Preference).IsInEnum();
        });
    }
}
