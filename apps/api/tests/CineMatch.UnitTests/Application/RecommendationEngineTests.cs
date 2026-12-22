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

    private static readonly Guid Ezel = Guid.NewGuid(), Cukur = Guid.NewGuid();

    private static TasteProfile LikesTurkishCrime(params LikedLink[] links) => TasteProfile.From(
        [new TasteSignal(Ezel, "Ezel", ["Suç", "Dram"], 1), new TasteSignal(Cukur, "Çukur", ["Suç", "Aksiyon"], 1)]).WithLinks(links);

    [Fact]
    public void What_people_who_liked_the_same_titles_liked_beats_a_better_rated_title_of_the_genre()
    {
        var similar = Candidate(7.6m, 10, "Suç", "Dram");
        var genreOnly = Candidate(8.6m, 100, "Suç", "Dram");
        var taste = LikesTurkishCrime(new LikedLink(Ezel, similar.MediaId, 3), new LikedLink(Cukur, similar.MediaId, 1));

        var ranked = _engine.Rank([genreOnly, similar], taste);

        Assert.Equal(similar.MediaId, ranked[0].MediaId);
        Assert.Equal(ReasonKind.BecauseYouLiked, ranked[0].Reason.Kind);
        Assert.Equal(["Çukur", "Ezel"], ranked[0].Reason.LikedTitles); // the closer link first
        Assert.Equal(ReasonKind.TasteMatch, ranked[1].Reason.Kind);
    }

    [Fact]
    public void Similarity_does_not_carry_a_poorly_rated_title_of_a_foreign_genre()
    {
        var junk = Candidate(5.0m, 1, "Animasyon");
        var good = Candidate(8.4m, 80, "Suç", "Dram");
        var ranked = _engine.Rank([junk, good], LikesTurkishCrime(new LikedLink(Ezel, junk.MediaId, 15)));
        Assert.Equal(good.MediaId, ranked[0].MediaId);
    }

    [Fact]
    public void Ninety_percent_needs_strong_similarity()
    {
        var perfectGenre = Candidate(9.5m, 100, "Suç");
        var close = Candidate(9.0m, 100, "Suç");
        var loves = TasteProfile.From(Enumerable.Range(0, 14).Select(i => new TasteSignal(i == 0 ? Ezel : i == 1 ? Cukur : Guid.NewGuid(), $"Suç {i}", ["Suç"], 1)));
        var taste = loves.WithLinks([new LikedLink(Ezel, close.MediaId, 1), new LikedLink(Cukur, close.MediaId, 1)]);

        var ranked = _engine.Rank([perfectGenre, close], taste);

        Assert.True(ranked.Single(r => r.MediaId == close.MediaId).MatchPercent >= 90);
        Assert.True(ranked.Single(r => r.MediaId == perfectGenre.MediaId).MatchPercent < 85);
    }

    [Fact]
    public void Only_likes_open_links()
    {
        var disliked = Guid.NewGuid();
        var taste = TasteProfile.From([new TasteSignal(disliked, "Joker", ["Suç"], 0), new TasteSignal(Ezel, "Ezel", ["Suç"], 1)]);
        Assert.Empty(taste.WithLinks([new LikedLink(disliked, Guid.NewGuid(), 1)]).Similar);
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
