using CineMatch.Application.Recommendations;

namespace CineMatch.UnitTests.Application;

public sealed class SimilarTitlesTests
{
    private static SimilarTitles.Candidate Candidate(int match, bool sameType, params string[] genres) =>
        new(new ScoredRecommendation(Guid.NewGuid(), match, MatchConfidence.Low, new RecommendationReason(ReasonKind.Popular, [], null)), genres, sameType);

    [Fact]
    public void Genre_overlap_dominates_and_unrelated_titles_are_dropped()
    {
        var twin = Candidate(70, true, "Bilim Kurgu", "Dram");
        var partial = Candidate(95, true, "Dram", "Komedi");
        var unrelated = Candidate(99, true, "Korku");

        var picks = SimilarTitles.Select(["Bilim Kurgu", "Dram"], [unrelated, partial, twin], 5);

        Assert.Equal([twin.Score.MediaId, partial.Score.MediaId], picks.Select(p => p.MediaId));
    }

    [Fact]
    public void Same_type_breaks_ties_and_results_are_deterministic_and_limited()
    {
        var movie = Candidate(80, true, "Suç");
        var show = Candidate(80, false, "Suç");
        var many = Enumerable.Range(0, 10).Select(i => Candidate(60 + i, i % 2 == 0, "Suç")).Append(movie).Append(show).ToList();

        var first = SimilarTitles.Select(["Suç"], many, 4);

        Assert.Equal(4, first.Count);
        Assert.Equal(first.Select(p => p.MediaId), SimilarTitles.Select(["Suç"], Enumerable.Reverse(many), 4).Select(p => p.MediaId));
        Assert.Equal(1.0, SimilarTitles.GenreSimilarity(["Suç", "Dram"], ["Dram", "Suç", "Gizem"]));
        Assert.Empty(SimilarTitles.Select([], many, 4));
    }
}
