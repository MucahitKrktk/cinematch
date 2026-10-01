using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;

namespace CineMatch.UnitTests.Recommendations;

/// <summary>Phase 13D: data quality, log replay, the calibration dataset and the go / no-go criteria.</summary>
public sealed class ValidationSupportTests
{
    private static readonly DateTime T0 = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid User = new("aaaaaaaa-0000-0000-0000-000000000001");
    private static Guid Media(int i) => new($"00000000-0000-0000-0000-{i:D12}");
    private static InteractionRow Ev(int media, InteractionType type, TimeSpan at, InteractionSource source = InteractionSource.Detail) => new(User, Media(media), type, source, T0 + at);

    // ---------- replay ----------

    [Fact]
    public void Replay_applies_the_domain_rules_and_ignores_the_future()
    {
        var events = new[]
        {
            Ev(1, InteractionType.WatchlistAdded, TimeSpan.FromHours(1)),
            Ev(1, InteractionType.Watched, TimeSpan.FromHours(2)),        // watching leaves the watchlist
            Ev(2, InteractionType.Favorited, TimeSpan.FromHours(3)),      // favorite implies like
            Ev(2, InteractionType.Liked, TimeSpan.FromHours(3)),          // the log also holds the like: replay stays idempotent
            Ev(3, InteractionType.Liked, TimeSpan.FromHours(4)),
            Ev(3, InteractionType.ReactionCleared, TimeSpan.FromHours(5)),
            Ev(4, InteractionType.Disliked, TimeSpan.FromHours(9)),       // after the cut-off
        };

        var states = InteractionReplay.StatesBefore(events, T0 + TimeSpan.FromHours(6));

        Assert.True(states[Media(1)].IsWatched);
        Assert.False(states[Media(1)].InWatchlist);
        Assert.True(states[Media(2)].IsFavorite);
        Assert.Equal(Reaction.Like, states[Media(2)].Reaction);
        Assert.Equal(Reaction.None, states[Media(3)].Reaction);
        Assert.False(states.ContainsKey(Media(4)));
    }

    [Fact]
    public void Replay_cutoff_is_strictly_before_the_moment()
    {
        var events = new[] { Ev(1, InteractionType.Liked, TimeSpan.FromHours(2)) };
        Assert.Empty(InteractionReplay.StatesBefore(events, T0 + TimeSpan.FromHours(2)));
        Assert.Single(InteractionReplay.StatesBefore(events, T0 + TimeSpan.FromHours(2) + TimeSpan.FromTicks(1)));
    }

    // ---------- data quality ----------

    private static (IReadOnlyList<ListedItem> Served, OutcomeReport Outcomes, ShadowAnalyticsReport Analytics) Fixture(int lists, bool duplicate, HealthRow[]? health = null)
    {
        var served = Enumerable.Range(0, lists).SelectMany(l => Enumerable.Range(1, 10).Select(p =>
            new ListedItem(Guid.NewGuid(), Media(p), RecommendationSurface.Home, p, T0.AddMinutes(l), "v1"))).ToList();
        if (duplicate) served.Add(served[0]);
        var outcomes = OutcomeAttribution.Build(served, [], [], TimeSpan.FromHours(24), T0.AddDays(10), 30);
        return (served, outcomes, ShadowAnalytics.Build([], health ?? [], 30));
    }

    private static HealthRow Healthy(int queued = 500, int dropped = 0, int stale = 0, int failures = 0, int noSnapshot = 0, int observer = 0, int impressionDropped = 0) =>
        new(T0, 3600, true, 0.05, 500, impressionDropped, 5_000, 0, queued, dropped, stale, queued - stale - failures, failures, noSnapshot, observer, 4, 5, 30, 60, 500, 1, 0, 200);

    [Fact]
    public void Quality_flags_duplicates_drops_stale_jobs_missing_snapshots_and_failures()
    {
        var (served, outcomes, analytics) = Fixture(lists: 60, duplicate: true, [Healthy(queued: 500, dropped: 40, stale: 30, failures: 20, noSnapshot: 60, observer: 2, impressionDropped: 20)]);

        var report = DataQuality.Build(served, outcomes, analytics, excludedTestUsers: 3, excludedBotUsers: 1);

        QualityStatus Status(string start) => report.Checks.Single(c => c.Name.StartsWith(start)).Status;
        Assert.Equal(QualityStatus.Pass, Status("Duplicate")); // 1 in 601 items ≤ 0.5 %
        Assert.Equal(QualityStatus.Fail, Status("Impression lists dropped"));
        Assert.Equal(QualityStatus.Fail, Status("Shadow requests dropped"));
        Assert.Equal(QualityStatus.Fail, Status("Shadow jobs stale"));
        Assert.Equal(QualityStatus.Fail, Status("Shadow requests without a snapshot"));
        Assert.Equal(QualityStatus.Fail, Status("Shadow jobs failed"));
        Assert.Equal(QualityStatus.Fail, Status("Observer failures"));
        Assert.Equal(QualityStatus.Info, Status("Served items already evaluated"));
        Assert.False(report.AllPass);
        Assert.Equal((3, 1), (report.ExcludedTestUsers, report.ExcludedBotUsers));
    }

    [Fact]
    public void Quality_passes_on_healthy_data_and_never_passes_silently_on_too_little()
    {
        var (served, outcomes, analytics) = Fixture(lists: 60, duplicate: false, [Healthy()]);
        Assert.True(DataQuality.Build(served, outcomes, analytics, 0, 0).AllPass);

        var (s2, o2, a2) = Fixture(lists: 60, duplicate: false, []);
        var empty = DataQuality.Build(s2, o2, a2, 0, 0);
        Assert.Contains(empty.Checks, c => c.Status == QualityStatus.InsufficientData);
        Assert.DoesNotContain(empty.Checks, c => c is { Name: not null, Status: QualityStatus.Pass } && c.Name.StartsWith("Shadow jobs failed"));
    }

    [Fact]
    public void Many_duplicates_fail_the_duplicate_check()
    {
        var (served, outcomes, analytics) = Fixture(lists: 40, duplicate: false, [Healthy()]);
        var doubled = served.Concat(served.Take(100)).ToList();
        var report = DataQuality.Build(doubled, outcomes, analytics, 0, 0);
        Assert.Equal(QualityStatus.Fail, report.Checks.Single(c => c.Name.StartsWith("Duplicate")).Status);
    }

    // ---------- calibration dataset ----------

    private static RecommenderV2 Pipeline()
    {
        var titles = Enumerable.Range(0, 200).Select(i => new TitleFeatures(Media(i), MediaType.Movie, [i % 2 == 0 ? "Korku" : "Komedi", "Dram"],
            [new Guid($"00000000-0000-0000-0001-{i % 25:D12}")], [], 2000, "en", 100, 7m, null, 1000.0 / (i + 1))).ToList();
        return new RecommenderV2(CatalogIndexV2.Build(titles, [], EngineV2Options.Default));
    }

    [Fact]
    public void Dataset_rows_carry_the_affinity_the_engine_would_have_had_and_the_outcome_but_no_identifiers()
    {
        // The user liked twelve horror titles a week before, then was served one horror (10) and one comedy (11) title.
        var events = Enumerable.Range(0, 12).Select(i => Ev(20 + i * 2, InteractionType.Liked, TimeSpan.FromDays(-7) + TimeSpan.FromHours(i))).ToList();
        events.Add(Ev(10, InteractionType.Liked, TimeSpan.FromHours(2)));
        var served = new[]
        {
            new ListedItem(User, Media(10), RecommendationSurface.Home, 1, T0, "v1", 80),
            new ListedItem(User, Media(11), RecommendationSurface.Home, 2, T0, "v1", 75),
        };

        var dataset = CalibrationDatasetBuilder.Build(served, events, Pipeline(), TimeSpan.FromHours(24), T0.AddDays(5), "salt");

        var horror = dataset.Rows.Single(r => r.Position == 1);
        var comedy = dataset.Rows.Single(r => r.Position == 2);
        Assert.True(horror.Affinity > comedy.Affinity, "the replayed profile prefers horror");
        Assert.Equal((true, true, true), (horror.Mature, horror.Eligible, horror.Liked));
        Assert.Equal((true, true, false), (comedy.Mature, comedy.Eligible, comedy.Liked));
        Assert.Equal(2, horror.EvidenceState); // twelve likes a week earlier: confident
        Assert.Equal(80, horror.ShownMatch);
        Assert.Equal(1, dataset.Sufficiency.PositivesConfident);
        Assert.False(dataset.Sufficiency.EnoughToConsiderFitting);

        // No user id, no title id in a row.
        Assert.DoesNotContain(typeof(CalibrationRow).GetProperties(), p => p.PropertyType == typeof(Guid) || p.Name is "UserId" or "MediaId");
    }

    [Fact]
    public void The_pseudonymous_key_is_stable_within_a_salt_and_unlinkable_across_salts()
    {
        var a = CalibrationDatasetBuilder.UserKey(User, "salt-1");
        Assert.Equal(a, CalibrationDatasetBuilder.UserKey(User, "salt-1"));
        Assert.NotEqual(a, CalibrationDatasetBuilder.UserKey(User, "salt-2"));
        Assert.NotEqual(a, CalibrationDatasetBuilder.UserKey(Guid.NewGuid(), "salt-1"));
        Assert.Equal(12, a.Length);
        Assert.DoesNotContain(User.ToString("N")[..8], a);
    }

    [Fact]
    public void A_title_the_user_already_had_a_state_on_or_a_still_open_window_is_not_usable()
    {
        var events = new[] { Ev(11, InteractionType.Watched, TimeSpan.FromDays(-1)) };
        var served = new[]
        {
            new ListedItem(User, Media(11), RecommendationSurface.Home, 1, T0, "v1", 70),   // already watched
            new ListedItem(User, Media(12), RecommendationSurface.Home, 2, T0, "v1", 70),
        };
        var closed = CalibrationDatasetBuilder.Build(served, events, Pipeline(), TimeSpan.FromHours(24), T0.AddHours(3), "s"); // window still open
        Assert.All(closed.Rows, r => Assert.False(r.Mature));
        var open = CalibrationDatasetBuilder.Build(served, events, Pipeline(), TimeSpan.FromHours(24), T0.AddDays(3), "s");
        Assert.False(open.Rows.Single(r => r.Position == 1).Eligible);
        Assert.True(open.Rows.Single(r => r.Position == 2).Eligible);
    }

    // ---------- go / no-go ----------

    private static (ShadowAnalyticsReport, OutcomeReport) Empty() => (ShadowAnalytics.Build([], [], 30), OutcomeAttribution.Build([], [], [], TimeSpan.FromHours(24), T0, 30));

    [Fact]
    public void Without_data_the_verdict_is_not_enough_data_never_go()
    {
        var (analytics, outcomes) = Empty();
        var assessment = RolloutCriteria.Evaluate(analytics, outcomes);
        Assert.Equal(RolloutVerdict.NotEnoughData, assessment.Verdict);
        Assert.DoesNotContain(assessment.Criteria, c => c.Status == CriterionStatus.Fail);
        Assert.Contains(assessment.Criteria, c => c.Group.StartsWith("Context") && c.Status == CriterionStatus.Info);
    }

    private static ShadowRow Comparison(int evidence, double shadowMs = 40, int none = 0, int personalized = 10) =>
        new(RecommendationSurface.Home, 10, 0.4, 4, 0.3, 20, shadowMs, evidence, 8, 5, 0, 0, 2, 0, 2, 1, 2, 0.6, none, 0, personalized, 0, "v", T0);

    private static HealthRow Health(int failures = 0, int shadowMax = 5, int observer = 0) =>
        new(T0, 24 * 3600 * 15, true, 0.05, 5_000, 0, 50_000, 0, 5_000, 0, 0, 5_000 - failures, failures, 0, observer, 10, shadowMax, 30, 60, 500, 1, 0, 200);

    private static List<ShadowRow> EnoughComparisons() =>
        [.. Enumerable.Range(0, 320).Select(_ => Comparison(0, none: 10, personalized: 0)),
           .. Enumerable.Range(0, 320).Select(_ => Comparison(1)), .. Enumerable.Range(0, 320).Select(_ => Comparison(2)), .. Enumerable.Range(0, 320).Select(_ => Comparison(3))];

    private static OutcomeReport EnoughOutcomes()
    {
        // 2,100 V2-only suggestions at paired moments, 60 of them liked later; V1 lists at the same moments.
        var users = Enumerable.Range(0, 210).Select(i => new Guid($"bbbbbbbb-0000-0000-0000-{i:D12}")).ToList();
        var served = users.SelectMany(u => Enumerable.Range(1, 10).Select(p => new ListedItem(u, Media(p), RecommendationSurface.Home, p, T0, "v1"))).ToList();
        var shadow = users.SelectMany(u => Enumerable.Range(101, 10).Select(p => new ListedItem(u, Media(p), RecommendationSurface.Home, p - 100, T0, "v2-b3"))).ToList();
        var events = users.Take(60).Select(u => new InteractionRow(u, Media(101), InteractionType.Liked, InteractionSource.Home, T0.AddHours(1))).ToList();
        return OutcomeAttribution.Build(served, shadow, events, TimeSpan.FromHours(24), T0.AddDays(10), 30);
    }

    [Fact]
    public void Everything_passing_on_enough_data_is_a_go_for_designing_a_limited_experiment()
    {
        var analytics = ShadowAnalytics.Build(EnoughComparisons(), [Health()], 30);
        var assessment = RolloutCriteria.Evaluate(analytics, EnoughOutcomes(), new RolloutInputs(256, 29, 0.5, 4));

        Assert.Equal(RolloutVerdict.Go, assessment.Verdict);
        Assert.All(assessment.Criteria.Where(c => c.Status != CriterionStatus.Info), c => Assert.Equal(CriterionStatus.Pass, c.Status));
    }

    [Fact]
    public void One_failed_safety_criterion_is_a_no_go_whatever_else_passes()
    {
        var analytics = ShadowAnalytics.Build(EnoughComparisons(), [Health(failures: 200)], 30); // 4 % failures
        var assessment = RolloutCriteria.Evaluate(analytics, EnoughOutcomes(), new RolloutInputs(256, 29, 0.5, 4));
        Assert.Equal(RolloutVerdict.NoGo, assessment.Verdict);
        Assert.Equal(CriterionStatus.Fail, assessment.Criteria.Single(c => c.Name == "Shadow job failure rate").Status);
    }

    [Theory]
    [InlineData(200, 0.5, 4, 29)]   // queue peaked above half of its capacity
    [InlineData(5, 3.0, 4, 29)]     // request p50 overhead too high
    [InlineData(5, 0.5, 15, 29)]    // request p95 overhead too high
    [InlineData(5, 0.5, 4, 180)]    // snapshot too big
    public void Queue_request_overhead_and_memory_limits_each_block_a_rollout(int shadowMax, double p50, double p95, double megabytes)
    {
        var analytics = ShadowAnalytics.Build(EnoughComparisons(), [Health(shadowMax: shadowMax)], 30);
        Assert.Equal(RolloutVerdict.NoGo, RolloutCriteria.Evaluate(analytics, EnoughOutcomes(), new RolloutInputs(256, megabytes, p50, p95)).Verdict);
    }

    [Fact]
    public void The_p95_tolerance_follows_the_measured_noise_but_p50_stays_strict()
    {
        var analytics = ShadowAnalytics.Build(EnoughComparisons(), [Health()], 30);
        RolloutVerdict Verdict(double p50, double p95, double noise) =>
            RolloutCriteria.Evaluate(analytics, EnoughOutcomes(), new RolloutInputs(256, 29, p50, p95, noise)).Verdict;

        Assert.Equal(RolloutVerdict.NoGo, Verdict(0.5, 15, noise: 0));   // +15 ms against a quiet baseline is a real slowdown
        Assert.Equal(RolloutVerdict.Go, Verdict(0.5, 15, noise: 10));    // the same +15 ms inside 2 × 10 ms of (resolvable) noise cannot be told from noise
        Assert.Equal(RolloutVerdict.NoGo, Verdict(3, -30, noise: 50));   // p50 is stable: a +3 ms median shift is never excused by p95 noise
        Assert.Equal(RolloutVerdict.NotEnoughData, Verdict(-3.4, -26.3, noise: 40)); // p95 noise beyond what a load test can resolve: no pass by luck, ask for a quieter measurement
        Assert.Equal(RolloutVerdict.NoGo, Verdict(3, -26.3, noise: 40));             // ...but a p50 regression is still a failure
    }

    [Fact]
    public void Context_facts_are_shown_and_never_gate()
    {
        var analytics = ShadowAnalytics.Build(EnoughComparisons(), [Health()], 30);
        var assessment = RolloutCriteria.Evaluate(analytics, EnoughOutcomes(), new RolloutInputs(256, 29, 0.5, 4, 5, [("Under saturation", "p50 +12 ms")]));
        Assert.Equal(RolloutVerdict.Go, assessment.Verdict);
        Assert.Contains(assessment.Criteria, c => c is { Name: "Under saturation", Status: CriterionStatus.Info });
    }

    [Fact]
    public void A_counterfactual_outcome_gap_never_changes_the_verdict()
    {
        var analytics = ShadowAnalytics.Build(EnoughComparisons(), [Health()], 30);
        var users = Enumerable.Range(0, 210).Select(i => new Guid($"cccccccc-0000-0000-0000-{i:D12}")).ToList();
        var served = users.SelectMany(u => Enumerable.Range(1, 10).Select(p => new ListedItem(u, Media(p), RecommendationSurface.Home, p, T0, "v1"))).ToList();
        var shadow = users.SelectMany(u => Enumerable.Range(101, 10).Select(p => new ListedItem(u, Media(p), RecommendationSurface.Home, p - 100, T0, "v2-b3"))).ToList();
        // V1-only titles liked far more often than V2-only ones: bad-looking, but V2 was never shown, so it must not block (or approve) anything.
        var events = users.Select(u => new InteractionRow(u, Media(1), InteractionType.Liked, InteractionSource.Home, T0.AddHours(1)))
            .Concat(users.Take(60).Select(u => new InteractionRow(u, Media(101), InteractionType.Liked, InteractionSource.Home, T0.AddHours(1)))).ToList();
        var outcomes = OutcomeAttribution.Build(served, shadow, events, TimeSpan.FromHours(24), T0.AddDays(10), 30);

        Assert.Equal(RolloutVerdict.Go, RolloutCriteria.Evaluate(analytics, outcomes, new RolloutInputs(256, 29, 0.5, 4)).Verdict);
    }
}
