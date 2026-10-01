using CineMatch.Domain.Common;

namespace CineMatch.Domain.Recommendations;

/// <summary>
/// One title a shadow engine WOULD have recommended at the moment a real list was served (never shown to anyone). It exists only so that
/// later interactions can be checked against it as an offline counterfactual ("did the user later engage with what V2 would have
/// suggested?"), paired with the real <see cref="RecommendationImpression"/> rows of the same user, surface and moment
/// (<see cref="ShownAtUtc"/> is the real list's time). Kept apart from real impressions so nothing that reads impressions (measurement,
/// a future repetition penalty) can mistake a shadow suggestion for something the user saw. Short retention, cascades with the user,
/// switched off separately (<c>Recommendations:Shadow:RecordLists</c>); the anonymous <see cref="ShadowComparison"/> row is not linked to it.
/// </summary>
public sealed class ShadowRecommendation : Entity
{
    private ShadowRecommendation() { }

    public Guid UserId { get; private set; }
    public Guid MediaId { get; private set; }
    public RecommendationSurface Surface { get; private set; }

    /// <summary>1-based position in the list the shadow engine would have served.</summary>
    public short Position { get; private set; }

    public string EngineVersion { get; private set; } = null!;

    /// <summary>Candidate-source bits (V2 <c>CandidateSource</c> flags).</summary>
    public int CandidateSources { get; private set; }

    /// <summary>Raw personal affinity of the title for this user at that moment (−1…1): input for a future match calibration, not a shown value.</summary>
    public float Affinity { get; private set; }

    /// <summary>Profile confidence 0–1 at that moment.</summary>
    public float Confidence { get; private set; }

    /// <summary>Evidence state at that moment: 0 = not enough evidence, 1 = low confidence, 2 = confident.</summary>
    public short EvidenceState { get; private set; }

    /// <summary>The real list's time (the "user moment" both engines are compared at).</summary>
    public DateTime ShownAtUtc { get; private set; }

    public static ShadowRecommendation Create(
        Guid userId, Guid mediaId, RecommendationSurface surface, int position, string engineVersion, int candidateSources,
        double affinity, double confidence, int evidenceState, DateTime shownAtUtc)
    {
        if (position < 1) throw new DomainException("Position is 1-based.");
        if (string.IsNullOrWhiteSpace(engineVersion) || engineVersion.Length > RecommendationImpression.MaxEngineVersionLength)
            throw new DomainException($"Engine version must be 1–{RecommendationImpression.MaxEngineVersionLength} characters.");
        return new ShadowRecommendation
        {
            UserId = userId,
            MediaId = mediaId,
            Surface = surface,
            Position = (short)Math.Min(position, short.MaxValue),
            EngineVersion = engineVersion,
            CandidateSources = candidateSources,
            Affinity = (float)Math.Clamp(affinity, -1, 1),
            Confidence = (float)Math.Clamp(confidence, 0, 1),
            EvidenceState = (short)Math.Clamp(evidenceState, 0, 2),
            ShownAtUtc = shownAtUtc,
        };
    }
}
