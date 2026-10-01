using CineMatch.Application.Recommendations.V2;

namespace CineMatch.UnitTests.Recommendations;

public sealed class ShadowMetricsTests
{
    private static Guid[] Ids(params int[] n) => n.Select(i => new Guid($"00000000-0000-0000-0000-{i:D12}")).ToArray();

    [Fact]
    public void Identical_lists_overlap_fully_and_agree_on_order()
    {
        var c = ShadowMetrics.Compare(Ids(1, 2, 3, 4, 5), Ids(1, 2, 3, 4, 5));
        Assert.Equal(new ListComparison(5, 5, 1.0, 1.0), c);
    }

    [Fact]
    public void A_reversed_list_has_full_overlap_and_opposite_order()
    {
        var c = ShadowMetrics.Compare(Ids(1, 2, 3, 4, 5), Ids(5, 4, 3, 2, 1));
        Assert.Equal(1.0, c.Overlap);
        Assert.Equal(-1.0, c.RankCorrelation!.Value, 9);
    }

    [Fact]
    public void Overlap_is_relative_to_the_served_list_and_correlation_uses_the_shared_titles_order()
    {
        // Shared: 1, 3, 5 (in the same relative order in both lists) although positions differ and the shadow list has other titles between them.
        var c = ShadowMetrics.Compare(Ids(1, 2, 3, 4, 5), Ids(9, 1, 8, 3, 7, 5));
        Assert.Equal(5, c.K);
        Assert.Equal(3, c.Shared);
        Assert.Equal(0.6, c.Overlap, 9);
        Assert.Equal(1.0, c.RankCorrelation!.Value, 9);
    }

    [Fact]
    public void Disjoint_lists_and_too_few_shared_titles_have_no_correlation()
    {
        Assert.Equal(new ListComparison(3, 0, 0, null), ShadowMetrics.Compare(Ids(1, 2, 3), Ids(4, 5, 6)));
        var two = ShadowMetrics.Compare(Ids(1, 2, 3), Ids(2, 1, 9));
        Assert.Equal(2, two.Shared);
        Assert.Null(two.RankCorrelation);
    }

    [Fact]
    public void An_empty_served_list_compares_to_nothing()
    {
        Assert.Equal(new ListComparison(0, 0, 0, null), ShadowMetrics.Compare([], Ids(1, 2)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(49, 2)]
    [InlineData(50, 3)]
    [InlineData(2_000, 3)]
    public void Evidence_is_bucketed_so_nothing_identifies_a_person(int interactions, int bucket) =>
        Assert.Equal(bucket, ShadowMetrics.EvidenceBucket(interactions));

    [Fact]
    public void Spread_reports_min_median_max()
    {
        Assert.Null(ShadowMetrics.Spread([]));
        Assert.Equal((50, 70, 90), ShadowMetrics.Spread([90, 50, 70]));
    }
}
