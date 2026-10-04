using FluentValidation;

namespace CineMatch.Application.Swipe;

public sealed class SwipeBatchRequestValidator : AbstractValidator<SwipeBatchRequest>
{
    public const int MaxLimit = 30;
    public const int MaxExclude = 100;

    public SwipeBatchRequestValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, MaxLimit);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Exclude).NotNull().Must(e => e.Count <= MaxExclude).WithMessage($"At most {MaxExclude} ids can be excluded.");
    }
}
