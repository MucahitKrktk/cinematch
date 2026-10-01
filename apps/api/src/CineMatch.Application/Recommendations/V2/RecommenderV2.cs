using CineMatch.Application.Swipe;

namespace CineMatch.Application.Recommendations.V2;

public enum SurfaceV2
{
    Home,
    Swipe,
    ForYou,
}

/// <param name="Sources">Candidate sources that produced the title (debug / evaluation).</param>
public sealed record RecommendationV2(ScoredTitleV2 Score, bool Exploration, CandidateSource Sources);

/// <summary>
/// The whole V2 pipeline for one surface (shadow only — nothing in production calls it): profile → candidates →
/// surface exclusions → <see cref="ContentEngineV2"/> → composition (<see cref="HybridComposerV2"/> since 13B.3,
/// <see cref="RerankerV2"/> in 13B.2, <see cref="SwipeMixV2"/> for swipe). The evaluator and the database shadow path both run exactly this.
/// Exclusions are V1's per surface (Home: trending row, watched, disliked; Swipe: anything judged, recent or repeated
/// skips) plus V2's: 3+ skips hidden everywhere.
/// </summary>
public sealed class RecommenderV2(CatalogIndexV2 index)
{
    /// <summary>Size of the fixed pool when candidate generation is off (the V1 / Phase 13B.1 pool).</summary>
    public const int FixedPoolSize = 500;
    public const int HomeTrendingCount = 10;

    private readonly ContentEngineV2 _engine = new();

    public CatalogIndexV2 Index => index;

    public TasteProfileV2 Profile(UserStateV2 user, DateTime nowUtc) =>
        TasteProfileV2.Build(user.Signals, index.Titles, index.Stats, nowUtc, index.Options);

    public IReadOnlyList<RecommendationV2> Recommend(UserStateV2 user, SurfaceV2 surface, int count, DateTime nowUtc)
    {
        var o = index.Options;
        var profile = Profile(user, nowUtc);
        var candidates = o.UseCandidateGeneration
            ? CandidateGeneratorV2.Generate(index, profile, user, nowUtc)
            : (surface == SurfaceV2.Swipe ? index.ByPopularity.Where(t => t.HasPoster) : index.ByPopularity)
                .Take(FixedPoolSize).ToDictionary(t => t.MediaId, _ => CandidateSource.Popular);

        IEnumerable<Guid> ids = candidates.Keys;
        switch (surface)
        {
            case SurfaceV2.Home:
                var trending = (index.WeeklyTrend.Count > 0 ? index.WeeklyTrend : index.ByPopularity.Select(t => t.MediaId))
                    .Take(HomeTrendingCount).ToHashSet();
                var hidden = o.HomeExclusion == HomeExclusionMode.Legacy ? user.WatchedOrDisliked : user.HomeExcluded;
                ids = ids.Where(id => !trending.Contains(id) && !hidden.Contains(id));
                break;
            case SurfaceV2.Swipe:
                var cooldownStart = nowUtc - SwipeService.SkipCooldown;
                ids = ids.Where(id => index.Titles[id].HasPoster && !user.Judged.Contains(id)
                    && !(user.Skips.TryGetValue(id, out var skip) && (skip.Count >= SwipeService.PermanentSkipCount || skip.Last >= cooldownStart)));
                break;
        }

        Func<Guid, bool>? isCore = o.UseCoreScale && o.UseCandidateGeneration ? id => candidates[id].HasFlag(CandidateSource.Popular) : null;
        var ranked = _engine.Rank(ids.Select(id => index.Titles[id]), profile, index.Stats, isCore);
        var explore = o.UseExploration ? ContentEngineV2.UnderExploredGenres(profile, index.Stats) : new HashSet<string>();
        if (surface == SurfaceV2.Swipe)
            return SwipeMixV2.Compose(ranked, ranked.ToDictionary(r => r.MediaId, r => index.Titles[r.MediaId].Genres), explore, count)
                .Select(p => new RecommendationV2(p.Score, p.Exploration, candidates[p.Score.MediaId])).ToList();

        if (o.UseHybridComposition)
            return HybridComposerV2.Compose(ranked, index, explore, id => candidates[id].HasFlag(CandidateSource.Popular), count)
                .Select(p => new RecommendationV2(p.Score, p.Exploration, candidates[p.Score.MediaId])).ToList();
        return RerankerV2.Compose(ranked, index, o.UseHomeExplorationSlot ? explore : new HashSet<string>(), profile.State != MatchState.NotEnoughEvidence, count)
            .Select(p => new RecommendationV2(p.Score, p.Exploration, candidates[p.Score.MediaId])).ToList();
    }
}
