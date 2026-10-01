using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;

namespace CineMatch.UnitTests.Application;

/// <summary>
/// Shadow pipeline: candidate generation, saturation, re-ranking, exploration. Tests of the 13B.2 composition run on the
/// <see cref="EngineV2Options.Phase13B2"/> preset (the current default is the 13B.3 hybrid, see HybridComposerV2Tests);
/// cross-cutting invariants run on every generation.
/// </summary>
public sealed class RecommenderV2Tests
{
    private static readonly DateTime Now = new(2026, 9, 25, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string[] GenreNames = ["Dram", "Komedi", "Aksiyon", "Korku", "Belgesel", "Western", "Müzik", "Savaş"];

    /// <summary>600 titles, 60 directors × 10 titles spread over the popularity range, 8 genres.</summary>
    private static readonly List<TitleFeatures> Catalog = Enumerable.Range(0, 600).Select(i => new TitleFeatures(
        Id(i), i % 5 == 0 ? MediaType.TvShow : MediaType.Movie,
        [GenreNames[i % 8], GenreNames[(i / 8 + 1) % 8]],
        [Director(i % 60)], [Person(i % 97), Person(i % 89)],
        1970 + i % 50, i % 7 == 0 ? "ko" : "en", 80 + i % 90,
        6.0m + i * 7 % 30 / 10m, null, 1000.0 / (1 + i))).ToList();

    private static Guid Id(int i) => new($"00000000-0000-0000-0000-{i:D12}");
    private static Guid Director(int d) => new($"00000000-0000-0000-0001-{d:D12}");
    private static Guid Person(int p) => new($"00000000-0000-0000-0002-{p:D12}");

    private static RecommenderV2 Pipeline(EngineV2Options? options = null) =>
        new(CatalogIndexV2.Build(Catalog, [], options ?? EngineV2Options.Phase13B2));

    private static UserStateV2 User(params (int Title, Action<UserMediaInteraction> Act)[] actions)
    {
        var states = new Dictionary<Guid, UserMediaInteraction>();
        foreach (var (title, act) in actions)
        {
            if (!states.TryGetValue(Id(title), out var s)) states[Id(title)] = s = UserMediaInteraction.Start(Guid.Empty, Id(title));
            act(s);
        }
        return UserStateV2.From(states.Values, states.Values.SelectMany(s => s.PendingEvents), "user");
    }

    private static Action<UserMediaInteraction> Like(int hoursAgo = 1) => s => s.React(Reaction.Like, InteractionSource.Detail, Now.AddHours(-hoursAgo));
    private static Action<UserMediaInteraction> Skip(int hoursAgo) => s => s.Skip(InteractionSource.Swipe, Now.AddHours(-hoursAgo));

    [Fact]
    public void Saturation_is_linear_up_to_the_knee_and_concave_beyond()
    {
        var o = EngineV2Options.Default;
        Assert.Equal(5, TasteProfileV2.Saturate(5, o));
        Assert.Equal(o.ConfidentEvidence, TasteProfileV2.Saturate(o.ConfidentEvidence, o));
        Assert.True(TasteProfileV2.Saturate(300, o) < 60);
        Assert.True(TasteProfileV2.Saturate(300, o) - TasteProfileV2.Saturate(290, o) < TasteProfileV2.Saturate(30, o) - TasteProfileV2.Saturate(20, o));
    }

    [Fact]
    public void Saturation_leaves_a_five_signal_profile_untouched()
    {
        var user = User(Enumerable.Range(0, 5).Select(i => (i * 8 + 3, Like())).ToArray());
        var on = Pipeline().Profile(user, Now);
        var off = Pipeline(EngineV2Options.Phase13B2 with { UseSaturation = false }).Profile(user, Now);
        Assert.Equal(off.Genres.Affinity("Korku"), on.Genres.Affinity("Korku"), 12);
        Assert.Equal(off.Directors.Affinity(Director(3)), on.Directors.Affinity(Director(3)), 12);
    }

    [Fact]
    public void A_liked_director_brings_titles_from_outside_the_popular_head()
    {
        // Director 7 made titles 7, 67, 127, …, 547: most lie far outside the 250 most popular.
        var user = User((7, Like(4)), (67, Like(3)), (127, Like(2)), (187, Like(1)));
        var pipeline = Pipeline();
        var candidates = CandidateGeneratorV2.Generate(pipeline.Index, pipeline.Profile(user, Now), user, Now);

        var tail = Enumerable.Range(0, 10).Select(k => Id(7 + 60 * k)).Where(id => pipeline.Index.PopularityRank[id] > 300).ToList();
        Assert.NotEmpty(tail);
        Assert.All(tail, id => Assert.True(candidates.TryGetValue(id, out var s) && s.HasFlag(CandidateSource.Director)));
        Assert.DoesNotContain(Id(7), candidates.Keys.Where(id => candidates[id] == CandidateSource.Director)); // liked titles don't spend the budget
        Assert.InRange(candidates.Count, 250, 1200);
    }

    [Fact]
    public void Without_candidate_generation_the_pool_is_the_fixed_popular_500()
    {
        var pipeline = Pipeline(EngineV2Options.Phase13B2 with { UseCandidateGeneration = false, UseDiversityRerank = false, UseExploration = false, UseTasteSlot = false });
        var forYou = pipeline.Recommend(User(), SurfaceV2.ForYou, 1000, Now);
        Assert.Equal(RecommenderV2.FixedPoolSize, forYou.Count);
        Assert.All(forYou, r => Assert.True(pipeline.Index.PopularityRank[r.Score.MediaId] <= RecommenderV2.FixedPoolSize));
    }

    public static IEnumerable<object[]> Generations() =>
    [
        [EngineV2Options.Phase13B1],
        [EngineV2Options.Phase13B2],
        [EngineV2Options.Default],
    ];

    [Theory]
    [MemberData(nameof(Generations))]
    public void A_title_skipped_three_times_is_never_a_candidate_on_any_surface(EngineV2Options options)
    {
        var pipeline = Pipeline(options);
        var target = pipeline.Recommend(User((20, Like())), SurfaceV2.Home, 1, Now)[0].Score.MediaId;
        var index = Catalog.FindIndex(t => t.MediaId == target);
        var user = User((20, Like()), (index, Skip(30 * 24)), (index, Skip(29 * 24)), (index, Skip(28 * 24)));
        foreach (var surface in Enum.GetValues<SurfaceV2>())
            Assert.DoesNotContain(target, pipeline.Recommend(user, surface, 200, Now).Select(r => r.Score.MediaId));
    }

    [Theory]
    [InlineData(HomeExclusionMode.Current, false)]
    [InlineData(HomeExclusionMode.Legacy, true)]
    public void Home_hides_liked_titles_under_the_current_rule_only(HomeExclusionMode mode, bool likedTitleStillShown)
    {
        var options = EngineV2Options.Default with { HomeExclusion = mode };
        var pipeline = Pipeline(options);
        var target = pipeline.Recommend(User(), SurfaceV2.Home, 1, Now)[0].Score.MediaId;
        var index = Catalog.FindIndex(t => t.MediaId == target);
        var user = User((index, Like()));

        Assert.Equal(likedTitleStillShown, pipeline.Recommend(user, SurfaceV2.Home, 200, Now).Any(r => r.Score.MediaId == target));
        // The rule is Home's: "Sana özel" still lists it.
        Assert.Contains(pipeline.Recommend(user, SurfaceV2.ForYou, 600, Now), r => r.Score.MediaId == target);
    }

    [Fact]
    public void The_daily_seed_is_stable_within_a_day_and_changes_across_days()
    {
        Assert.Equal(CandidateGeneratorV2.DailySeed("u", Now), CandidateGeneratorV2.DailySeed("u", Now.AddHours(5)));
        Assert.NotEqual(CandidateGeneratorV2.DailySeed("u", Now), CandidateGeneratorV2.DailySeed("u", Now.AddDays(1)));
        Assert.NotEqual(CandidateGeneratorV2.DailySeed("u", Now), CandidateGeneratorV2.DailySeed("v", Now));
    }

    [Fact]
    public void Re_ranking_caps_a_primary_genre_at_half_of_the_top_ten()
    {
        // A pure horror fan: without re-ranking the top ten is mostly horror.
        var user = User(Enumerable.Range(0, 40).Select(i => (i * 8 + 3, Like(i + 1))).ToArray());
        int MaxShare(RecommenderV2 p) => p.Recommend(user, SurfaceV2.Home, 10, Now)
            .GroupBy(r => Catalog.First(t => t.MediaId == r.Score.MediaId).Genres[0]).Max(g => g.Count());
        Assert.True(MaxShare(Pipeline(EngineV2Options.Phase13B2 with { UseDiversityRerank = false, UseExploration = false, UseTasteSlot = false })) > 5);
        Assert.True(MaxShare(Pipeline()) <= 5);
    }

    [Fact]
    public void Exploration_keeps_going_for_a_heavy_user_and_is_flagged()
    {
        // Heavy and broad: every genre touched, some much less than their catalog share.
        var user = User(Enumerable.Range(0, 300).Where(i => i % 8 < 6 || i % 40 == 6).Select(i => (i, Like(i + 1))).ToArray());
        var home = Pipeline().Recommend(user, SurfaceV2.Home, 20, Now);
        Assert.Contains(home, r => r.Exploration);
        Assert.Equal(9, home.Select((r, i) => (r, i)).First(x => x.r.Exploration).i);
        Assert.DoesNotContain(Pipeline(EngineV2Options.Phase13B2 with { UseExploration = false }).Recommend(user, SurfaceV2.Home, 20, Now), r => r.Exploration);
    }

    [Fact]
    public void The_taste_slot_surfaces_the_strongest_personal_signal()
    {
        var user = User((7, Like(4)), (67, Like(3)), (127, Like(2)), (187, Like(1)));
        var home = Pipeline().Recommend(user, SurfaceV2.Home, 10, Now);
        var slot = Catalog.First(t => t.MediaId == home[4].Score.MediaId);
        Assert.Equal(Director(7), slot.Directors[0]);
    }

    [Theory]
    [MemberData(nameof(Generations))]
    public void The_pipeline_is_deterministic(EngineV2Options options)
    {
        var user = User((3, Like()), (11, Like()), (40, s => s.React(Reaction.Dislike, InteractionSource.Detail, Now.AddHours(-2))));
        foreach (var surface in Enum.GetValues<SurfaceV2>())
            Assert.Equal(Pipeline(options).Recommend(user, surface, 30, Now).Select(r => r.Score.MediaId), Pipeline(options).Recommend(user, surface, 30, Now).Select(r => r.Score.MediaId));
    }
}
