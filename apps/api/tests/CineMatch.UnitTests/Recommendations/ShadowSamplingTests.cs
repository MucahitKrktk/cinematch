using CineMatch.Application.Recommendations.Observation;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.Logging.Abstractions;

namespace CineMatch.UnitTests.Recommendations;

/// <summary>Phase 13D: user-based deterministic sampling and the live kill switch.</summary>
public sealed class ShadowSamplingTests
{
    private const string Salt = "shadow-v1";

    private static List<Guid> Users(int n, int seed = 7)
    {
        var random = new Random(seed);
        return Enumerable.Range(0, n).Select(_ => { var b = new byte[16]; random.NextBytes(b); return new Guid(b); }).ToList();
    }

    [Fact]
    public void The_same_user_gets_the_same_decision_every_time()
    {
        foreach (var user in Users(200))
        {
            var first = ShadowSampling.IsSampled(user, 0.3, Salt);
            for (var i = 0; i < 50; i++) Assert.Equal(first, ShadowSampling.IsSampled(user, 0.3, Salt));
        }
    }

    [Fact]
    public void The_bucket_algorithm_is_pinned_so_cohorts_survive_deployments()
    {
        // Computed independently (Python) from the documented algorithm: changing it would silently move every user in or out of the sample.
        Assert.Equal(0.9369685193097045, ShadowSampling.Bucket(new Guid("00000000-0000-0000-0000-000000000001"), Salt), 12);
        Assert.Equal(0.921655743031437, ShadowSampling.Bucket(new Guid("11111111-2222-3333-4444-555555555555"), Salt), 12);
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.05)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void The_sampled_share_of_users_matches_the_rate(double rate)
    {
        var users = Users(40_000);
        var share = users.Count(u => ShadowSampling.IsSampled(u, rate, Salt)) / (double)users.Count;
        Assert.InRange(share, rate * 0.85, rate * 1.15);
    }

    [Fact]
    public void Raising_the_rate_only_adds_users_cohorts_are_nested()
    {
        var users = Users(20_000);
        var at1 = users.Where(u => ShadowSampling.IsSampled(u, 0.01, Salt)).ToHashSet();
        var at5 = users.Where(u => ShadowSampling.IsSampled(u, 0.05, Salt)).ToHashSet();
        var at25 = users.Where(u => ShadowSampling.IsSampled(u, 0.25, Salt)).ToHashSet();
        Assert.True(at1.IsSubsetOf(at5));
        Assert.True(at5.IsSubsetOf(at25));
        Assert.True(at1.Count < at5.Count && at5.Count < at25.Count);
    }

    [Fact]
    public void A_different_salt_draws_a_different_cohort_and_the_extremes_are_exact()
    {
        var users = Users(20_000);
        var a = users.Where(u => ShadowSampling.IsSampled(u, 0.1, "salt-a")).ToHashSet();
        var b = users.Where(u => ShadowSampling.IsSampled(u, 0.1, "salt-b")).ToHashSet();
        Assert.True(a.Intersect(b).Count() < 0.3 * a.Count, "cohorts of different salts should be nearly independent");

        Assert.All(users.Take(500), u => Assert.True(ShadowSampling.IsSampled(u, 1, Salt)));
        Assert.All(users.Take(500), u => Assert.False(ShadowSampling.IsSampled(u, 0, Salt)));
        Assert.All(users.Take(2_000), u => Assert.InRange(ShadowSampling.Bucket(u, Salt), 0, 0.9999999999));
    }

    [Fact]
    public void Shadow_defaults_are_off_and_small()
    {
        var options = new ShadowOptions();
        Assert.False(options.Enabled);
        Assert.Equal(0.05, options.SampleRate);
        Assert.True(options.RecordLists);
        Assert.Equal(TimeSpan.FromMinutes(1), options.MaxJobAge);
    }

    private static ServedRecommendations Served(Guid user) => new(
        user, RecommendationSurface.Home, [new ServedItem(Guid.NewGuid(), 1, 80)], 10, DateTime.UtcNow, ShadowEligible: true);

    private sealed class Snapshots : IV2SnapshotProvider
    {
        public V2CatalogSnapshot? Current { get; } = new(new RecommenderV2(CatalogIndexV2.Build(
            [new TitleFeatures(Guid.NewGuid(), MediaType.Movie, ["A"], [], [], 2000, "en", 100, 7m, null, 1)], [], EngineV2Options.Default)), "v", DateTime.UtcNow, TimeSpan.Zero);
        public void RequestRefresh() { }
    }

    private static (RecommendationObserver Observer, WorkQueue<ServedRecommendations> Shadow, ManualOptionsMonitor<ShadowOptions> Options) Observer(double rate)
    {
        var shadow = new WorkQueue<ServedRecommendations>(10_000);
        var options = new ManualOptionsMonitor<ShadowOptions>(new ShadowOptions { Enabled = true, SampleRate = rate });
        var observer = new RecommendationObserver(new WorkQueue<ServedRecommendations>(10_000), shadow, new Snapshots(), new RecommendationMetrics(),
            new ManualOptionsMonitor<ImpressionOptions>(new ImpressionOptions { Enabled = false }), options, TimeProvider.System, NullLogger<RecommendationObserver>.Instance);
        return (observer, shadow, options);
    }

    [Fact]
    public void A_sampled_user_is_always_compared_and_an_unsampled_user_never_is()
    {
        var (observer, shadow, _) = Observer(0.5);
        var users = Users(40);
        var expected = users.Where(u => ShadowSampling.IsSampled(u, 0.5, Salt)).ToList();
        Assert.InRange(expected.Count, 10, 30);

        for (var round = 0; round < 25; round++)
            foreach (var user in users) observer.Served(Served(user));

        var queued = new List<Guid>();
        while (shadow.Reader.TryRead(out var job)) queued.Add(job.UserId);
        Assert.Equal(expected.OrderBy(u => u), queued.Distinct().OrderBy(u => u));
        Assert.All(expected, u => Assert.Equal(25, queued.Count(q => q == u))); // every request of a sampled user, none of the others
    }

    [Fact]
    public void Flipping_the_flags_acts_on_the_next_request_without_a_restart()
    {
        var (observer, shadow, options) = Observer(1);
        var user = Guid.NewGuid();

        observer.Served(Served(user));
        Assert.Equal(1, shadow.Count);

        options.Set(new ShadowOptions { Enabled = false, SampleRate = 1 }); // the kill switch
        observer.Served(Served(user));
        observer.Served(Served(user));
        Assert.Equal(1, shadow.Count);

        options.Set(new ShadowOptions { Enabled = true, SampleRate = 0 }); // on, but nobody sampled
        observer.Served(Served(user));
        Assert.Equal(1, shadow.Count);

        options.Set(new ShadowOptions { Enabled = true, SampleRate = 1 });
        observer.Served(Served(user));
        Assert.Equal(2, shadow.Count);
    }

    [Fact]
    public void The_queue_depth_gauge_remembers_the_peak_and_resets_when_taken()
    {
        var metrics = new RecommendationMetrics();
        metrics.ObserveQueueDepths(3, 1);
        metrics.ObserveQueueDepths(7, 0);
        metrics.ObserveQueueDepths(2, 4);
        Assert.Equal((7, 4), metrics.TakeQueueMaxima());
        Assert.Equal((0, 0), metrics.TakeQueueMaxima());
    }

    [Fact]
    public void A_manual_options_monitor_notifies_listeners_and_stops_after_dispose()
    {
        var monitor = new ManualOptionsMonitor<ShadowOptions>(new ShadowOptions());
        var seen = 0;
        var subscription = monitor.OnChange((_, _) => seen++);
        monitor.Set(new ShadowOptions { Enabled = true });
        subscription.Dispose();
        monitor.Set(new ShadowOptions { Enabled = false });
        Assert.Equal(1, seen);
    }

    [Fact]
    public async Task Clearing_the_snapshot_releases_it()
    {
        var manager = new V2SnapshotManager(_ => Task.FromResult("v"), _ => Task.FromResult(new Snapshots().Current!.Pipeline), TimeProvider.System, NullLogger.Instance);
        await manager.RefreshAsync(default);
        Assert.NotNull(manager.Current);
        manager.Clear();
        Assert.Null(manager.Current);
        Assert.Equal(SnapshotRefreshOutcome.Rebuilt, await manager.RefreshAsync(default)); // and it comes back when shadow is enabled again
    }
}
