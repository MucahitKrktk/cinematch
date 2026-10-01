using System.Text;
using CineMatch.Domain.Interactions;

namespace CineMatch.Application.Recommendations.V2;

/// <summary>Where a candidate came from (a title can come from several); kept for debugging and evaluation.</summary>
[Flags]
public enum CandidateSource
{
    None = 0,
    Popular = 1,
    Quality = 2,
    Genre = 4,
    Director = 8,
    Cast = 16,
    Attributes = 32,
    Trend = 64,
    Neighbor = 128,
    Exploration = 256,
}

/// <summary>What the V2 pipeline needs to know about one user, from the production aggregate and its event log.</summary>
public sealed class UserStateV2
{
    private UserStateV2(List<TitleSignal> signals, HashSet<Guid> watchedOrDisliked, HashSet<Guid> homeExcluded, HashSet<Guid> judged, HashSet<Guid> watchlist,
        Dictionary<Guid, (int Count, DateTime Last)> skips, string seedKey)
    {
        Signals = signals;
        WatchedOrDisliked = watchedOrDisliked;
        HomeExcluded = homeExcluded;
        Judged = judged;
        Watchlist = watchlist;
        Skips = skips;
        SeedKey = seedKey;
    }

    public IReadOnlyList<TitleSignal> Signals { get; }
    /// <summary>Pre-13C Home policy: watched or disliked (<see cref="HomeExclusionMode.Legacy"/>).</summary>
    public IReadOnlySet<Guid> WatchedOrDisliked { get; }
    /// <summary>Current Home policy (<see cref="HomeExclusion"/>): watched, disliked, liked/favorite or rated. Same rule as V1.</summary>
    public IReadOnlySet<Guid> HomeExcluded { get; }
    /// <summary>Titles with any state: Swipe never shows them again (V1 policy).</summary>
    public IReadOnlySet<Guid> Judged { get; }
    public IReadOnlySet<Guid> Watchlist { get; }
    public IReadOnlyDictionary<Guid, (int Count, DateTime Last)> Skips { get; }
    /// <summary>Stable per user (production: the user id) — with the date it seeds the daily exploration sample.</summary>
    public string SeedKey { get; }

    public static UserStateV2 From(IEnumerable<UserMediaInteraction> states, IEnumerable<InteractionEvent> events, string seedKey)
    {
        var stateById = states.ToDictionary(s => s.MediaId);
        var byMedia = events.ToLookup(e => e.MediaId);
        var ids = stateById.Keys.Concat(byMedia.Select(g => g.Key)).Distinct().OrderBy(id => id);
        var signals = ids.Select(id => SignalSemanticsV2.From(id, stateById.GetValueOrDefault(id), byMedia[id])).ToList();
        var live = stateById.Values.Where(s => s.HasState).ToList();
        var skips = byMedia.Select(g => (g.Key, Skips: g.Where(e => e.Type == InteractionType.Skipped).ToList()))
            .Where(x => x.Skips.Count > 0)
            .ToDictionary(x => x.Key, x => (x.Skips.Count, x.Skips.Max(e => e.OccurredAtUtc)));
        return new UserStateV2(signals,
            live.Where(s => HomeExclusion.IsExcluded(s, HomeExclusionMode.Legacy)).Select(s => s.MediaId).ToHashSet(),
            live.Where(s => HomeExclusion.IsExcluded(s)).Select(s => s.MediaId).ToHashSet(),
            live.Select(s => s.MediaId).ToHashSet(),
            live.Where(s => s.InWatchlist).Select(s => s.MediaId).ToHashSet(),
            skips, seedKey);
    }
}

/// <summary>
/// Multi-source candidate generation: every source is an index look-up with a fixed budget (personal sources: budget ×
/// profile confidence), the union is de-duplicated and each candidate keeps its source flags. Titles skipped 3+ times
/// never become candidates.
/// </summary>
public static class CandidateGeneratorV2
{
    public static Dictionary<Guid, CandidateSource> Generate(CatalogIndexV2 index, TasteProfileV2 profile, UserStateV2 user, DateTime nowUtc)
    {
        var o = index.Options;
        var result = new Dictionary<Guid, CandidateSource>();
        void Add(IEnumerable<Guid> ids, CandidateSource source)
        {
            foreach (var id in ids)
                if (!profile.Excluded.Contains(id)) result[id] = result.GetValueOrDefault(id) | source;
        }
        // Personal budgets scale with confidence (candidate generation leans on taste only as far as the evidence allows,
        // like the score blend) and are spent on titles the user has not met yet (a heavy user's best horror is mostly watched).
        void AddTop(IEnumerable<Guid> ids, int take, CandidateSource source) =>
            Add(ids.Where(id => !profile.Excluded.Contains(id) && !user.Judged.Contains(id)).Take((int)Math.Ceiling(take * profile.Confidence)), source);

        Add(index.ByPopularity.Take(o.PopularSourceSize).Select(t => t.MediaId), CandidateSource.Popular);
        Add(index.ByPrior.Take(o.QualitySourceSize), CandidateSource.Quality);
        Add(index.WeeklyTrend.Take(o.TrendSourceSize), CandidateSource.Trend);
        if (profile.Evidence <= 0) return result;

        foreach (var genre in Strongest(profile.Genres, 0).Take(o.GenreSourceGenres))
            AddTop(index.GenreTitles.GetValueOrDefault(genre) ?? [], o.GenreSourceSize, CandidateSource.Genre);
        foreach (var director in Strongest(profile.Directors, o.PersonSourceMinAffinity).Take(o.PersonSourcePeople))
            AddTop(index.DirectorTitles.GetValueOrDefault(director) ?? [], o.DirectorSourceSize, CandidateSource.Director);
        foreach (var actor in Strongest(profile.Cast, o.PersonSourceMinAffinity).Take(o.PersonSourcePeople))
            AddTop(index.CastTitles.GetValueOrDefault(actor) ?? [], o.CastSourceSize, CandidateSource.Cast);

        // Attributes: the user's best-liked (decade, language, type, runtime) combinations.
        var combos = user.Signals.Where(s => SignalSemanticsV2.TasteWeight(s) > 0 && index.Titles.ContainsKey(s.MediaId))
            .Select(s => AttributeKey.Of(index.Titles[s.MediaId])).Distinct()
            .Select(k => (Key: k, Score: AttributeScore(k, profile)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score).ThenBy(x => x.Key.Era).ThenBy(x => x.Key.Language, StringComparer.Ordinal)
            .ThenBy(x => x.Key.Type).ThenBy(x => x.Key.Runtime)
            .Take(o.AttributeSourceCombos);
        foreach (var (key, _) in combos) AddTop(index.AttributeTitles.GetValueOrDefault(key) ?? [], o.AttributeSourceSize, CandidateSource.Attributes);

        // Similar neighbours of the most recent positive titles and of the watchlist: same primary genre and decade.
        var seeds = user.Signals.Where(s => SignalSemanticsV2.TasteWeight(s) > 0).OrderByDescending(s => s.LastActivityUtc).ThenBy(s => s.MediaId)
            .Take(o.NeighborSeeds).Select(s => s.MediaId).Concat(user.Watchlist.Order()).Distinct();
        foreach (var seed in seeds)
            if (index.Titles.TryGetValue(seed, out var t) && t.Genres.Count > 0)
                AddTop((index.NeighborTitles.GetValueOrDefault((t.Genres[0], TitleVectorsV2.Era(t.Year))) ?? []).Where(id => id != seed), o.NeighborSourceSize, CandidateSource.Neighbor);

        if (o.UseExploration)
        {
            var random = new Random(DailySeed(user.SeedKey, nowUtc));
            foreach (var genre in ContentEngineV2.UnderExploredGenres(profile, index.Stats).Order(StringComparer.Ordinal))
            {
                var pool = (index.LongTailTitles.GetValueOrDefault(genre) ?? []).Where(id => !profile.Excluded.Contains(id) && !user.Judged.Contains(id)).Take(o.ExplorationSourceDepth).ToArray();
                random.Shuffle(pool);
                Add(pool.Take(o.ExplorationSourceSample), CandidateSource.Exploration);
            }
        }
        return result;
    }

    /// <summary>Stable across processes (unlike string.GetHashCode): FNV-1a of "key|yyyy-MM-dd".</summary>
    public static int DailySeed(string key, DateTime nowUtc)
    {
        var hash = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes($"{key}|{nowUtc:yyyy-MM-dd}")) hash = (hash ^ b) * 16777619u;
        return unchecked((int)hash);
    }

    private static IEnumerable<TKey> Strongest<TKey>(FeatureFamily<TKey> family, double minAffinity) where TKey : notnull =>
        family.Evidence.Keys.Select(k => (Key: k, A: family.Affinity(k))).Where(x => x.A > minAffinity)
            .OrderByDescending(x => x.A).ThenBy(x => x.Key).Select(x => x.Key);

    private static double AttributeScore(AttributeKey k, TasteProfileV2 p)
    {
        var o = p.Options;
        return (k.Era is { } e ? o.EraWeight * p.Eras.Affinity(e) : 0)
            + (k.Language is { } l ? o.LanguageWeight * p.Languages.Affinity(l) : 0)
            + o.TypeWeight * p.Types.Affinity(k.Type)
            + (k.Runtime is { } r ? o.RuntimeWeight * p.Runtimes.Affinity(r) : 0);
    }
}
