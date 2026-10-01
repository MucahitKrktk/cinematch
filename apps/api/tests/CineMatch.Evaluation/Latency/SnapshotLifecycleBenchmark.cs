using System.Diagnostics;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Evaluation.Metrics;
using CineMatch.Infrastructure.Persistence;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CineMatch.Evaluation.Latency;

public sealed record SnapshotLifecycleResult(
    int Titles, double ProbeP50Ms, double ProbeP95Ms, double BuildMs, double RetainedMegabytes, double MegabytesAfterFiveRefreshes,
    double ReaderP95IdleMs, double ReaderP95DuringRefreshMs, double MaxReaderStallMs, int ReaderCalls, bool ReplacedSnapshotCollected,
    double ObserverHandOffMicroseconds, double ObserverHandOffFullQueueMicroseconds);

/// <summary>Cost and behaviour of the V2 snapshot lifecycle on a database: version probe, full build, retained memory, and readers during a rebuild.</summary>
public static class SnapshotLifecycleBenchmark
{
    public static async Task<SnapshotLifecycleResult> RunAsync(string connectionString)
    {
        await using var provider = LatencyBenchmark.BuildProvider(connectionString);
        var scopes = provider.GetRequiredService<IServiceScopeFactory>();
        var version = 0;

        async Task<string> Probe(CancellationToken ct)
        {
            await using var scope = scopes.CreateAsyncScope();
            return await V2SnapshotBuilder.ProbeVersionAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), ct);
        }
        async Task<RecommenderV2> Build(CancellationToken ct)
        {
            await using var scope = scopes.CreateAsyncScope();
            return await V2SnapshotBuilder.BuildAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), EngineV2Options.Default, ct);
        }

        var probes = new List<double>();
        for (var i = 0; i < 20; i++)
        {
            var t = Stopwatch.StartNew();
            await Probe(default);
            probes.Add(t.Elapsed.TotalMilliseconds);
        }

        // "Forced" versions so every refresh rebuilds, as after a catalog change.
        var manager = new V2SnapshotManager(async ct => { await Probe(ct); return $"bench-{Volatile.Read(ref version)}"; }, Build, TimeProvider.System, NullLogger.Instance);
        var before = Megabytes();
        var built = Stopwatch.StartNew();
        await manager.RefreshAsync(default);
        var buildMs = built.Elapsed.TotalMilliseconds;
        var retained = Megabytes() - before;

        // Readers hammer the snapshot while it is rebuilt and replaced.
        var user = UserStateV2.From([], [], "bench");
        var idle = Readers(manager, user, TimeSpan.FromSeconds(2));
        var during = new List<double>();
        using var stop = new CancellationTokenSource();
        var readers = Task.Run(() => { during = ReadersUntil(manager, user, stop.Token); });
        for (var i = 1; i <= 3; i++)
        {
            Interlocked.Increment(ref version);
            await manager.RefreshAsync(default);
        }
        stop.Cancel();
        await readers;

        for (var i = 1; i <= 2; i++)
        {
            Interlocked.Increment(ref version);
            await manager.RefreshAsync(default);
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var afterFive = Megabytes() - before;

        var collected = await ReplacedIsCollectedAsync(manager, () => Interlocked.Increment(ref version));
        return new SnapshotLifecycleResult(manager.Current!.TitleCount, Math.Round(RankingMetrics.Percentile(probes, 0.5), 1), Math.Round(RankingMetrics.Percentile(probes, 0.95), 1),
            Math.Round(buildMs, 0), Math.Round(retained, 1), Math.Round(afterFive, 1),
            Math.Round(RankingMetrics.Percentile(idle, 0.95), 2), Math.Round(RankingMetrics.Percentile(during, 0.95), 2), Math.Round(during.Max(), 2), during.Count, collected,
            HandOffMicroseconds(capacity: 200_000), HandOffMicroseconds(capacity: 1));
    }

    /// <summary>Cost a request pays for the measurement hook: one enqueue of a 10-item list (queue with room, and a full queue that drops).</summary>
    private static double HandOffMicroseconds(int capacity)
    {
        var observer = new RecommendationObserver(
            new WorkQueue<CineMatch.Application.Recommendations.Observation.ServedRecommendations>(capacity),
            new WorkQueue<CineMatch.Application.Recommendations.Observation.ServedRecommendations>(capacity),
            new NoSnapshots(), new RecommendationMetrics(),
            new ManualOptionsMonitor<ImpressionOptions>(new ImpressionOptions()), new ManualOptionsMonitor<ShadowOptions>(new ShadowOptions { Enabled = true, SampleRate = 1 }),
            TimeProvider.System, NullLogger<RecommendationObserver>.Instance);
        var items = Enumerable.Range(1, 10).Select(i => new CineMatch.Application.Recommendations.Observation.ServedItem(Guid.NewGuid(), i, 80)).ToList();
        var served = new CineMatch.Application.Recommendations.Observation.ServedRecommendations(
            Guid.NewGuid(), CineMatch.Domain.Recommendations.RecommendationSurface.Home, items, 10, DateTime.UtcNow, ShadowEligible: true);
        const int calls = 100_000;
        for (var i = 0; i < 1_000; i++) observer.Served(served);
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < calls; i++) observer.Served(served);
        return Math.Round(watch.Elapsed.TotalMilliseconds * 1_000 / calls, 2);
    }

    private sealed class NoSnapshots : IV2SnapshotProvider
    {
        public V2CatalogSnapshot? Current => null;
        public void RequestRefresh() { }
    }

    private static double Megabytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return GC.GetTotalMemory(true) / 1_048_576.0;
    }

    private static List<double> Readers(V2SnapshotManager manager, UserStateV2 user, TimeSpan duration)
    {
        using var cts = new CancellationTokenSource(duration);
        return ReadersUntil(manager, user, cts.Token);
    }

    private static List<double> ReadersUntil(V2SnapshotManager manager, UserStateV2 user, CancellationToken token)
    {
        var times = new List<double>();
        while (!token.IsCancellationRequested)
        {
            var t = Stopwatch.StartNew();
            manager.Current!.Pipeline.Recommend(user, SurfaceV2.Home, 10, DateTime.UtcNow);
            times.Add(t.Elapsed.TotalMilliseconds);
        }
        return times;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static async Task<bool> ReplacedIsCollectedAsync(V2SnapshotManager manager, Func<int> bump)
    {
        var weak = new WeakReference(manager.Current);
        bump();
        await manager.RefreshAsync(default);
        for (var i = 0; i < 5 && weak.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        return !weak.IsAlive;
    }
}
