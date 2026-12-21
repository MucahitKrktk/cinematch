using CineMatch.Domain.Common;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Reviews;
using FluentValidation;

namespace CineMatch.Application.Reviews;

public sealed class SetRatingRequestValidator : AbstractValidator<SetRatingRequest>
{
    public SetRatingRequestValidator() =>
        RuleFor(x => x.Rating).InclusiveBetween(UserMediaInteraction.MinRating, UserMediaInteraction.MaxRating);
}

public sealed class SaveReviewRequestValidator : AbstractValidator<SaveReviewRequest>
{
    public SaveReviewRequestValidator() =>
        RuleFor(x => x.Body)
            .NotNull()
            .Must(b => b is not null && b.Trim().Length is > 0 and <= Review.MaxBodyLength)
            .WithMessage($"Review body must be 1-{Review.MaxBodyLength} characters.")
            .Must(ContentFilter.IsAllowed).WithMessage(ContentFilter.Message);
}

public sealed class ReportReviewRequestValidator : AbstractValidator<ReportReviewRequest>
{
    public ReportReviewRequestValidator()
    {
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(ReviewReport.MaxNoteLength);
    }
}

public sealed class ReviewListQueryValidator : AbstractValidator<ReviewListQuery>
{
    public ReviewListQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}

public sealed class MyReviewsQueryValidator : AbstractValidator<MyReviewsQuery>
{
    public MyReviewsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}
