using CineMatch.Application.Recommendations.Observation;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Writes served lists as impressions, off the request path: batches whatever the queue holds every
/// <see cref="ImpressionOptions.FlushInterval"/> into one transaction. A failed write (database unavailable, a user or title deleted
/// in the meantime) loses only impressions — never a response — and is counted and logged by exception type only.
/// On shutdown the queue is flushed once, best effort.
/// </summary>
public sealed class ImpressionWriterService(
    WorkQueue<ServedRecommendations> queue,
    IServiceScopeFactory scopes,
    RecommendationMetrics metrics,
    IOptionsMonitor<ImpressionOptions> options,
    ILogger<ImpressionWriterService> logger,
    CineMatch.Application.Abstractions.IOperationalSignals? signals = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Never exits early: the flag is live (the observer stops enqueueing when it is off), so a worker that is
        // waiting on an empty queue costs nothing and needs no restart when impressions are switched on later.
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                var settings = options.CurrentValue;
                await Task.Delay(settings.FlushInterval, stoppingToken); // let a batch fill
                await FlushAsync(settings.BatchSize, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
        finally
        {
            await FlushRemainingAsync(options.CurrentValue.BatchSize);
        }
    }

    /// <summary>Writes everything currently queued (in batches). Public for tests.</summary>
    public async Task FlushAsync(int batchSize, CancellationToken cancellationToken)
    {
        while (queue.Reader.Count > 0)
        {
            var batch = new List<ServedRecommendations>(batchSize);
            while (batch.Count < batchSize && queue.Reader.TryRead(out var served)) batch.Add(served);
            if (batch.Count == 0) return;
            await WriteAsync(batch, cancellationToken);
        }
    }

    private async Task FlushRemainingAsync(int batchSize)
    {
        using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            await FlushAsync(batchSize, grace.Token);
        }
        catch (OperationCanceledException)
        {
            // out of grace time: the rest is measurement data, not user data
        }
    }

    private async Task WriteAsync(IReadOnlyList<ServedRecommendations> batch, CancellationToken cancellationToken)
    {
        if (await TryWriteAsync(batch, cancellationToken)) return;
        if (batch.Count == 1 || cancellationToken.IsCancellationRequested) return;
        // One bad list (its user or a title vanished meanwhile) must not cost the others: retry one by one.
        foreach (var served in batch) await TryWriteAsync([served], cancellationToken);
    }

    private async Task<bool> TryWriteAsync(IReadOnlyList<ServedRecommendations> batch, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var rows = batch.SelectMany(s => s.Items.Select(i => RecommendationImpression.Create(
                s.UserId, i.MediaId, s.Surface, i.Position, s.EngineVersion, candidateSources: 0, i.MatchPercent, confidence: null, s.ShownAtUtc))).ToList();
            db.RecommendationImpressions.AddRange(rows);
            await db.SaveChangesAsync(cancellationToken);
            metrics.ImpressionRowsWritten(rows.Count);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            metrics.ImpressionWriteFailed();
            signals?.Record(CineMatch.Application.Abstractions.OperationalSignal.WorkerFailure);
            logger.LogWarning("Impression write failed ({ExceptionType}); {Lists} served list(s) were not recorded", ex.GetType().Name, batch.Count);
            return false;
        }
    }
}
