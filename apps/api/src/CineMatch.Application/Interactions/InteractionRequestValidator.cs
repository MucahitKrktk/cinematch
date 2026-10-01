using CineMatch.Domain.Interactions;
using FluentValidation;

namespace CineMatch.Application.Interactions;

public sealed class InteractionRequestValidator : AbstractValidator<InteractionRequest>
{
    public InteractionRequestValidator()
    {
        RuleFor(x => x.MediaId).NotEmpty();
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.Source)
            .IsInEnum()
            .NotEqual(InteractionSource.Onboarding).WithMessage("Onboarding signals are submitted through the onboarding endpoint.");
    }
}
