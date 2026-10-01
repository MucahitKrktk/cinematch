using System.Diagnostics;
using CineMatch.Application;
using CineMatch.Application.Browse;
using CineMatch.Application.Details;
using CineMatch.Application.Home;
using CineMatch.Application.Swipe;
using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Metrics;
using CineMatch.Infrastructure;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace CineMatch.Evaluation.Latency;

public sealed record LatencyResult(string Surface, string User, int Interactions, int Runs, double P50Ms, double P95Ms, double MaxMs);

/// <summary>
/// Recommendation latency of the real production services (same DI registrations, a fresh scope per call as per request),
/// in-process, so HTTP and auth are excluded. Run against the 12K perf database (see README).
/// </summary>
public static class LatencyBenchmark
{
    public static readonly string[] Users = ["perf-new@example.com", "perf-light@example.com", "perf-mature@example.com", "perf-heavy@example.com"];

    public static async Task<IReadOnlyList<LatencyResult>> RunAsync(string connectionString, int runs = 40, int warmup = 3)
    {
        await using var provider = BuildProvider(connectionString);

        var results = new List<LatencyResult>();
        foreach (var email in Users)
        {
            var (userId, interactions) = await WithScope(provider, async sp =>
            {
                var db = sp.GetRequiredService<AppDbContext>();
                var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
                return (id, await db.UserMediaInteractions.CountAsync(i => i.UserId == id));
            });
            var sample = await WithScope(provider, sp => sp.GetRequiredService<AppDbContext>().Media.OrderByDescending(m => m.Popularity).Select(m => m.Id).FirstAsync());

            var surfaces = new (string Name, Func<IServiceProvider, Task> Call)[]
            {
                ("Home", sp => sp.GetRequiredService<IHomeFeedService>().GetAsync(userId, default)),
                ("Swipe", sp => sp.GetRequiredService<ISwipeService>().GetBatchAsync(userId, new SwipeBatchRequest(20, []), default)),
                ("ForYou", sp => sp.GetRequiredService<ICatalogBrowseService>().QueryAsync(new CatalogQuery(Sort: CatalogSort.Match, PageSize: 24), userId, default)),
                ("Similar", sp => sp.GetRequiredService<IMediaDetailService>().GetSimilarAsync(sample, userId, 12, default)),
            };
            foreach (var (name, call) in surfaces)
            {
                for (var i = 0; i < warmup; i++) await WithScope(provider, call);
                var times = new List<double>();
                for (var i = 0; i < runs; i++)
                {
                    var sw = Stopwatch.StartNew();
                    await WithScope(provider, call);
                    times.Add(sw.Elapsed.TotalMilliseconds);
                }
                results.Add(new LatencyResult(name, email.Split('@')[0], interactions, runs,
                    Math.Round(RankingMetrics.Percentile(times, 0.5), 1), Math.Round(RankingMetrics.Percentile(times, 0.95), 1), Math.Round(times.Max(), 1)));
            }
        }
        return results;
    }

    /// <summary>The API's DI registrations against <paramref name="connectionString"/> (never the production database).</summary>
    internal static ServiceProvider BuildProvider(string connectionString, IReadOnlyDictionary<string, string?>? overrides = null)
    {
        if (string.Equals(new NpgsqlConnectionStringBuilder(connectionString).Database, DbDatasetLoader.ProductionDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to benchmark against the production database.");

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Jwt:SigningKey"] = Convert.ToBase64String(new byte[48]) + "evaluation-only",
            ["Catalog:Sync:Enabled"] = "false",
            ["Catalog:AllowDevelopmentCatalog"] = "false",
            ["Tmdb:ReadAccessToken"] = "",
            ["Tmdb:ApiKey"] = "",
        }).AddEnvironmentVariables().AddInMemoryCollection(overrides ?? new Dictionary<string, string?>()).Build(); // e.g. Recommendations__Impressions__Enabled=false for an A/B of the measurement hook
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(configuration, new EvaluationEnvironment());
        return services.BuildServiceProvider();
    }

    internal static async Task<T> WithScope<T>(IServiceProvider provider, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = provider.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    internal static async Task WithScope(IServiceProvider provider, Func<IServiceProvider, Task> work)
    {
        await using var scope = provider.CreateAsyncScope();
        await work(scope.ServiceProvider);
    }

    internal sealed class EvaluationEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Evaluation";
        public string ApplicationName { get; set; } = "CineMatch.Evaluation";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
