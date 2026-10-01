using System.Diagnostics;
using CineMatch.Application.Browse;
using CineMatch.Application.Home;
using CineMatch.Application.Swipe;
using CineMatch.Evaluation.Metrics;
using CineMatch.Infrastructure.Persistence;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace CineMatch.Evaluation.Latency;

/// <param name="RatePerSecond">Open-loop request rate; null = closed loop (every worker sends as fast as it can: a stress burst).</param>
public sealed record LoadScenario(string Name, double? RatePerSecond, int Concurrency, int Requests);

public sealed record LoadConfig(string Label, bool ShadowEnabled, double SampleRate);

/// <summary>One run of one scenario under one configuration: request latency, what the database did, and what the measurement pipeline did.</summary>
public sealed record LoadRun(
    string Scenario, string Config, int Requests, double WallSeconds, double RequestsPerSecond, double P50Ms, double P95Ms, double MaxMs,
    double DbTransactionsPerRequest, double DbTuplesReturnedPerRequest, double DbTuplesInsertedPerRequest, double DbBufferHitsPerRequest,
    int ShadowQueueMax, int ImpressionQueueMax, long ShadowQueued, long ShadowCompleted, long ShadowDropped, long ShadowStale, long ShadowFailures, long ShadowNoSnapshot,
    long ImpressionListsDropped, long ImpressionRows, double ShadowJobP50Ms, double ShadowJobP95Ms, double SnapshotMegabytes, double HeapMegabytesAfter);

/// <summary>
/// In-process operational test of the shadow pipeline on the 12K perf database: the same request script (Home / Swipe / "Sana özel" for
/// many users, through the real services and the real hosted workers) with shadow off and on, at a representative paced rate and as a
/// closed-loop burst. Compares request latency (the only thing a user feels), database work per request (pg_stat_database deltas),
/// queue depth, drops, stale jobs and failures, and the memory the snapshot holds. Refuses the production database.
/// </summary>
public static class ShadowLoadTest
{
    public static async Task<IReadOnlyList<LoadRun>> RunAsync(string connectionString, int rounds = 3, bool showcase = true)
    {
        var scenarios = new[]
        {
            new LoadScenario("paced 25 req/s", 25, 16, 1_000),
            new LoadScenario("burst (closed loop)", null, 16, 1_500),
        };
        var configs = new[]
        {
            new LoadConfig("shadow off", false, 0),
            new LoadConfig("shadow 5 %", true, 0.05),
            new LoadConfig("shadow 100 %", true, 1.0),
        };

        var results = new List<LoadRun>();
        for (var round = 0; round < rounds; round++)
            foreach (var scenario in scenarios)
                foreach (var config in round % 2 == 0 ? configs : configs.AsEnumerable().Reverse())
                {
                    var run = await RunOneAsync(connectionString, scenario, config);
                    Console.WriteLine(run);
                    results.Add(run);
                }
        if (showcase)
        {
            // A last run whose rows STAY in the database (health sampling on, synthetic follow-up interactions added) so the validation report
            // can be produced end to end on this database. The follow-ups are fabricated: they validate the tooling, they say nothing about V1 or V2.
            var run = await RunOneAsync(connectionString, scenarios[0], configs[2], keepRows: true);
            Console.WriteLine(run);
            results.Add(run with { Config = "shadow 100 % (showcase)" });
        }
        return results;
    }

    /// <summary>Adds invented later interactions to the rows a run left behind: 6 % likes and 2 % dislikes of served titles, 3 % likes of suggestions V1 did not show.</summary>
    private static async Task SimulateOutcomesAsync(IServiceProvider provider)
    {
        var random = new Random(20260930);
        await LatencyBenchmark.WithScope(provider, async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var served = await db.RecommendationImpressions.AsNoTracking().ToListAsync();
            var shown = served.Select(i => (i.UserId, i.ShownAtUtc, i.MediaId)).ToHashSet();
            var suggestions = await db.ShadowRecommendations.AsNoTracking().ToListAsync();
            var events = new List<CineMatch.Domain.Interactions.InteractionEvent>();
            foreach (var i in served)
            {
                var roll = random.NextDouble();
                var type = roll < 0.06 ? CineMatch.Domain.Interactions.InteractionType.Liked : roll < 0.08 ? CineMatch.Domain.Interactions.InteractionType.Disliked : (CineMatch.Domain.Interactions.InteractionType?)null;
                if (type is { } t)
                    events.Add(CineMatch.Domain.Interactions.InteractionEvent.Record(i.UserId, i.MediaId, t, i.Surface == CineMatch.Domain.Recommendations.RecommendationSurface.Swipe
                        ? CineMatch.Domain.Interactions.InteractionSource.Swipe : CineMatch.Domain.Interactions.InteractionSource.Home, i.ShownAtUtc.AddSeconds(random.Next(5, 1_200))));
            }
            foreach (var s in suggestions.Where(s => !shown.Contains((s.UserId, s.ShownAtUtc, s.MediaId))))
                if (random.NextDouble() < 0.03)
                    events.Add(CineMatch.Domain.Interactions.InteractionEvent.Record(s.UserId, s.MediaId, CineMatch.Domain.Interactions.InteractionType.Liked,
                        CineMatch.Domain.Interactions.InteractionSource.Detail, s.ShownAtUtc.AddSeconds(random.Next(5, 1_200))));
            db.InteractionEvents.AddRange(events);
            return await db.SaveChangesAsync();
        });
    }

    private static async Task<LoadRun> RunOneAsync(string connectionString, LoadScenario scenario, LoadConfig config, bool keepRows = false)
    {
        var overrides = new Dictionary<string, string?>
        {
            ["Recommendations:Shadow:Enabled"] = config.ShadowEnabled.ToString(),
            ["Recommendations:Shadow:SampleRate"] = config.SampleRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Recommendations:Impressions:FlushInterval"] = "00:00:00.500",
            ["Recommendations:Health:Enabled"] = keepRows.ToString(),
            ["Recommendations:Health:Interval"] = "00:00:02",
        };

        await using (var reset = LatencyBenchmark.BuildProvider(connectionString))
            await LatencyBenchmark.WithScope(reset, sp => sp.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(
                "TRUNCATE recommendation_impressions, shadow_comparisons, shadow_recommendations, recommendation_health_samples"));

        var heapBefore = Megabytes();
        await using var provider = LatencyBenchmark.BuildProvider(connectionString, overrides);
        var hosted = provider.GetServices<IHostedService>().ToList();
        foreach (var service in hosted) await service.StartAsync(CancellationToken.None);
        var snapshots = provider.GetRequiredService<V2SnapshotService>();
        if (config.ShadowEnabled)
            for (var i = 0; i < 600 && snapshots.Current is null; i++) await Task.Delay(100); // the first snapshot (about half a second)
        var snapshotMegabytes = config.ShadowEnabled ? Math.Max(0, Megabytes() - heapBefore) : 0;

        var users = await LatencyBenchmark.WithScope(provider, sp => sp.GetRequiredService<AppDbContext>().Users.OrderBy(u => u.Id).Select(u => u.Id).Take(1_500).ToListAsync());
        var metrics = provider.GetRequiredService<RecommendationMetrics>();

        // Warm-up: a cold provider makes the first requests slow (JIT, EF query cache, connection pool). Those requests are not measured,
        // their measurement rows are removed and their counters subtracted, so p95 compares steady states.
        var warm = new SemaphoreSlim(8);
        await Task.WhenAll(Enumerable.Range(0, 150).Select(async i =>
        {
            await warm.WaitAsync();
            try { await LatencyBenchmark.WithScope(provider, sp => RequestAsync(sp, i, users[(users.Count - 1 - i) % users.Count])); }
            finally { warm.Release(); }
        }));
        for (var i = 0; i < 100; i++)
        {
            var m = metrics.Snapshot();
            if (m.ShadowCompleted + m.ShadowFailures + m.ShadowStale >= m.ShadowQueued) break;
            await Task.Delay(100);
        }
        await Task.Delay(1_500);
        await LatencyBenchmark.WithScope(provider, sp => sp.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(
            "TRUNCATE recommendation_impressions, shadow_comparisons, shadow_recommendations, recommendation_health_samples"));
        var baseline = metrics.Snapshot();
        metrics.TakeQueueMaxima();
        var before = await DbStatsAsync(connectionString);

        var latencies = new double[scenario.Requests];
        var gate = new SemaphoreSlim(scenario.Concurrency);
        var wall = Stopwatch.StartNew();
        var tasks = new List<Task>(scenario.Requests);
        for (var i = 0; i < scenario.Requests; i++)
        {
            if (scenario.RatePerSecond is { } rate)
            {
                var due = TimeSpan.FromSeconds(i / rate);
                if (due > wall.Elapsed) await Task.Delay(due - wall.Elapsed);
            }
            await gate.WaitAsync();
            var index = i;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var user = users[index % users.Count];
                    var t = Stopwatch.StartNew();
                    await LatencyBenchmark.WithScope(provider, sp => RequestAsync(sp, index, user));
                    latencies[index] = t.Elapsed.TotalMilliseconds;
                }
                finally { gate.Release(); }
            }));
        }
        await Task.WhenAll(tasks);
        wall.Stop();

        // Let the workers drain (a long backlog is itself a finding: it is reported as drops/stale, not waited on forever).
        for (var i = 0; i < 600; i++)
        {
            var m = metrics.Snapshot();
            if (m.ShadowCompleted + m.ShadowFailures + m.ShadowStale - baseline.ShadowCompleted - baseline.ShadowFailures - baseline.ShadowStale >= m.ShadowQueued - baseline.ShadowQueued) break;
            await Task.Delay(100);
        }
        await Task.Delay(1_200);
        await Task.Delay(2_000); // let pg_stat_database catch up
        var after = await DbStatsAsync(connectionString);
        var total = metrics.Snapshot();
        var final = new RecommendationMetricsSnapshot(
            total.ImpressionListsQueued - baseline.ImpressionListsQueued, total.ImpressionListsDropped - baseline.ImpressionListsDropped, total.ImpressionRowsWritten - baseline.ImpressionRowsWritten,
            total.ImpressionWriteFailures - baseline.ImpressionWriteFailures, total.ShadowQueued - baseline.ShadowQueued, total.ShadowDropped - baseline.ShadowDropped,
            total.ShadowStale - baseline.ShadowStale, total.ShadowCompleted - baseline.ShadowCompleted, total.ShadowFailures - baseline.ShadowFailures,
            total.ShadowNoSnapshot - baseline.ShadowNoSnapshot, total.ObserverFailures - baseline.ObserverFailures);
        var (impressionMax, shadowMax) = metrics.TakeQueueMaxima();

        var shadowMs = await LatencyBenchmark.WithScope(provider, sp => sp.GetRequiredService<AppDbContext>().ShadowComparisons.AsNoTracking().Select(c => (double)c.ShadowLatencyMs).ToListAsync());
        var impressionRows = await LatencyBenchmark.WithScope(provider, sp => sp.GetRequiredService<AppDbContext>().RecommendationImpressions.CountAsync());
        var heapAfter = Megabytes();

        if (keepRows) await SimulateOutcomesAsync(provider);
        foreach (var service in Enumerable.Reverse(hosted)) await service.StopAsync(CancellationToken.None);
        double PerRequest(long delta) => Math.Round(delta / (double)scenario.Requests, 2);
        return new LoadRun(scenario.Name, config.Label, scenario.Requests, Math.Round(wall.Elapsed.TotalSeconds, 1), Math.Round(scenario.Requests / wall.Elapsed.TotalSeconds, 1),
            Math.Round(RankingMetrics.Percentile(latencies, 0.5), 1), Math.Round(RankingMetrics.Percentile(latencies, 0.95), 1), Math.Round(latencies.Max(), 1),
            PerRequest(after.Transactions - before.Transactions), PerRequest(after.TuplesReturned - before.TuplesReturned), PerRequest(after.TuplesInserted - before.TuplesInserted),
            PerRequest(after.BufferHits - before.BufferHits), shadowMax, impressionMax,
            final.ShadowQueued, final.ShadowCompleted, final.ShadowDropped, final.ShadowStale, final.ShadowFailures, final.ShadowNoSnapshot, final.ImpressionListsDropped, impressionRows,
            shadowMs.Count == 0 ? 0 : Math.Round(RankingMetrics.Percentile(shadowMs, 0.5), 1), shadowMs.Count == 0 ? 0 : Math.Round(RankingMetrics.Percentile(shadowMs, 0.95), 1),
            Math.Round(snapshotMegabytes, 1), Math.Round(heapAfter, 1));
    }

    private static Task RequestAsync(IServiceProvider sp, int index, Guid user) => (index % 10) switch
    {
        < 5 => sp.GetRequiredService<IHomeFeedService>().GetAsync(user, default),
        < 8 => sp.GetRequiredService<ISwipeService>().GetBatchAsync(user, new SwipeBatchRequest(20, []), default),
        _ => sp.GetRequiredService<ICatalogBrowseService>().QueryAsync(new CatalogQuery(Sort: CatalogSort.Match, PageSize: 24), user, default),
    };

    private sealed record DbStats(long Transactions, long TuplesReturned, long TuplesInserted, long BufferHits);

    private static async Task<DbStats> DbStatsAsync(string connectionString)
    {
        await Task.Delay(500);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT xact_commit + xact_rollback, tup_returned, tup_inserted, blks_hit FROM pg_stat_database WHERE datname = current_database()", connection);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new DbStats(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3));
    }

    private static double Megabytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return GC.GetTotalMemory(true) / 1_048_576.0;
    }
}
