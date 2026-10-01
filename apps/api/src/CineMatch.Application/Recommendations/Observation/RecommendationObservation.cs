using CineMatch.Domain.Recommendations;

namespace CineMatch.Application.Recommendations.Observation;

/// <summary>One served title: what, where in the list and the match % attached by the served engine.</summary>
public sealed record ServedItem(Guid MediaId, int Position, int? MatchPercent);

/// <summary>A ranked list a surface just served to a signed-in user (V1 today).</summary>
/// <param name="EngineLatencyMs">How long computing the served list took (its own work, not the whole request).</param>
/// <param name="ShadowEligible">
/// The request can be reproduced by V2 exactly (no client-supplied exclusions, no filters, first page): only then is a
/// V1/V2 comparison meaningful.
/// </param>
public sealed record ServedRecommendations(
    Guid UserId,
    RecommendationSurface Surface,
    IReadOnlyList<ServedItem> Items,
    double EngineLatencyMs,
    DateTime ShownAtUtc,
    bool ShadowEligible,
    string EngineVersion = ServedRecommendations.V1Version)
{
    public const string V1Version = "v1";
}

/// <summary>
/// Measurement hook of the recommendation surfaces. Implementations record impressions and run shadow comparisons; they must return
/// immediately, never throw and never touch what the user receives — a surface calls this after it has computed its response.
/// </summary>
public interface IRecommendationObserver
{
    void Served(ServedRecommendations served);
}

public sealed class NullRecommendationObserver : IRecommendationObserver
{
    public void Served(ServedRecommendations served) { }
}
