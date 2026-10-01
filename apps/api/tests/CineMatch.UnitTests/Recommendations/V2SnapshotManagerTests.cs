using System.Runtime.CompilerServices;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.Logging.Abstractions;

namespace CineMatch.UnitTests.Recommendations;

/// <summary>Phase 13C snapshot lifecycle: atomic replacement, last good on failure, single flight, cancellation, memory.</summary>
public sealed class V2SnapshotManagerTests
{
    private static RecommenderV2 Pipeline(int titles = 300) => new(CatalogIndexV2.Build(
        Enumerable.Range(0, titles).Select(i => new TitleFeatures(new Guid($"00000000-0000-0000-0000-{i:D12}"), MediaType.Movie, [i % 2 == 0 ? "A" : "B"],
            [new Guid($"00000000-0000-0000-0001-{i % 20:D12}")], [], 2000, "en", 100, 7m, null, 1000.0 / (i + 1))).ToList(),
        [], EngineV2Options.Default));

    private sealed class Catalog
    {
        public string Version = "v1";
        public int Titles = 300;
        public int Builds, Probes;
        public Func<Task>? BeforeBuild;
        public bool FailProbe, FailBuild;

        public V2SnapshotManager Manager() => new(
            _ => { Probes++; return FailProbe ? throw new InvalidOperationException("probe secret") : Task.FromResult(Version); },
            async ct =>
            {
                Builds++;
                if (FailBuild) throw new InvalidOperationException("build secret");
                if (BeforeBuild is not null) await BeforeBuild();
                ct.ThrowIfCancellationRequested();
                return Pipeline(Titles);
            },
            TimeProvider.System,
            NullLogger.Instance);
    }

    [Fact]
    public async Task The_first_refresh_builds_and_an_unchanged_catalog_is_not_rebuilt()
    {
        var catalog = new Catalog();
        var manager = catalog.Manager();
        Assert.Null(manager.Current);

        Assert.Equal(SnapshotRefreshOutcome.Rebuilt, await manager.RefreshAsync(default));
        var first = manager.Current!;
        Assert.Equal(300, first.TitleCount);
        Assert.Equal("v1", first.Version);

        Assert.Equal(SnapshotRefreshOutcome.Unchanged, await manager.RefreshAsync(default));
        Assert.Same(first, manager.Current);
        Assert.Equal(1, catalog.Builds);
    }

    [Fact]
    public async Task A_new_catalog_version_replaces_the_snapshot_and_never_mutates_the_old_one()
    {
        var catalog = new Catalog();
        var manager = catalog.Manager();
        await manager.RefreshAsync(default);
        var old = manager.Current!;

        catalog.Version = "v2";
        catalog.Titles = 250;
        Assert.Equal(SnapshotRefreshOutcome.Rebuilt, await manager.RefreshAsync(default));

        Assert.NotSame(old, manager.Current);
        Assert.Equal((300, "v1"), (old.TitleCount, old.Version)); // a reader still holding it sees a consistent snapshot
        Assert.Equal((250, "v2"), (manager.Current!.TitleCount, manager.Current.Version));
    }

    [Fact]
    public async Task A_failed_rebuild_keeps_the_last_good_snapshot_and_a_later_success_resets_the_failure_count()
    {
        var catalog = new Catalog();
        var manager = catalog.Manager();
        await manager.RefreshAsync(default);
        var good = manager.Current!;

        catalog.Version = "v2";
        catalog.FailBuild = true;
        Assert.Equal(SnapshotRefreshOutcome.Failed, await manager.RefreshAsync(default));
        Assert.Equal(SnapshotRefreshOutcome.Failed, await manager.RefreshAsync(default));
        Assert.Same(good, manager.Current);
        Assert.Equal(2, manager.ConsecutiveFailures);
        Assert.NotNull(manager.LastFailureUtc);

        catalog.FailBuild = false;
        Assert.Equal(SnapshotRefreshOutcome.Rebuilt, await manager.RefreshAsync(default));
        Assert.Equal(0, manager.ConsecutiveFailures);
        Assert.Equal(2, manager.Failures);
        Assert.Equal("v2", manager.Current!.Version);
    }

    [Fact]
    public async Task A_failed_probe_is_a_failure_too_and_before_the_first_success_there_is_simply_no_snapshot()
    {
        var catalog = new Catalog { FailProbe = true };
        var manager = catalog.Manager();
        Assert.Equal(SnapshotRefreshOutcome.Failed, await manager.RefreshAsync(default));
        Assert.Null(manager.Current);
        Assert.Equal(0, catalog.Builds);
    }

    [Fact]
    public async Task Concurrent_refreshes_build_once()
    {
        var release = new TaskCompletionSource();
        var catalog = new Catalog { BeforeBuild = () => release.Task };
        var manager = catalog.Manager();

        var a = manager.RefreshAsync(default);
        var b = manager.RefreshAsync(default);
        await Task.Delay(50);
        release.SetResult();
        var outcomes = await Task.WhenAll(a, b);

        Assert.Equal(1, catalog.Builds);
        Assert.Contains(SnapshotRefreshOutcome.Rebuilt, outcomes);
        Assert.Contains(SnapshotRefreshOutcome.Unchanged, outcomes);
    }

    [Fact]
    public async Task Cancellation_propagates_and_leaves_the_current_snapshot_alone()
    {
        var catalog = new Catalog();
        var manager = catalog.Manager();
        await manager.RefreshAsync(default);
        var good = manager.Current!;

        catalog.Version = "v2";
        using var cts = new CancellationTokenSource();
        catalog.BeforeBuild = () => { cts.Cancel(); return Task.CompletedTask; };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.RefreshAsync(cts.Token));

        Assert.Same(good, manager.Current);
        Assert.Equal(0, manager.ConsecutiveFailures); // shutting down is not a failure
    }

    [Fact]
    public async Task Readers_running_while_the_snapshot_is_replaced_always_see_a_complete_consistent_one()
    {
        var catalog = new Catalog { Version = "v100", Titles = 200 }; // "vN" snapshots hold 100 + N titles
        var manager = catalog.Manager();
        await manager.RefreshAsync(default);
        using var stop = new CancellationTokenSource();
        var user = UserStateV2.From([], [], "reader");
        const int Readers = 6, MinReadsEach = 50;
        var reads = new int[Readers];

        var tasks = Enumerable.Range(0, Readers).Select(r => Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                var snapshot = manager.Current;
                Assert.NotNull(snapshot); // never null again after the first build
                var recs = snapshot.Pipeline.Recommend(user, SurfaceV2.ForYou, 10, DateTime.UtcNow);
                Assert.Equal(10, recs.Count);
                // version and content belong together: "vN" snapshots hold 100 + N titles
                Assert.Equal(100 + int.Parse(snapshot.Version[1..]), snapshot.TitleCount);
                Interlocked.Increment(ref reads[r]);
            }
        })).ToList();

        // Keep replacing the snapshot until every reader has read plenty (a loaded machine may start readers late), at least 8 times.
        for (var i = 1; i <= 8 || reads.Any(n => Volatile.Read(ref n) < MinReadsEach); i++)
        {
            Assert.All(tasks, t => Assert.False(t.IsFaulted, "a reader saw an inconsistent snapshot"));
            catalog.Version = $"v{i + 100}";
            catalog.Titles = 100 + (i + 100);
            Assert.Equal(SnapshotRefreshOutcome.Rebuilt, await manager.RefreshAsync(default));
            if (i > 2_000) throw new Xunit.Sdk.XunitException("readers never made progress");
        }
        stop.Cancel();
        await Task.WhenAll(tasks);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<WeakReference> BuildAndReplaceAsync(Catalog catalog, V2SnapshotManager manager)
    {
        await manager.RefreshAsync(default);
        var weak = new WeakReference(manager.Current);
        catalog.Version = "v2";
        await manager.RefreshAsync(default);
        return weak;
    }

    [Fact]
    public async Task A_replaced_snapshot_is_garbage_collected_so_memory_does_not_grow_with_refreshes()
    {
        var catalog = new Catalog();
        var manager = catalog.Manager();
        var weak = await BuildAndReplaceAsync(catalog, manager);

        for (var i = 0; i < 3 && weak.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.False(weak.IsAlive, "the replaced snapshot must be released once no reader holds it");
        GC.KeepAlive(manager);
    }

    [Fact]
    public void Retry_backoff_doubles_and_is_capped()
    {
        var options = new SnapshotOptions { RetryDelay = TimeSpan.FromSeconds(30), MaxRetryDelay = TimeSpan.FromMinutes(10) };
        Assert.Equal(TimeSpan.FromSeconds(30), V2SnapshotService.Backoff(options, 1));
        Assert.Equal(TimeSpan.FromSeconds(60), V2SnapshotService.Backoff(options, 2));
        Assert.Equal(TimeSpan.FromSeconds(120), V2SnapshotService.Backoff(options, 3));
        Assert.Equal(TimeSpan.FromMinutes(10), V2SnapshotService.Backoff(options, 12));
    }
}
