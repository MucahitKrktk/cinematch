using System.Diagnostics;
using CineMatch.Application.Recommendations.Observation;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CineMatch.UnitTests.Recommendations;

/// <summary>Phase 13C: the measurement hook must be instant, bounded, flag-controlled and unable to break a response.</summary>
public sealed class RecommendationObserverTests
{
    private static ServedRecommendations Served(bool eligible = true, int items = 10) => new(
        Guid.NewGuid(), RecommendationSurface.Home, Enumerable.Range(1, items).Select(i => new ServedItem(Guid.NewGuid(), i, 80)).ToList(),
        EngineLatencyMs: 12, ShownAtUtc: DateTime.UtcNow, ShadowEligible: eligible);

    private sealed class FakeProvider(Func<V2CatalogSnapshot?> current) : IV2SnapshotProvider
    {
        public V2CatalogSnapshot? Current => current();
        public void RequestRefresh() { }
    }

    private static readonly V2CatalogSnapshot Snapshot = new(
        new RecommenderV2(CatalogIndexV2.Build(
            [new TitleFeatures(Guid.NewGuid(), MediaType.Movie, ["A"], [], [], 2000, "en", 100, 7m, null, 1)], [], EngineV2Options.Default)),
        "v", DateTime.UtcNow, TimeSpan.Zero);

    private sealed record Rig(RecommendationObserver Observer, WorkQueue<ServedRecommendations> Impressions, WorkQueue<ServedRecommendations> Shadow, RecommendationMetrics Metrics,
        ManualOptionsMonitor<ShadowOptions> ShadowOptions);

    private static Rig Build(bool impressions = true, bool shadow = true, double sample = 1, int capacity = 100, Func<V2CatalogSnapshot?>? snapshot = null)
    {
        var metrics = new RecommendationMetrics();
        var imp = new WorkQueue<ServedRecommendations>(capacity);
        var sh = new WorkQueue<ServedRecommendations>(capacity);
        var shadowMonitor = new ManualOptionsMonitor<ShadowOptions>(new ShadowOptions { Enabled = shadow, SampleRate = sample });
        var observer = new RecommendationObserver(imp, sh, new FakeProvider(snapshot ?? (() => Snapshot)), metrics,
            new ManualOptionsMonitor<ImpressionOptions>(new ImpressionOptions { Enabled = impressions }), shadowMonitor,
            TimeProvider.System, NullLogger<RecommendationObserver>.Instance);
        return new Rig(observer, imp, sh, metrics, shadowMonitor);
    }

    [Fact]
    public void A_served_list_goes_to_the_impression_queue_and_to_shadow_when_eligible()
    {
        var rig = Build();
        rig.Observer.Served(Served());
        Assert.Equal((1, 1), (rig.Impressions.Count, rig.Shadow.Count));
    }

    [Fact]
    public void Flags_switch_each_pipeline_off_completely()
    {
        var off = Build(impressions: false, shadow: false);
        off.Observer.Served(Served());
        Assert.Equal((0, 0), (off.Impressions.Count, off.Shadow.Count));

        var shadowOnly = Build(impressions: false);
        shadowOnly.Observer.Served(Served());
        Assert.Equal((0, 1), (shadowOnly.Impressions.Count, shadowOnly.Shadow.Count));
    }

    [Fact]
    public void Requests_a_shadow_engine_cannot_reproduce_are_not_compared()
    {
        var rig = Build();
        rig.Observer.Served(Served(eligible: false));
        Assert.Equal((1, 0), (rig.Impressions.Count, rig.Shadow.Count));
    }

    [Fact]
    public void Without_a_snapshot_shadow_is_skipped_and_counted_and_the_sample_rate_is_honoured()
    {
        var none = Build(snapshot: () => null);
        none.Observer.Served(Served());
        Assert.Equal(0, none.Shadow.Count);
        Assert.Equal(1, none.Metrics.Snapshot().ShadowNoSnapshot);

        var never = Build(sample: 0);
        for (var i = 0; i < 50; i++) never.Observer.Served(Served());
        Assert.Equal(0, never.Shadow.Count);

        var half = Build(sample: 0.5, capacity: 10_000);
        for (var i = 0; i < 2_000; i++) half.Observer.Served(Served(items: 1));
        Assert.InRange(half.Shadow.Count, 800, 1_200);
    }

    [Fact]
    public void An_empty_list_records_nothing()
    {
        var rig = Build();
        rig.Observer.Served(Served(items: 0));
        Assert.Equal((0, 0), (rig.Impressions.Count, rig.Shadow.Count));
    }

    [Fact]
    public void A_full_queue_drops_instead_of_blocking_the_response()
    {
        var rig = Build(capacity: 1); // nobody consumes: the writer is "stuck"
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 20_000; i++) rig.Observer.Served(Served(items: 1));
        watch.Stop();

        var m = rig.Metrics.Snapshot();
        Assert.Equal(1, m.ImpressionListsQueued);
        Assert.Equal(19_999, m.ImpressionListsDropped);
        Assert.Equal(1, m.ShadowQueued);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"20,000 hand-offs took {watch.Elapsed}");
    }

    [Fact]
    public void An_observer_failure_never_reaches_the_caller()
    {
        var rig = Build(snapshot: () => throw new InvalidOperationException("boom"));
        var ex = Record.Exception(() => rig.Observer.Served(Served()));
        Assert.Null(ex);
        Assert.Equal(1, rig.Metrics.Snapshot().ObserverFailures);
        Assert.Equal(1, rig.Impressions.Count); // the impression was queued before the shadow check failed
    }

    [Fact]
    public async Task A_failing_database_costs_impressions_never_a_response_and_the_writer_survives()
    {
        var metrics = new RecommendationMetrics();
        var queue = new WorkQueue<ServedRecommendations>(10);
        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(); // no AppDbContext registered: every write throws
        var writer = new ImpressionWriterService(queue, scopes, metrics, new ManualOptionsMonitor<ImpressionOptions>(new ImpressionOptions()), NullLogger<ImpressionWriterService>.Instance);
        queue.TryEnqueue(Served());
        queue.TryEnqueue(Served());

        await writer.FlushAsync(batchSize: 10, default); // does not throw

        Assert.True(metrics.Snapshot().ImpressionWriteFailures >= 1);
        Assert.Equal(0, queue.Count);
        Assert.Equal(0, metrics.Snapshot().ImpressionRowsWritten);
    }

    [Fact]
    public async Task A_stale_shadow_job_is_dropped_before_any_work()
    {
        var metrics = new RecommendationMetrics();
        var runner = new ShadowRunnerService(new WorkQueue<ServedRecommendations>(1), new FakeProvider(() => Snapshot), new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            metrics, new ManualOptionsMonitor<ShadowOptions>(new ShadowOptions { Enabled = true, MaxJobAge = TimeSpan.FromSeconds(30) }), TimeProvider.System, NullLogger<ShadowRunnerService>.Instance);

        await runner.RunAsync(Served() with { ShownAtUtc = DateTime.UtcNow.AddMinutes(-5) }, default);

        Assert.Equal(1, metrics.Snapshot().ShadowStale);
        Assert.Equal(0, metrics.Snapshot().ShadowFailures);
    }

    [Fact]
    public async Task A_shadow_failure_is_counted_and_never_thrown()
    {
        var metrics = new RecommendationMetrics();
        var runner = new ShadowRunnerService(new WorkQueue<ServedRecommendations>(1), new FakeProvider(() => Snapshot), new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            metrics, new ManualOptionsMonitor<ShadowOptions>(new ShadowOptions { Enabled = true }), TimeProvider.System, NullLogger<ShadowRunnerService>.Instance);

        await runner.RunAsync(Served(), default); // no database registered: the comparison throws internally

        Assert.Equal(1, metrics.Snapshot().ShadowFailures);
        Assert.Equal(0, metrics.Snapshot().ShadowCompleted);
    }

    [Fact]
    public void Impressions_are_privacy_minimal_by_construction()
    {
        // The entity has exactly the fields the phase specifies — no profile snapshot, no request details.
        var properties = typeof(RecommendationImpression).GetProperties().Select(p => p.Name).Order().ToList();
        Assert.Equal(
            new[] { "CandidateSources", "Confidence", "EngineVersion", "Id", "MatchPercent", "MediaId", "Position", "ShownAtUtc", "Surface", "UserId" }.Order(),
            properties);
        Assert.DoesNotContain(typeof(ShadowComparison).GetProperties(), p => p.Name is "UserId" or "MediaId");
    }
}
