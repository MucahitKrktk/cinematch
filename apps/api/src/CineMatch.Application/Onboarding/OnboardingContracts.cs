namespace CineMatch.Application.Onboarding;

public enum OnboardingPreference
{
    /// <summary>Watched, no opinion given.</summary>
    None = 0,
    Like = 1,
    Dislike = 2,
    Favorite = 3,
}

public sealed record OnboardingSelection(Guid MediaId, OnboardingPreference Preference);

/// <summary>An empty selection list is valid: it means the user skipped onboarding.</summary>
public sealed record CompleteOnboardingRequest(IReadOnlyList<OnboardingSelection> Selections);
