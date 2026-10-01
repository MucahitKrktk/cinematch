using CineMatch.Domain.Common;

namespace CineMatch.Domain.Recommendations;

/// <summary>The recommendation surfaces that serve a ranked list to a signed-in user.</summary>
public enum RecommendationSurface
{
    /// <summary>Home "Senin için önerilenler".</summary>
    Home = 1,

    /// <summary>Movie Swipe batch.</summary>
    Swipe = 2,

    /// <summary>Discover "Sana özel" (sort=Match).</summary>
    ForYou = 3,
}

/// <summary>
/// One title served to one user by a recommendation surface (append-only measurement record). Deliberately minimal: who, what,
/// where, in which position, by which engine version, why it was a candidate and what match/confidence was attached — no
/// profile snapshot, no request details. "Shown" means served in the response; the client does not report visibility.
/// It is measurement data (and a future repetition-penalty input); nothing ranks with it today. Short retention, see
/// <c>Recommendations:Retention</c>; rows are removed with the user or the title.
/// </summary>
public sealed class RecommendationImpression : Entity
{
    public const int MaxEngineVersionLength = 32;

    private RecommendationImpression() { }

    public Guid UserId { get; private set; }
    public Guid MediaId { get; private set; }
    public RecommendationSurface Surface { get; private set; }

    /// <summary>1-based position in the served list (Discover: across pages).</summary>
    public short Position { get; private set; }

    /// <summary>"v1" for the heuristic engine served today; a V2 version label once V2 serves.</summary>
    public string EngineVersion { get; private set; } = null!;

    /// <summary>Bit set of candidate sources (V2 <c>CandidateSource</c> flags); 0 when the engine has none (V1).</summary>
    public int CandidateSources { get; private set; }

    /// <summary>The percentage shown next to the title, if any.</summary>
    public short? MatchPercent { get; private set; }

    /// <summary>Engine confidence in 0–1 when the engine reports one.</summary>
    public float? Confidence { get; private set; }

    public DateTime ShownAtUtc { get; private set; }

    public static RecommendationImpression Create(
        Guid userId, Guid mediaId, RecommendationSurface surface, int position, string engineVersion, int candidateSources,
        int? matchPercent, double? confidence, DateTime shownAtUtc)
    {
        if (position < 1) throw new DomainException("Position is 1-based.");
        if (string.IsNullOrWhiteSpace(engineVersion) || engineVersion.Length > MaxEngineVersionLength)
            throw new DomainException($"Engine version must be 1–{MaxEngineVersionLength} characters.");
        return new RecommendationImpression
        {
            UserId = userId,
            MediaId = mediaId,
            Surface = surface,
            Position = (short)Math.Min(position, short.MaxValue),
            EngineVersion = engineVersion,
            CandidateSources = candidateSources,
            MatchPercent = matchPercent is { } m ? (short)Math.Clamp(m, 0, 100) : null,
            Confidence = confidence is { } c ? (float)Math.Clamp(c, 0, 1) : null,
            ShownAtUtc = shownAtUtc,
        };
    }
}
