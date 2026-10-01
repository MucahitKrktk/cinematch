using CineMatch.Application.Recommendations;

namespace CineMatch.UnitTests.Application;

public sealed class RecommendationEngineTests
{
    private readonly HeuristicRecommendationEngine _engine = new();

    private static RecommendationCandidate Candidate(decimal? rating, double popularity, params string[] genres) =>
        new(Guid.NewGuid(), rating, popularity, genres);

    private static TasteProfile Taste(params (string Title, double Weight, string[] Genres)[] signals) =>
        TasteProfile.From(signals.Select(s => new TasteSignal(Guid.NewGuid(), s.Title, s.Genres, s.Weight)));

    private static readonly TasteProfile LovesCrime = Taste(
        ("Se7en", 2, ["Suç", "Gizem", "Gerilim"]),
        ("Prisoners", 1, ["Dram", "Gerilim", "Suç"]),
        ("Zodiac", 1, ["Suç", "Gizem"]),
        ("Joker", 1, ["Suç", "Gerilim", "Dram"]),
        ("La La Land", -1.2, ["Komedi", "Dram", "Romantik"]),
        ("Past Lives", -1.2, ["Dram", "Romantik"]));

    [Fact]
    public void Without_taste_ranks_by_quality_with_popularity_as_tie_breaker()
    {
        var gem = Candidate(8.4m, 5, "Dram");
        var blockbuster = Candidate(7.0m, 100, "Aksiyon");
        var twin = Candidate(8.4m, 50, "Dram");

        var ranked = _engine.Rank([gem, blockbuster, twin], TasteProfile.Empty);

        Assert.Equal([twin.MediaId, gem.MediaId, blockbuster.MediaId], ranked.Select(r => r.MediaId));
        Assert.All(ranked, r => Assert.Equal(MatchConfidence.None, r.Confidence));
    }

    [Fact]
    public void Taste_lifts_liked_genres_above_better_rated_disliked_ones()
    {
        var thriller = Candidate(7.6m, 10, "Suç", "Gerilim");
        var romance = Candidate(8.2m, 10, "Romantik", "Dram");

        var ranked = _engine.Rank([romance, thriller], LovesCrime);

        Assert.Equal(thriller.MediaId, ranked[0].MediaId);
        Assert.True(ranked[0].MatchPercent > ranked[1].MatchPercent);
        Assert.Equal(MatchConfidence.Medium, ranked[0].Confidence);
    }

    [Fact]
    public void Explains_taste_matches_with_genres_and_a_similar_liked_title()
    {
        var candidate = Candidate(7.9m, 10, "Suç", "Gizem", "Gerilim");

        var reason = _engine.Rank([candidate], LovesCrime).Single().Reason;

        Assert.Equal(ReasonKind.TasteMatch, reason.Kind);
        Assert.Contains("Suç", reason.Genres);
        Assert.Equal("Se7en", reason.SimilarTitle);
    }

    [Fact]
    public void Falls_back_to_quality_reasons_without_signals()
    {
        var ranked = _engine.Rank([Candidate(8.5m, 10, "Dram"), Candidate(6.9m, 10, "Aksiyon")], TasteProfile.Empty);

        Assert.Equal(ReasonKind.HighlyRated, ranked[0].Reason.Kind);
        Assert.Equal(ReasonKind.Popular, ranked[1].Reason.Kind);
    }

    [Fact]
    public void Scoring_is_deterministic()
    {
        var candidates = Enumerable.Range(0, 20).Select(i => Candidate(6 + i % 4, i * 3, i % 2 == 0 ? "Suç" : "Dram")).ToList();

        var first = _engine.Rank(candidates, LovesCrime);
        var second = _engine.Rank(candidates.AsEnumerable().Reverse().ToList(), LovesCrime);

        static object Key(ScoredRecommendation r) =>
            (r.MediaId, r.MatchPercent, r.Confidence, r.Reason.Kind, string.Join('|', r.Reason.Genres), r.Reason.SimilarTitle);
        Assert.Equal(first.Select(Key), second.Select(Key));
    }

    [Fact]
    public void Match_percent_stays_within_bounds()
    {
        var ranked = _engine.Rank([Candidate(10m, 1000, "Suç"), Candidate(0m, 0, "Romantik"), Candidate(null, 0)], LovesCrime);

        Assert.All(ranked, r => Assert.InRange(r.MatchPercent, 1, 99));
    }

    [Fact]
    public void Empty_input_returns_empty() => Assert.Empty(_engine.Rank([], TasteProfile.Empty));

    [Fact]
    public void A_shared_popularity_ceiling_makes_scores_independent_of_the_candidate_set()
    {
        var title = Candidate(7.8m, 40, "Suç");
        var blockbuster = Candidate(7.0m, 900, "Aksiyon");

        var alone = _engine.Rank([title], LovesCrime, popularityCeiling: 900).Single();
        var withOthers = _engine.Rank([title, blockbuster], LovesCrime, popularityCeiling: 900).Single(r => r.MediaId == title.MediaId);

        Assert.Equal(alone.MatchPercent, withOthers.MatchPercent);
    }
}
