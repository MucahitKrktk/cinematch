using CineMatch.Application.Onboarding;

namespace CineMatch.UnitTests.Application;

public sealed class CompleteOnboardingRequestValidatorTests
{
    private readonly CompleteOnboardingRequestValidator _validator = new();

    [Fact]
    public void Accepts_empty_selection_as_skip() =>
        Assert.True(_validator.Validate(new CompleteOnboardingRequest([])).IsValid);

    [Fact]
    public void Rejects_duplicates_empty_ids_and_unknown_preferences()
    {
        var id = Guid.NewGuid();
        Assert.False(_validator.Validate(new CompleteOnboardingRequest(
            [new(id, OnboardingPreference.Like), new(id, OnboardingPreference.None)])).IsValid);
        Assert.False(_validator.Validate(new CompleteOnboardingRequest([new(Guid.Empty, OnboardingPreference.Like)])).IsValid);
        Assert.False(_validator.Validate(new CompleteOnboardingRequest([new(id, (OnboardingPreference)42)])).IsValid);
    }

    [Fact]
    public void Rejects_null_items_without_throwing()
    {
        var result = _validator.Validate(new CompleteOnboardingRequest([null!, new(Guid.NewGuid(), OnboardingPreference.Like)]));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Rejects_oversized_submissions() =>
        Assert.False(_validator.Validate(new CompleteOnboardingRequest(
            Enumerable.Range(0, CompleteOnboardingRequestValidator.MaxSelections + 1)
                .Select(_ => new OnboardingSelection(Guid.NewGuid(), OnboardingPreference.None)).ToList())).IsValid);
}
