using CineMatch.Application.Recommendations;
using System.Runtime.CompilerServices;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Interactions;
using CineMatch.Evaluation.Data;

namespace CineMatch.Evaluation.Recommenders;

/// <summary>
/// The V2 shadow pipeline (<see cref="RecommenderV2"/>) on an evaluation dataset. Interaction state and events come
/// from replaying the history through the production aggregate, as for V1; <see cref="V2Shadow"/> runs the same
/// pipeline from the application tables (parity-tested).
/// </summary>
public sealed class V2Recommender(string name = "V2", EngineV2Options? options = null) : IRecommender
{
    private readonly EngineV2Options _options = options ?? EngineV2Options.Default;
    private readonly ConditionalWeakTable<EvalDataset, RecommenderV2> _pipelines = new();

    public string Name => name;

    public EngineV2Options Options => _options;

    /// <summary>The three V2 generations, reproducible from one code base: 13B.1, 13B.2 and the current 13B.3.</summary>
    public static IReadOnlyList<V2Recommender> Generations(HomeExclusionMode homeExclusion = HomeExclusionMode.Current) =>
    [
        new("B1", EngineV2Options.Phase13B1 with { HomeExclusion = homeExclusion }),
        new("B2", EngineV2Options.Phase13B2 with { HomeExclusion = homeExclusion }),
        new("B3", EngineV2Options.Default with { HomeExclusion = homeExclusion }),
    ];

    /// <summary>B3 with one part switched off (everything else fixed). "Hybrid composition off" is the 13B.2 pipeline.</summary>
    public static IReadOnlyList<V2Recommender> Ablations(HomeExclusionMode homeExclusion = HomeExclusionMode.Current)
    {
        var d = EngineV2Options.Default with { HomeExclusion = homeExclusion };
        return
        [
            new("B3-hybrid", EngineV2Options.Phase13B2 with { HomeExclusion = homeExclusion }),
            new("B3-coreScale", d with { UseCoreScale = false }),
            new("B3-floor", d with { UseRelevanceFloor = false }),
            new("B3-explore", d with { UseExplorationSlot = false }),
            new("B3-diversity", d with { UseDiversitySlot = false }),
        ];
    }

    public IReadOnlyList<Recommendation> Recommend(EvalDataset data, IReadOnlyList<EvalEvent> history, Surface surface, int count, DateTime nowUtc) =>
        RecommendDetailed(data, history, surface, count, nowUtc)
            .Select(r => new Recommendation(r.Score.MediaId, r.Score.PersonalMatch ?? 0, r.Score.Score, r.Exploration, r.Score.PersonalMatch is not null, r.Score.Confidence))
            .ToList();

    public IReadOnlyList<RecommendationV2> RecommendDetailed(EvalDataset data, IReadOnlyList<EvalEvent> history, Surface surface, int count, DateTime nowUtc) =>
        Pipeline(data).Recommend(UserState(history), ToSurface(surface), count, nowUtc);

    /// <summary>The generated candidate pool (before surface exclusions) with its sources.</summary>
    public IReadOnlyDictionary<Guid, CandidateSource> Candidates(EvalDataset data, IReadOnlyList<EvalEvent> history, DateTime nowUtc)
    {
        var pipeline = Pipeline(data);
        var user = UserState(history);
        return CandidateGeneratorV2.Generate(pipeline.Index, pipeline.Profile(user, nowUtc), user, nowUtc);
    }

    public TasteProfileV2 Profile(EvalDataset data, IReadOnlyList<EvalEvent> history, DateTime nowUtc) =>
        Pipeline(data).Profile(UserState(history), nowUtc);

    public static SurfaceV2 ToSurface(Surface surface) => surface switch
    {
        Surface.Home => SurfaceV2.Home,
        Surface.Swipe => SurfaceV2.Swipe,
        _ => SurfaceV2.ForYou,
    };

    /// <summary>Evaluation users have no stable id here: the first title of the history stands in (production: user id).</summary>
    public static string SeedKey(IReadOnlyList<EvalEvent> history) => history.Count > 0 ? history[0].MediaId.ToString("N") : "";

    /// <summary>Replays the history through the production aggregate (domain rules apply) and keeps its emitted events.</summary>
    public static UserStateV2 UserState(IReadOnlyList<EvalEvent> history)
    {
        var states = new Dictionary<Guid, UserMediaInteraction>();
        foreach (var e in history)
        {
            if (!states.TryGetValue(e.MediaId, out var s)) states[e.MediaId] = s = UserMediaInteraction.Start(Guid.Empty, e.MediaId);
            const InteractionSource source = InteractionSource.Detail; // evaluation events are organic
            switch (e.Action)
            {
                case EvalAction.Like: s.React(Reaction.Like, source, e.AtUtc); break;
                case EvalAction.Dislike: s.React(Reaction.Dislike, source, e.AtUtc); break;
                case EvalAction.Favorite: s.React(Reaction.Like, source, e.AtUtc); break;
                case EvalAction.Watched: s.MarkWatched(source, e.AtUtc); break;
                case EvalAction.Watchlist: s.AddToWatchlist(source, e.AtUtc); break;
                case EvalAction.Skip: s.Skip(source, e.AtUtc); break;
            }
        }
        return UserStateV2.From(states.Values, states.Values.SelectMany(s => s.PendingEvents), SeedKey(history));
    }

    public static TitleFeatures Features(EvalMedia m) =>
        new(m.Id, m.Type, m.Genres, m.Directors, m.Cast, m.Year, m.Language, m.RuntimeMinutes, m.Rating, m.VoteCount, m.Popularity, m.HasPoster);

    private RecommenderV2 Pipeline(EvalDataset data) =>
        _pipelines.GetValue(data, d => new RecommenderV2(CatalogIndexV2.Build(d.Catalog.Select(Features).ToList(), d.WeeklyTrend, _options)));
}
