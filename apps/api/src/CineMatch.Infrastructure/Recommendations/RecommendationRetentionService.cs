using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Retention of the measurement tables: every <see cref="RetentionOptions.SweepInterval"/> rows older than the configured age are
/// deleted in bounded batches (short locks, no long transaction on a big table). Impressions, shadow comparisons and shadow suggestions default
/// to 30 days, health samples to 90 days.
/// </summary>
public sealed class RecommendationRetentionService(
    IServiceScopeFactory scopes,
    IOptions<RetentionOptions> options,
    TimeProvider timeProvider,
    ILogger<RecommendationRetentionService> logger,
    CineMatch.Application.Abstractions.IOperationalSignals? signals = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); // never compete with startup
            using var timer = new PeriodicTimer(options.Value.SweepInterval);
            do
            {
                try
                {
                    var removed = await SweepAsync(stoppingToken);
                    if (removed.Total > 0)
                        logger.LogInformation("Recommendation retention removed {Impressions} impression(s), {Comparisons} shadow comparison(s), {Suggestions} shadow suggestion(s) and {Samples} health sample(s)",
                            removed.Impressions, removed.ShadowComparisons, removed.ShadowRecommendations, removed.HealthSamples);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    signals?.Record(CineMatch.Application.Abstractions.OperationalSignal.WorkerFailure);
                    logger.LogWarning("Recommendation retention sweep failed ({ExceptionType})", ex.GetType().Name);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    /// <summary>One sweep of every measurement table; returns the number of rows removed per table. Public for tests.</summary>
    public async Task<RetentionResult> SweepAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var batch = Math.Max(1, settings.BatchSize);
        var impressions = await DeleteOldAsync(db, Table.Impressions, now - settings.Impressions, batch, cancellationToken);
        var comparisons = await DeleteOldAsync(db, Table.Comparisons, now - settings.ShadowComparisons, batch, cancellationToken);
        var suggestions = await DeleteOldAsync(db, Table.Suggestions, now - settings.ShadowRecommendations, batch, cancellationToken);
        var samples = await DeleteOldAsync(db, Table.Samples, now - settings.HealthSamples, batch, cancellationToken);
        return new RetentionResult(impressions, comparisons, suggestions, samples);
    }

    private enum Table
    {
        Impressions,
        Comparisons,
        Suggestions,
        Samples,
    }

    // One constant statement per table: nothing is ever concatenated into SQL.
    private static async Task<int> DeleteOldAsync(AppDbContext db, Table table, DateTime cutoff, int batch, CancellationToken cancellationToken)
    {
        var total = 0;
        int deleted;
        do
        {
            deleted = table switch
            {
                Table.Impressions => await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM recommendation_impressions WHERE id IN (SELECT id FROM recommendation_impressions WHERE shown_at_utc < {cutoff} LIMIT {batch})", cancellationToken),
                Table.Comparisons => await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM shadow_comparisons WHERE id IN (SELECT id FROM shadow_comparisons WHERE created_at_utc < {cutoff} LIMIT {batch})", cancellationToken),
                Table.Suggestions => await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM shadow_recommendations WHERE id IN (SELECT id FROM shadow_recommendations WHERE shown_at_utc < {cutoff} LIMIT {batch})", cancellationToken),
                _ => await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM recommendation_health_samples WHERE id IN (SELECT id FROM recommendation_health_samples WHERE sampled_at_utc < {cutoff} LIMIT {batch})", cancellationToken),
            };
            total += deleted;
        }
        while (deleted >= batch);
        return total;
    }
}

/// <summary>Rows removed by one retention sweep.</summary>
public sealed record RetentionResult(int Impressions, int ShadowComparisons, int ShadowRecommendations, int HealthSamples)
{
    public int Total => Impressions + ShadowComparisons + ShadowRecommendations + HealthSamples;
}
