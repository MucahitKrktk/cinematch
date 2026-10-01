using CineMatch.Application.Reviews;
using CineMatch.Domain.Common;
using CineMatch.Domain.Reviews;

namespace CineMatch.UnitTests.Application;

public sealed class ReviewTests
{
    private static readonly DateTime Now = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_report_by_the_author_is_refused()
    {
        var author = Guid.NewGuid();
        Assert.Throws<DomainException>(() => ReviewReport.File(Guid.NewGuid(), author, author, ReportReason.Spam, null, Now));
    }

    [Fact]
    public void A_report_keeps_a_trimmed_note_and_drops_a_blank_one()
    {
        var report = ReviewReport.File(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReportReason.Spoiler, "  sonu anlatıyor ", Now);
        Assert.Equal("sonu anlatıyor", report.Note);
        Assert.Null(ReviewReport.File(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReportReason.Other, "   ", Now).Note);
        Assert.Throws<DomainException>(() => ReviewReport.File(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReportReason.Other, new string('x', 301), Now));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(0, false)]
    [InlineData(11, false)]
    public void Ratings_are_one_to_ten(int rating, bool valid) =>
        Assert.Equal(valid, new SetRatingRequestValidator().Validate(new SetRatingRequest(rating)).IsValid);

    [Theory]
    [InlineData("iyi", true)]
    [InlineData("  iyi  ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void A_review_needs_text(string body, bool valid) =>
        Assert.Equal(valid, new SaveReviewRequestValidator().Validate(new SaveReviewRequest(body, false)).IsValid);

    [Fact]
    public void A_review_body_is_limited_after_trimming()
    {
        var validator = new SaveReviewRequestValidator();
        Assert.True(validator.Validate(new SaveReviewRequest(" " + new string('a', Review.MaxBodyLength) + " ", false)).IsValid);
        Assert.False(validator.Validate(new SaveReviewRequest(new string('a', Review.MaxBodyLength + 1), false)).IsValid);
    }

    [Fact]
    public void Review_pages_are_bounded()
    {
        var validator = new ReviewListQueryValidator();
        Assert.True(validator.Validate(new ReviewListQuery(1, 50)).IsValid);
        Assert.False(validator.Validate(new ReviewListQuery(0, 10)).IsValid);
        Assert.False(validator.Validate(new ReviewListQuery(1, 51)).IsValid);
    }
}
