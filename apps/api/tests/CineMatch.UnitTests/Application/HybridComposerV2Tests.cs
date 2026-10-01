using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;

namespace CineMatch.UnitTests.Application;

/// <summary>Phase 13B.3: slot-based final composition, relevance floor, core-scale ranking and the generation presets.</summary>
public sealed class HybridComposerV2Tests
{
    private static Guid Id(int i) => new($"00000000-0000-0000-0000-{i:D12}");

    /// <summary>
    /// 40 titles ranked by score 10.0, 9.9, … (median = title 20 → relative relevance rr = 1 − 0.05·i).
    /// Titles 0–5 are genre "A", 6–10 "B", the rest cycle through C–E; distinct directors.
    /// </summary>
    private static (List<TitleFeatures> Titles, List<ScoredTitleV2> Ranked) Fixture(Func<int, string>? genre = null)
    {
        genre ??= i => i <= 5 ? "A" : i <= 10 ? "B" : "CDE"[i % 3].ToString();
        var titles = Enumerable.Range(0, 40).Select(i => new TitleFeatures(Id(i), MediaType.Movie, [genre(i)], [Id(1000 + i)], [Id(2000 + i)],
            2000, "en", 100, 7m, null, 100 - i)).ToList();
        var ranked = titles.Select((t, i) => new ScoredTitleV2(t.MediaId, 10 - 0.1 * i, 0.5, 0.1, default, 0.8, MatchState.Confident, 55)).ToList();
        return (titles, ranked);
    }

    private static CatalogIndexV2 Index(List<TitleFeatures> titles, EngineV2Options? options = null) => CatalogIndexV2.Build(titles, [], options ?? EngineV2Options.Default);

    [Theory]
    [InlineData("RRRDRRRDR")]
    [InlineData("RRRDRRRDRX")]
    [InlineData("rrrdrrrdre")]
    public void The_slot_pattern_must_be_ten_of_R_D_E(string pattern)
    {
        var (titles, ranked) = Fixture();
        Assert.Throws<ArgumentException>(() => HybridComposerV2.Compose(ranked, Index(titles, EngineV2Options.Default with { SlotPattern = pattern }), new HashSet<string>(), 10));
    }

    [Fact]
    public void Relevance_slots_follow_the_ranking_and_the_exploration_slot_is_last_in_the_block()
    {
        var (titles, ranked) = Fixture();
        var picks = HybridComposerV2.Compose(ranked, Index(titles), new HashSet<string> { "E" }, 10);

        Assert.Equal(10, picks.Count);
        Assert.Equal([Id(0), Id(1), Id(2), Id(3), Id(4)], picks.Take(5).Select(p => p.Score.MediaId)); // the first five positions are relevance-only
        Assert.True(picks[9].Exploration);
        Assert.Equal("E", titles.First(t => t.MediaId == picks[9].Score.MediaId).Genres[0]);
        Assert.Equal(1, picks.Count(p => p.Exploration));
    }

    [Fact]
    public void A_diversity_slot_takes_a_dissimilar_title_but_only_from_the_relevance_floor_set()
    {
        var (titles, ranked) = Fixture();
        var picks = HybridComposerV2.Compose(ranked, Index(titles), new HashSet<string>(), 10);

        // Position 6 (index 5) is a diversity slot: after five "A" titles (the cap is reached) the first "B" title (rr = 0.7) wins.
        Assert.Equal(Id(6), picks[5].Score.MediaId);
        // Every diversity pick (positions 6 and 8) has rr ≥ 0.5 ⇔ title index ≤ 10.
        foreach (var slot in new[] { 5, 7 })
            Assert.True(ranked.FindIndex(r => r.MediaId == picks[slot].Score.MediaId) <= 10);
    }

    [Fact]
    public void Without_the_relevance_floor_a_diversity_slot_may_pick_a_weak_candidate()
    {
        // Everything relevant is one genre; the only different genre sits far below the floor. A diversity-heavy trade-off
        // (λ = 0.1) makes the weak title the MMR favourite, so only the floor keeps it out.
        var (titles, ranked) = Fixture(i => i == 35 ? "Z" : "A");
        var early = EngineV2Options.Default with { SlotPattern = "RDRRRRRRRE", DiversityLambda = 0.1 };
        var withFloor = HybridComposerV2.Compose(ranked, Index(titles, early), new HashSet<string>(), 2);
        var withoutFloor = HybridComposerV2.Compose(ranked, Index(titles, early with { UseRelevanceFloor = false }), new HashSet<string>(), 2);

        Assert.DoesNotContain(withFloor, p => p.Score.MediaId == Id(35));
        Assert.Equal(Id(35), withoutFloor[1].Score.MediaId);
    }

    [Fact]
    public void A_tail_candidate_needs_the_tail_floor_to_take_a_relevance_slot()
    {
        // The five best-scoring titles are long-tail (rr 1.00, 0.95, 0.90, 0.85, 0.80); the floor is 0.9.
        var (titles, ranked) = Fixture();
        var tail = Enumerable.Range(0, 5).Select(Id).ToHashSet();
        var options = EngineV2Options.Default with { TailRelevanceFloor = 0.9 };

        var laned = HybridComposerV2.Compose(ranked, Index(titles, options), new HashSet<string>(), id => !tail.Contains(id), 5).Select(p => p.Score.MediaId).ToList();
        Assert.Equal([Id(0), Id(1), Id(2)], laned.Take(3));       // rr ≥ 0.9: strong tail candidates still qualify
        Assert.DoesNotContain(Id(3), laned);                      // rr 0.85 < 0.9: displaced by head candidates
        Assert.DoesNotContain(Id(4), laned);

        var unfloored = HybridComposerV2.Compose(ranked, Index(titles, options with { UseRelevanceFloor = false }), new HashSet<string>(), id => !tail.Contains(id), 5).Select(p => p.Score.MediaId);
        Assert.Equal([Id(0), Id(1), Id(2), Id(3), Id(4)], unfloored);
    }

    [Fact]
    public void By_default_only_the_single_strongest_candidate_may_be_a_tail_title_in_a_relevance_slot()
    {
        var (titles, ranked) = Fixture();
        var tail = Enumerable.Range(0, 3).Select(Id).ToHashSet(); // the three best-scoring titles are long-tail
        var picks = HybridComposerV2.Compose(ranked, Index(titles), new HashSet<string>(), id => !tail.Contains(id), 3).Select(p => p.Score.MediaId).ToList();
        Assert.Equal([Id(0), Id(3), Id(4)], picks); // rr = 1 qualifies; the tail runners-up wait for the D/E slots
    }

    [Fact]
    public void The_tail_fills_the_list_when_the_head_is_exhausted()
    {
        var (titles, ranked) = Fixture();
        var head = Enumerable.Range(0, 3).Select(Id).ToHashSet(); // only three head candidates exist
        var picks = HybridComposerV2.Compose(ranked, Index(titles, EngineV2Options.Default with { TailRelevanceFloor = 1.0 }), new HashSet<string>(), head.Contains, 10);
        Assert.Equal(10, picks.Count);
    }

    [Fact]
    public void Exploration_needs_to_beat_a_typical_candidate()
    {
        // The only under-explored title is below the median (title 30: rr < 0): it is never shown as exploration.
        var (titles, ranked) = Fixture(i => i == 30 ? "E" : i % 2 == 0 ? "A" : "B");
        var strict = HybridComposerV2.Compose(ranked, Index(titles), new HashSet<string> { "E" }, 10);
        Assert.DoesNotContain(strict, p => p.Exploration);
        Assert.DoesNotContain(strict, p => p.Score.MediaId == Id(30));

        var loose = HybridComposerV2.Compose(ranked, Index(titles, EngineV2Options.Default with { UseRelevanceFloor = false }), new HashSet<string> { "E" }, 10);
        Assert.Equal(Id(30), loose[9].Score.MediaId);
        Assert.True(loose[9].Exploration);
    }

    [Fact]
    public void A_primary_genre_never_fills_more_than_half_of_a_block()
    {
        var (titles, ranked) = Fixture(i => i < 25 ? "A" : "B");
        var picks = HybridComposerV2.Compose(ranked, Index(titles), new HashSet<string>(), 20);
        foreach (var block in picks.Chunk(10))
            Assert.All(block.GroupBy(p => titles.First(t => t.MediaId == p.Score.MediaId).Genres[0]), g => Assert.True(g.Count() <= 5));
    }

    [Fact]
    public void Switching_a_slot_kind_off_turns_it_into_a_relevance_slot()
    {
        var (titles, ranked) = Fixture(i => i is 0 or 1 or 2 or 5 ? "A" : i is 6 ? "C" : "B");
        var explore = new HashSet<string> { "E" };
        var withDiversity = HybridComposerV2.Compose(ranked, Index(titles), explore, 10);
        var noDiversity = HybridComposerV2.Compose(ranked, Index(titles, EngineV2Options.Default with { UseDiversitySlot = false }), explore, 10);
        var noExploration = HybridComposerV2.Compose(ranked, Index(titles, EngineV2Options.Default with { UseExplorationSlot = false }), new HashSet<string> { "CDE" }, 10);

        Assert.Equal(Id(6), withDiversity[5].Score.MediaId); // the dissimilar "C" title
        Assert.Equal(Id(5), noDiversity[5].Score.MediaId);   // the diversity slot is now plain relevance
        Assert.DoesNotContain(noExploration, p => p.Exploration);
    }

    [Fact]
    public void The_composition_is_deterministic_and_never_repeats_a_title()
    {
        var (titles, ranked) = Fixture();
        var index = Index(titles);
        var first = HybridComposerV2.Compose(ranked, index, new HashSet<string> { "E" }, 30);
        var second = HybridComposerV2.Compose(ranked, index, new HashSet<string> { "E" }, 30);
        Assert.Equal(first.Select(p => p.Score.MediaId), second.Select(p => p.Score.MediaId));
        Assert.Equal(first.Count, first.Select(p => p.Score.MediaId).Distinct().Count());
    }

    [Fact]
    public void Long_tail_candidates_do_not_rescale_the_scores_of_core_candidates()
    {
        var core = Enumerable.Range(0, 60).Select(i => new TitleFeatures(Id(i), MediaType.Movie, [i % 2 == 0 ? "A" : "B"], [Id(1000 + i)], [Id(2000 + i)],
            2000, "en", 100, 6m + i % 30 / 10m, null, 100 - i)).ToList();
        var tail = Enumerable.Range(100, 200).Select(i => new TitleFeatures(Id(i), MediaType.Movie, ["A"], [Id(1000 + i)], [Id(2000 + i)],
            1990, "en", 100, 9m, null, 1)).ToList();
        var everything = core.Concat(tail).ToList();
        var stats = CatalogStatsV2.Build(everything, EngineV2Options.Default);
        var liked = core.Take(6).Select(t => new TitleSignal(t.MediaId, 1.0, new DateTime(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc))).ToList();
        var profile = TasteProfileV2.Build(liked, everything.ToDictionary(t => t.MediaId), stats, new DateTime(2026, 9, 25, 12, 0, 0, DateTimeKind.Utc));
        var engine = new ContentEngineV2();
        var coreIds = core.Select(t => t.MediaId).ToHashSet();

        double ScoreOfCore(IEnumerable<TitleFeatures> candidates, bool coreScale) =>
            engine.Rank(candidates, profile, stats, coreScale ? coreIds.Contains : null).First(r => r.MediaId == Id(40)).Score;

        Assert.Equal(ScoreOfCore(core, coreScale: true), ScoreOfCore(everything, coreScale: true), 12);
        Assert.NotEqual(ScoreOfCore(core, coreScale: false), ScoreOfCore(everything, coreScale: false));
    }

    [Fact]
    public void The_generation_presets_differ_only_in_the_documented_parts()
    {
        var b3 = EngineV2Options.Default;
        var b2 = EngineV2Options.Phase13B2;
        var b1 = EngineV2Options.Phase13B1;

        Assert.True(b3.UseHybridComposition && b3.UseCoreScale);
        Assert.Equal(b3 with { UseHybridComposition = false, UseCoreScale = false, HomeExclusion = HomeExclusionMode.Legacy }, b2);
        Assert.Equal(b3 with { HomeExclusion = HomeExclusionMode.Legacy }, EngineV2Options.Phase13B3Legacy);
        Assert.Equal(HomeExclusionMode.Current, b3.HomeExclusion);
        Assert.False(b1.UseCandidateGeneration || b1.UseSaturation || b1.UseDiversityRerank || b1.UseTasteSlot || b1.UseHomeExplorationSlot || b1.UsePopularityCredibility);
        Assert.True(b1.UseExploration); // 13B.1's swipe still explored
    }
}
