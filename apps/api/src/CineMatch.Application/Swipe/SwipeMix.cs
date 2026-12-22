using CineMatch.Application.Recommendations;

namespace CineMatch.Application.Swipe;

/// <summary>
/// Turns a ranked list into a swipe batch: mostly best matches, one exploration pick in every
/// <see cref="ExplorationEvery"/> slots, and at most <see cref="MaxPerPrimaryGenre"/> cards sharing a primary genre.
/// Pure and deterministic.
/// </summary>
public static class SwipeMix
{
    public const int ExplorationEvery = 4;
    public const int MaxPerPrimaryGenre = 3;

    public sealed record Pick(ScoredRecommendation Score, bool Exploration);

    public static IReadOnlyList<Pick> Compose(
        IReadOnlyList<ScoredRecommendation> ranked,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>> genresOf,
        TasteProfile taste,
        int limit)
    {
        var chosen = new HashSet<Guid>();
        var perGenre = new Dictionary<string, int>(StringComparer.Ordinal);
        var picks = new List<Pick>(limit);

        // Exploration only makes sense once there is a taste to step outside of.
        var exploration = taste.Confidence == MatchConfidence.None
            ? []
            : ranked.Where(r => taste.IsUnexplored(GenresOf(r.MediaId)) && !taste.Similar.ContainsKey(r.MediaId)).ToList();

        while (picks.Count < limit)
        {
            var wantExploration = exploration.Count > 0 && picks.Count % ExplorationEvery == ExplorationEvery - 1;
            var pick = (wantExploration ? Next(exploration, respectCap: true) : null) is { } explored
                ? new Pick(explored, Exploration: true)
                : Next(ranked, respectCap: true) is { } best ? new Pick(best, false)
                : Next(ranked, respectCap: false) is { } any ? new Pick(any, false) // narrow catalog: relax diversity
                : null;
            if (pick is null) break;

            chosen.Add(pick.Score.MediaId);
            if (PrimaryGenre(pick.Score.MediaId) is { } genre) perGenre[genre] = perGenre.GetValueOrDefault(genre) + 1;
            picks.Add(pick);
        }

        return picks;

        ScoredRecommendation? Next(IEnumerable<ScoredRecommendation> source, bool respectCap) =>
            source.FirstOrDefault(r => !chosen.Contains(r.MediaId)
                && (!respectCap || PrimaryGenre(r.MediaId) is not { } g || perGenre.GetValueOrDefault(g) < MaxPerPrimaryGenre));

        IReadOnlyList<string> GenresOf(Guid id) => genresOf.GetValueOrDefault(id) ?? [];

        string? PrimaryGenre(Guid id) => GenresOf(id).FirstOrDefault();
    }
}
