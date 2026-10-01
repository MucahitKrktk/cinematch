using CineMatch.Application.Recommendations;
using CineMatch.Application.Swipe;

namespace CineMatch.UnitTests.Application;

public sealed class SwipeMixTests
{
    private static readonly RecommendationReason Reason = new(ReasonKind.Popular, [], null);

    private static (List<ScoredRecommendation> Ranked, Dictionary<Guid, IReadOnlyList<string>> Genres) Catalog(params string[] primaryGenres)
    {
        var ranked = primaryGenres.Select((_, i) => new ScoredRecommendation(Guid.NewGuid(), 99 - i, MatchConfidence.Low, Reason)).ToList();
        var genres = ranked.Zip(primaryGenres).ToDictionary(x => x.First.MediaId, x => (IReadOnlyList<string>)[x.Second]);
        return (ranked, genres);
    }

    private static readonly TasteProfile LikesCrime =
        TasteProfile.From([new TasteSignal(Guid.NewGuid(), "X", ["Suç"], 2), new TasteSignal(Guid.NewGuid(), "Y", ["Suç"], 1)]);

    [Fact]
    public void Caps_cards_per_primary_genre_for_diversity()
    {
        var (ranked, genres) = Catalog("Suç", "Suç", "Suç", "Suç", "Suç", "Dram", "Dram", "Komedi");

        var picks = SwipeMix.Compose(ranked, genres, TasteProfile.Empty, 6);

        Assert.Equal(6, picks.Count);
        Assert.Equal(SwipeMix.MaxPerPrimaryGenre, picks.Count(p => genres[p.Score.MediaId][0] == "Suç"));
        Assert.Equal(picks.Count, picks.Select(p => p.Score.MediaId).Distinct().Count());
    }

    [Fact]
    public void Inserts_exploration_from_unexplored_genres_once_taste_exists()
    {
        var (ranked, genres) = Catalog("Suç", "Suç", "Suç", "Dram", "Western", "Suç");

        var picks = SwipeMix.Compose(ranked, genres, LikesCrime, 4);

        var explored = Assert.Single(picks, p => p.Exploration);
        Assert.Equal(3, picks.ToList().IndexOf(explored));
        Assert.Equal("Dram", genres[explored.Score.MediaId][0]);
    }

    [Fact]
    public void No_exploration_without_signals_and_relaxes_cap_for_narrow_catalogs()
    {
        var (ranked, genres) = Catalog("Suç", "Suç", "Suç", "Suç", "Suç");

        var picks = SwipeMix.Compose(ranked, genres, TasteProfile.Empty, 5);

        Assert.Equal(5, picks.Count);
        Assert.DoesNotContain(picks, p => p.Exploration);
    }

    [Fact]
    public void Composition_is_deterministic()
    {
        var (ranked, genres) = Catalog("Suç", "Dram", "Western", "Suç", "Komedi", "Dram", "Suç", "Belgesel");

        Assert.Equal(
            SwipeMix.Compose(ranked, genres, LikesCrime, 6).Select(p => p.Score.MediaId),
            SwipeMix.Compose(ranked, genres, LikesCrime, 6).Select(p => p.Score.MediaId));
    }
}
