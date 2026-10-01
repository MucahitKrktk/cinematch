namespace CineMatch.Domain.Interactions;

/// <summary>Where an interaction happened. Recommendation models weigh signals differently per surface.</summary>
public enum InteractionSource
{
    Unknown = 0,
    Home = 1,
    Swipe = 2,
    Detail = 3,
    Search = 4,
    Library = 5,
    Onboarding = 6,
    /// <summary>"Bu Akşam Ne İzlesem?" decision flow.</summary>
    Tonight = 7,
    /// <summary>Trends screen (provider trending lists).</summary>
    Trends = 8,
}
