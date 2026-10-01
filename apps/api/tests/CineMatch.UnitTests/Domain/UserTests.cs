using CineMatch.Domain.Users;

namespace CineMatch.UnitTests.Domain;

public sealed class UserTests
{
    [Fact]
    public void Completing_onboarding_keeps_the_first_timestamp()
    {
        var user = User.Create("A@Example.com", "A", "hash");
        var first = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        user.CompleteOnboarding(first);
        user.CompleteOnboarding(first.AddDays(1));

        Assert.True(user.HasCompletedOnboarding);
        Assert.Equal(first, user.OnboardingCompletedAtUtc);
        Assert.Equal("a@example.com", user.Email);
    }
}
