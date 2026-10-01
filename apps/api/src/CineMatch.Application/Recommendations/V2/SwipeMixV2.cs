using CineMatch.Application.Swipe;

namespace CineMatch.Application.Recommendations.V2;

/// <summary>
/// <see cref="SwipeMix"/>'s composition (same slot rhythm and genre cap) over V2 scores, with V2's exploration rule
/// (primary genre among <see cref="ContentEngineV2.UnderExploredGenres"/>), which still finds unfamiliar genres for users
/// who touched them all. An empty exploration set (no profile, or exploration off) gives no exploration cards.
/// </summary>
public static class SwipeMixV2
{
    public sealed record Pick(ScoredTitleV2 Score, bool Exploration);

    public static IReadOnlyList<Pick> Compose(
        IReadOnlyList<ScoredTitleV2> ranked, IReadOnlyDictionary<Guid, IReadOnlyList<string>> genresOf,
        IReadOnlySet<string> explore, int limit)
    {
        var chosen = new HashSet<Guid>();
        var perGenre = new Dictionary<string, int>(StringComparer.Ordinal);
        var picks = new List<Pick>(limit);
        var exploration = ranked.Where(r => GenresOf(r.MediaId).FirstOrDefault() is { } g && explore.Contains(g)).ToList();

        while (picks.Count < limit)
        {
            var wantExploration = exploration.Count > 0 && picks.Count % SwipeMix.ExplorationEvery == SwipeMix.ExplorationEvery - 1;
            var pick = (wantExploration ? Next(exploration, respectCap: true) : null) is { } explored
                ? new Pick(explored, Exploration: true)
                : Next(ranked, respectCap: true) is { } best ? new Pick(best, false)
                : Next(ranked, respectCap: false) is { } any ? new Pick(any, false)
                : null;
            if (pick is null) break;

            chosen.Add(pick.Score.MediaId);
            if (GenresOf(pick.Score.MediaId).FirstOrDefault() is { } genre) perGenre[genre] = perGenre.GetValueOrDefault(genre) + 1;
            picks.Add(pick);
        }

        return picks;

        ScoredTitleV2? Next(IEnumerable<ScoredTitleV2> source, bool respectCap) =>
            source.FirstOrDefault(r => !chosen.Contains(r.MediaId)
                && (!respectCap || GenresOf(r.MediaId).FirstOrDefault() is not { } g || perGenre.GetValueOrDefault(g) < SwipeMix.MaxPerPrimaryGenre));

        IReadOnlyList<string> GenresOf(Guid id) => genresOf.GetValueOrDefault(id) ?? [];
    }
}
