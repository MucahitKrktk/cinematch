using CineMatch.Application.Recommendations;
using CineMatch.Application.Swipe;
using CineMatch.Application.Taste;
using CineMatch.Domain.Interactions;
using CineMatch.Evaluation.Data;

namespace CineMatch.Evaluation.Recommenders;

/// <summary>
/// The production V1 pipeline, in-process: interaction state is built with the real domain aggregate
/// (<see cref="UserMediaInteraction"/>), weights come from <see cref="TasteProfile.WeightOf"/>, the profile from
/// <see cref="TasteProfileService.ToProfile"/>, scores from <see cref="HeuristicRecommendationEngine"/> and the swipe
/// batch from <see cref="SwipeMix.Compose"/>. Only the candidate policies are restated here (from HomeFeedService,
/// SwipeService and CatalogBrowseService); the parity integration test checks them against the real services.
/// <paramref name="homeExclusion"/> defaults to the production rule (<see cref="HomeExclusion"/>); the Phase 13A baseline, its persona
/// pin and the frozen before/after run use <see cref="HomeExclusionMode.Legacy"/> (watched/disliked only).
/// </summary>
public sealed class V1Recommender(HomeExclusionMode homeExclusion = HomeExclusionMode.Current) : IRecommender
{
    public const int CandidatePoolSize = 500;
    public const int HomeTrendingCount = 10;

    private readonly HeuristicRecommendationEngine _engine = new();

    public string Name => "V1";

    public IReadOnlyList<Recommendation> Recommend(EvalDataset data, IReadOnlyList<EvalEvent> history, Surface surface, int count, DateTime nowUtc)
    {
        var states = BuildStates(history);
        var taste = TasteProfileService.ToProfile(states.Values
            .Where(s => data.ById.ContainsKey(s.MediaId))
            .OrderBy(s => s.MediaId) // production reader order
            .Select(s => ToInput(data.ById[s.MediaId], s)));

        return surface switch
        {
            Surface.Home => Home(data, states, taste, count),
            Surface.Swipe => Swipe(data, history, states, taste, count, nowUtc),
            _ => ForYou(data, taste, count),
        };
    }

    /// <summary>HomeFeedService: top-500 popular, minus the trending row and watched/disliked titles.</summary>
    private List<Recommendation> Home(EvalDataset data, Dictionary<Guid, UserMediaInteraction> states, TasteProfile taste, int count)
    {
        var pool = data.ByPopularity.Take(CandidatePoolSize).ToList();
        var trending = (data.WeeklyTrend.Count > 0 ? data.WeeklyTrend.Take(HomeTrendingCount) : pool.Take(HomeTrendingCount).Select(m => m.Id)).ToHashSet();
        var excluded = states.Values.Where(s => HomeExclusion.IsExcluded(s, homeExclusion)).Select(s => s.MediaId).ToHashSet();
        return Rank(data, pool.Where(m => !trending.Contains(m.Id) && !excluded.Contains(m.Id)), taste).Take(count).ToList();
    }

    /// <summary>SwipeService: the most popular films and series with a poster that were not judged or recently/repeatedly skipped; SwipeMix composes.</summary>
    private List<Recommendation> Swipe(
        EvalDataset data, IReadOnlyList<EvalEvent> history, Dictionary<Guid, UserMediaInteraction> states, TasteProfile taste, int count, DateTime nowUtc)
    {
        var judged = states.Values
            .Where(s => s.IsWatched || s.InWatchlist || s.IsFavorite || s.Reaction != Reaction.None || s.Rating != null)
            .Select(s => s.MediaId);
        var cooldownStart = nowUtc - SwipeService.SkipCooldown;
        var skipped = history.Where(e => e.Action == EvalAction.Skip).GroupBy(e => e.MediaId)
            .Where(g => g.Count() >= SwipeService.PermanentSkipCount || g.Max(e => e.AtUtc) >= cooldownStart)
            .Select(g => g.Key);
        var excluded = judged.Concat(skipped).ToHashSet();

        var rows = data.Catalog.Where(m => m.HasPoster && !excluded.Contains(m.Id))
            .GroupBy(m => m.Type)
            .SelectMany(g => g.OrderByDescending(m => m.Popularity).ThenBy(m => m.Id).Take(SwipeService.PoolPerType)).ToList();
        var ranked = _engine.Rank(rows.Select(Candidate).ToList(), taste, data.PopularityCeiling);
        var picks = SwipeMix.Compose(ranked, rows.ToDictionary(m => m.Id, m => m.Genres), taste, count);
        return picks.Select(p => new Recommendation(p.Score.MediaId, p.Score.MatchPercent, p.Score.Score, p.Exploration)).ToList();
    }

    /// <summary>CatalogBrowseService sort=Match: top-500 popular (no exclusions), ranked by match.</summary>
    private List<Recommendation> ForYou(EvalDataset data, TasteProfile taste, int count) =>
        Rank(data, data.ByPopularity.Take(CandidatePoolSize), taste).Take(count).ToList();

    private IEnumerable<Recommendation> Rank(EvalDataset data, IEnumerable<EvalMedia> candidates, TasteProfile taste) =>
        _engine.Rank(candidates.Select(Candidate).ToList(), taste, data.PopularityCeiling)
            .Select(s => new Recommendation(s.MediaId, s.MatchPercent, s.Score));

    private static RecommendationCandidate Candidate(EvalMedia m) => new(m.Id, m.Rating, m.Popularity, m.Genres);

    /// <summary>The production taste profile for a history (confidence and signal count for reports).</summary>
    public static TasteProfile Profile(EvalDataset data, IReadOnlyList<EvalEvent> history) =>
        TasteProfileService.ToProfile(BuildStates(history).Values
            .Where(s => data.ById.ContainsKey(s.MediaId))
            .OrderBy(s => s.MediaId)
            .Select(s => ToInput(data.ById[s.MediaId], s)));

    /// <summary>Replays the history through the production aggregate, so domain rules (watched leaves the watchlist…) apply.</summary>
    public static Dictionary<Guid, UserMediaInteraction> BuildStates(IReadOnlyList<EvalEvent> history)
    {
        var userId = Guid.Empty;
        var states = new Dictionary<Guid, UserMediaInteraction>();
        foreach (var e in history)
        {
            if (!states.TryGetValue(e.MediaId, out var s)) states[e.MediaId] = s = UserMediaInteraction.Start(userId, e.MediaId);
            const InteractionSource source = InteractionSource.Detail;
            switch (e.Action)
            {
                case EvalAction.Like: s.React(Reaction.Like, source, e.AtUtc); break;
                case EvalAction.Dislike: s.React(Reaction.Dislike, source, e.AtUtc); break;
                case EvalAction.Favorite: s.SetFavorite(true, source, e.AtUtc); break;
                case EvalAction.Watched: s.MarkWatched(source, e.AtUtc); break;
                case EvalAction.Watchlist: s.AddToWatchlist(source, e.AtUtc); break;
                case EvalAction.Skip: s.Skip(source, e.AtUtc); break;
            }
        }
        return states.Where(kv => kv.Value.HasState).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    private static TasteInput ToInput(EvalMedia m, UserMediaInteraction s) => new(
        m.Id, m.Title, m.Type, m.Year, m.RuntimeMinutes,
        m.Genres.Select(g => new GenreRef(g, g)).ToList(),
        TasteProfile.WeightOf(s), s.Rating, m.Rating, s.UpdatedAtUtc);
}
