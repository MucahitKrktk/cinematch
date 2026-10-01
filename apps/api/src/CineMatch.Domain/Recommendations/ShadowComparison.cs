using CineMatch.Domain.Common;

namespace CineMatch.Domain.Recommendations;

/// <summary>
/// One shadow comparison of the served V1 list with V2 for the same request. Anonymous aggregate: no user id, no title ids, no lists —
/// only how the two lists relate (overlap, rank agreement), what they cost, where V2's candidates came from and how confident V2 was.
/// Evidence is bucketed so nothing identifies a person. Short retention (<c>Recommendations:Retention</c>).
/// </summary>
public sealed class ShadowComparison : Entity
{
    private ShadowComparison() { }

    public RecommendationSurface Surface { get; private set; }
    public string ServedVersion { get; private set; } = null!;
    public string ShadowVersion { get; private set; } = null!;

    /// <summary>List length compared (the served list's length).</summary>
    public short K { get; private set; }

    /// <summary>|V1 ∩ V2| / K.</summary>
    public float Overlap { get; private set; }

    /// <summary>Titles present in both lists.</summary>
    public short SharedCount { get; private set; }

    /// <summary>Spearman correlation of the shared titles' positions; null with fewer than three shared titles.</summary>
    public float? RankCorrelation { get; private set; }

    public float ServedLatencyMs { get; private set; }
    public float ShadowLatencyMs { get; private set; }

    /// <summary>0 = no signals, 1 = 1–9, 2 = 10–49, 3 = 50+ interactions with a state.</summary>
    public short EvidenceBucket { get; private set; }

    // How many of the shadow list's titles each candidate source produced (a title can have several).
    public short SourcePopular { get; private set; }
    public short SourceGenre { get; private set; }
    public short SourceDirector { get; private set; }
    public short SourceCast { get; private set; }
    public short SourceAttributes { get; private set; }
    public short SourceTrend { get; private set; }
    public short SourceNeighbor { get; private set; }
    public short SourceExploration { get; private set; }

    /// <summary>Shadow titles that did not come from the popular head (long tail).</summary>
    public short TailCount { get; private set; }

    /// <summary>Profile confidence V2 had for the user, 0–1.</summary>
    public float ShadowConfidence { get; private set; }

    // What V2 would display next to its titles (confidence labels; percentages stay off without production calibration data).
    public short LabelNone { get; private set; }
    public short LabelEarly { get; private set; }
    public short LabelPersonalized { get; private set; }
    public short LabelStrong { get; private set; }

    /// <summary>Match % V1 showed: min / median / max over the served list (null when none).</summary>
    public short? ServedMatchMin { get; private set; }
    public short? ServedMatchMedian { get; private set; }
    public short? ServedMatchMax { get; private set; }

    /// <summary>Catalog snapshot the shadow ran on (version string) and its size.</summary>
    public string SnapshotVersion { get; private set; } = null!;
    public int SnapshotTitles { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static ShadowComparison Create(
        RecommendationSurface surface, string servedVersion, string shadowVersion, int k, double overlap, int shared, double? rankCorrelation,
        double servedLatencyMs, double shadowLatencyMs, int evidenceBucket, IReadOnlyDictionary<string, int> sources, int tail, double shadowConfidence,
        IReadOnlyDictionary<string, int> labels, (int Min, int Median, int Max)? servedMatch, string snapshotVersion, int snapshotTitles, DateTime createdAtUtc)
    {
        static short S(int v) => (short)Math.Clamp(v, 0, short.MaxValue);
        return new ShadowComparison
        {
            Surface = surface,
            ServedVersion = servedVersion,
            ShadowVersion = shadowVersion,
            K = S(k),
            Overlap = (float)overlap,
            SharedCount = S(shared),
            RankCorrelation = rankCorrelation is { } r ? (float)r : null,
            ServedLatencyMs = (float)servedLatencyMs,
            ShadowLatencyMs = (float)shadowLatencyMs,
            EvidenceBucket = S(evidenceBucket),
            SourcePopular = S(sources.GetValueOrDefault("Popular")),
            SourceGenre = S(sources.GetValueOrDefault("Genre")),
            SourceDirector = S(sources.GetValueOrDefault("Director")),
            SourceCast = S(sources.GetValueOrDefault("Cast")),
            SourceAttributes = S(sources.GetValueOrDefault("Attributes")),
            SourceTrend = S(sources.GetValueOrDefault("Trend")),
            SourceNeighbor = S(sources.GetValueOrDefault("Neighbor")),
            SourceExploration = S(sources.GetValueOrDefault("Exploration")),
            TailCount = S(tail),
            ShadowConfidence = (float)Math.Clamp(shadowConfidence, 0, 1),
            LabelNone = S(labels.GetValueOrDefault("None")),
            LabelEarly = S(labels.GetValueOrDefault("Early")),
            LabelPersonalized = S(labels.GetValueOrDefault("Personalized")),
            LabelStrong = S(labels.GetValueOrDefault("Strong")),
            ServedMatchMin = servedMatch is { } m ? (short)m.Min : null,
            ServedMatchMedian = servedMatch is { } m2 ? (short)m2.Median : null,
            ServedMatchMax = servedMatch is { } m3 ? (short)m3.Max : null,
            SnapshotVersion = snapshotVersion.Length > 64 ? snapshotVersion[..64] : snapshotVersion,
            SnapshotTitles = snapshotTitles,
            CreatedAtUtc = createdAtUtc,
        };
    }
}
