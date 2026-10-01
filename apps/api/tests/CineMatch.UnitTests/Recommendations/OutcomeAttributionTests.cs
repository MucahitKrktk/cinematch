using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;

namespace CineMatch.UnitTests.Recommendations;

/// <summary>Phase 13D: outcome attribution windows, eligibility, exposure labelling and paired moments.</summary>
public sealed class OutcomeAttributionTests
{
    private static readonly DateTime T0 = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime AsOf = T0.AddDays(30);
    private static readonly Guid User = new("aaaaaaaa-0000-0000-0000-000000000001");
    private static Guid Media(int i) => new($"00000000-0000-0000-0000-{i:D12}");

    private static ListedItem V1(int media, int position = 1, RecommendationSurface surface = RecommendationSurface.Home, DateTime? at = null) =>
        new(User, Media(media), surface, position, at ?? T0, "v1", 80);

    private static ListedItem V2(int media, int position = 1, RecommendationSurface surface = RecommendationSurface.Home, DateTime? at = null) =>
        new(User, Media(media), surface, position, at ?? T0, "v2-b3");

    private static InteractionRow Ev(int media, InteractionType type, TimeSpan after, InteractionSource source = InteractionSource.Home) =>
        new(User, Media(media), type, source, T0 + after);

    private static OutcomeGroup Group(OutcomeReport r, string engine, string subset, string surface = "All") =>
        r.Groups.Single(g => g.Engine == engine && g.Subset == subset && g.Surface == surface);

    private static OutcomeReport Build(IReadOnlyList<ListedItem> served, IReadOnlyList<ListedItem> shadow, IReadOnlyList<InteractionRow> events, double hours = 24, int minSample = 1) =>
        OutcomeAttribution.Build(served, shadow, events, TimeSpan.FromHours(hours), AsOf, minSample);

    [Fact]
    public void An_outcome_counts_only_strictly_after_the_moment_and_inside_the_window()
    {
        var served = new[] { V1(1), V1(2), V1(3), V1(4) };
        var events = new[]
        {
            Ev(1, InteractionType.Liked, TimeSpan.FromHours(3)),                       // inside
            Ev(2, InteractionType.Liked, TimeSpan.FromHours(30)),                      // after the 24 h window
            Ev(3, InteractionType.Liked, TimeSpan.Zero),                               // at the moment itself: not after
            Ev(4, InteractionType.Liked, TimeSpan.FromHours(24)),                      // on the window edge: inside
        };

        var g = Group(Build(served, [], events), "v1", "all");

        Assert.Equal(4, g.Eligible);
        Assert.Equal(2, g.Liked.Count);
    }

    [Fact]
    public void Titles_the_user_already_had_a_state_on_are_excluded_not_counted_as_outcomes()
    {
        var served = new[] { V1(1), V1(2), V1(3) };
        var events = new[]
        {
            Ev(1, InteractionType.Liked, TimeSpan.FromDays(-3)),              // liked before it was shown, then again after
            Ev(1, InteractionType.Liked, TimeSpan.FromHours(1)),
            Ev(2, InteractionType.Skipped, TimeSpan.FromDays(-1)),            // a skip is not a state
            Ev(2, InteractionType.Liked, TimeSpan.FromHours(2)),
            Ev(3, InteractionType.WatchlistAdded, TimeSpan.FromDays(-2)),
        };

        var report = Build(served, [], events);
        var g = Group(report, "v1", "all");

        Assert.Equal((2, 1), (g.Ineligible, g.Eligible));
        Assert.Equal(1, g.Liked.Count);   // only title 2
        Assert.Equal((2, 3), (report.ServedItemsBeforeImpression, report.ServedItems));
    }

    [Fact]
    public void Items_whose_window_is_still_open_are_immature()
    {
        var recent = new ListedItem(User, Media(1), RecommendationSurface.Home, 1, AsOf.AddHours(-2), "v1");
        var g = Group(Build([recent], [], [new InteractionRow(User, Media(1), InteractionType.Liked, InteractionSource.Home, AsOf.AddHours(-1))]), "v1", "all");
        Assert.Equal((1, 0, 0), (g.Immature, g.Eligible, g.Liked.Count));
    }

    [Fact]
    public void Dislikes_watchlist_swipe_actions_and_time_to_first_outcome_are_measured()
    {
        var served = new[] { V1(1), V1(2), V1(3), V1(4) };
        var events = new[]
        {
            Ev(1, InteractionType.Liked, TimeSpan.FromHours(2), InteractionSource.Swipe),
            Ev(2, InteractionType.Disliked, TimeSpan.FromHours(4), InteractionSource.Swipe),
            Ev(3, InteractionType.WatchlistAdded, TimeSpan.FromHours(6)),
            Ev(3, InteractionType.Liked, TimeSpan.FromHours(10)),
        };

        var g = Group(Build(served, [], events), "v1", "all");

        Assert.Equal((2, 1, 1), (g.Liked.Count, g.Disliked.Count, g.Watchlisted.Count));
        Assert.Equal((1, 1), (g.SwipeLiked.Count, g.SwipeDisliked.Count));
        Assert.Equal(3, g.AnyOutcome.Count); // titles 1, 2, 3; title 4 had nothing
        Assert.Equal(4.0, g.HoursToFirstOutcome.P50!.Value, 9); // median of the first outcomes: 2, 4 and 6 h
    }

    [Fact]
    public void Shadow_suggestions_are_labelled_unexposed_and_compared_only_at_paired_moments()
    {
        var served = new[] { V1(1, 1), V1(2, 2) };
        var shadow = new[] { V2(2, 1), V2(3, 2) };
        var other = new ListedItem(User, Media(9), RecommendationSurface.Swipe, 1, T0.AddHours(1), "v2-b3"); // a shadow moment with no served twin
        var events = new[]
        {
            Ev(1, InteractionType.Liked, TimeSpan.FromHours(1)),   // V1-only title
            Ev(2, InteractionType.Liked, TimeSpan.FromHours(2)),   // shared
            Ev(3, InteractionType.Liked, TimeSpan.FromHours(3)),   // V2-only (never shown)
            Ev(9, InteractionType.Liked, TimeSpan.FromHours(5)),
        };

        var report = Build(served, [.. shadow, other], events);

        Assert.Equal((1, 1, 2), (report.PairedMoments, report.ServedMoments, report.ShadowMoments));
        Assert.True(Group(report, "v1", "all").Exposed);
        Assert.False(Group(report, "v2-b3", "paired-moments").Exposed);
        Assert.Equal(1, Group(report, "v2-b3", "only").Eligible);      // title 3
        Assert.Equal(1, Group(report, "v2-b3", "only").Liked.Count);
        Assert.Equal(1, Group(report, "v1", "only").Liked.Count);      // title 1
        Assert.Equal(1, Group(report, "both", "shared").Liked.Count);  // title 2
        Assert.Equal(2, Group(report, "v2-b3", "paired-moments").Listed); // the unpaired Swipe moment is not in the comparison
    }

    [Fact]
    public void Rates_are_withheld_below_the_minimum_sample()
    {
        var served = Enumerable.Range(1, 10).Select(i => V1(i)).ToList();
        var g = Group(Build(served, [], [Ev(1, InteractionType.Liked, TimeSpan.FromHours(1))], minSample: 30), "v1", "all");
        Assert.Equal(10, g.Eligible);
        Assert.Null(g.Liked.Rate);
        Assert.False(g.Liked.Sufficient);
    }

    [Fact]
    public void Surfaces_are_reported_separately()
    {
        var served = new[] { V1(1, surface: RecommendationSurface.Home), V1(2, surface: RecommendationSurface.Swipe, at: T0.AddHours(1)) };
        var events = new[] { new InteractionRow(User, Media(2), InteractionType.Liked, InteractionSource.Swipe, T0.AddHours(2)) };
        var report = Build(served, [], events);
        Assert.Equal(0, Group(report, "v1", "all", "Home").Liked.Count);
        Assert.Equal(1, Group(report, "v1", "all", "Swipe").Liked.Count);
        Assert.Equal(1, Group(report, "v1", "all").Liked.Count);
    }
}
