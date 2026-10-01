using CineMatch.Application.Browse;
using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Taste;

namespace CineMatch.Application.Tonight;

/// <summary>
/// Time available tonight. Movies compare their runtime; TV compares episode length
/// (a series is watched an episode or two at a time, never "in total").
/// </summary>
public enum TonightTime
{
    Any = 0,
    /// <summary>Movie ≤ 90 min · episodes ≤ 30 min.</summary>
    Short = 1,
    /// <summary>Movie ≤ 120 min · episodes ≤ 60 min.</summary>
    Medium = 2,
}

/// <summary>An explicit choice the decision had to loosen for this pick; clients disclose it.</summary>
public enum TonightRelaxation
{
    Runtime = 1,
    /// <summary>Already watched / judged positively: suggested again only when nothing unseen fits.</summary>
    Rewatch = 2,
    Genre = 3,
    Era = 4,
    Mood = 5,
}

public enum TonightStatus
{
    Decided = 1,
    /// <summary>Every fitting title was already shown in this decision session.</summary>
    Exhausted = 2,
    /// <summary>Nothing in the catalog fits even after every fallback (e.g. no TV of that kind).</summary>
    Empty = 3,
}

/// <param name="Mood">A key of <see cref="CatalogPresets.Moods"/> (same moods as Discover).</param>
/// <param name="Genre">Optional refinement: a genre slug.</param>
/// <param name="Era">Optional refinement: a <see cref="FilmDna.EraBuckets"/> key.</param>
/// <param name="Exclude">Titles already shown in this decision session (never shown again).</param>
/// <param name="Round">1 for the first decision; each "Başka Bir Şey Seç" increments it.</param>
public sealed record TonightRequest(
    string Mood,
    CatalogTypeFilter Type = CatalogTypeFilter.All,
    TonightTime Time = TonightTime.Any,
    string? Genre = null,
    string? Era = null,
    IReadOnlyList<Guid>? Exclude = null,
    int Round = 1);

/// <summary>
/// Language-neutral "why this?" built only from real signals; clients render the sentence.
/// Runtime/limit are episode values for TV.
/// </summary>
public sealed record TonightReasonDto(
    ReasonKind Kind,
    IReadOnlyList<string> TasteGenres,
    string? SimilarTitle,
    IReadOnlyList<string> MoodGenres,
    int? RuntimeMinutes,
    int? TimeLimitMinutes,
    bool FitsTime,
    bool InWatchlist);

public sealed record TonightPickDto(
    MediaSummaryDto Media,
    string? Overview,
    int? MatchPercent,
    TonightReasonDto Reason,
    IReadOnlyList<TonightRelaxation> Relaxed,
    bool InWatchlist);

public sealed record TonightDecisionDto(
    TonightStatus Status,
    TonightPickDto? Primary,
    IReadOnlyList<TonightPickDto> Alternatives,
    bool Personalized,
    MatchConfidence Confidence,
    int Round,
    bool CanReroll,
    /// <summary>The mood's genres present in the catalog — the options for the optional genre refinement.</summary>
    IReadOnlyList<GenreRef> MoodGenres);
