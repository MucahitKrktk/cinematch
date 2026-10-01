using System.Diagnostics;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Evaluation.Recommenders;
using CineMatch.Evaluation.Metrics;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CineMatch.Evaluation.Latency;

/// <summary>
/// V2 shadow latency on the perf database (same users, runs and warm-ups as <see cref="LatencyBenchmark"/>): the full
/// Phase 13B.2 pipeline via <see cref="V2Shadow"/> — per call a fresh scope loads the user's states and events and runs
/// candidate generation, scoring and composition on the catalog snapshot. Snapshot build time is reported separately.
/// </summary>
public static class V2LatencyBenchmark
{
    public static async Task<(IReadOnlyList<LatencyResult> Results, double StatsBuildMs)> RunAsync(string connectionString, int runs = 40, int warmup = 3)
    {
        await using var provider = LatencyBenchmark.BuildProvider(connectionString);
        var sw = Stopwatch.StartNew();
        var pipeline = await LatencyBenchmark.WithScope(provider, sp => V2Shadow.SnapshotAsync(sp.GetRequiredService<AppDbContext>(), EngineV2Options.Default));
        var snapshotMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1);

        var results = new List<LatencyResult>();
        foreach (var email in LatencyBenchmark.Users)
        {
            var (userId, interactions) = await LatencyBenchmark.WithScope(provider, async sp =>
            {
                var db = sp.GetRequiredService<AppDbContext>();
                var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
                return (id, await db.UserMediaInteractions.CountAsync(i => i.UserId == id));
            });
            foreach (var surface in new[] { SurfaceV2.Home, SurfaceV2.Swipe, SurfaceV2.ForYou })
            {
                var count = surface == SurfaceV2.Swipe ? 20 : 24;
                Func<IServiceProvider, Task> call = sp => V2Shadow.RecommendAsync(sp.GetRequiredService<AppDbContext>(), pipeline, userId, surface, count, DateTime.UtcNow);
                for (var i = 0; i < warmup; i++) await LatencyBenchmark.WithScope(provider, call);
                var times = new List<double>();
                for (var i = 0; i < runs; i++)
                {
                    var t = Stopwatch.StartNew();
                    await LatencyBenchmark.WithScope(provider, call);
                    times.Add(t.Elapsed.TotalMilliseconds);
                }
                results.Add(new LatencyResult(surface.ToString(), email.Split('@')[0], interactions, runs,
                    Math.Round(RankingMetrics.Percentile(times, 0.5), 1), Math.Round(RankingMetrics.Percentile(times, 0.95), 1), Math.Round(times.Max(), 1)));
            }
        }
        return (results, snapshotMs);
    }
}
