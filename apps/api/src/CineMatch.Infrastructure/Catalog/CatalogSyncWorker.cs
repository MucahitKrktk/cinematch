using CineMatch.Application.Catalog;
using CineMatch.Infrastructure.Recommendations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Catalog;

/// <summary>
/// Keeps the local catalog fresh without blocking startup: periodic discovery (daily by default), provider trending
/// lists (every 6 h) plus small enrichment batches every cycle. Work is lock-protected, so several instances are safe.
/// </summary>
public sealed class CatalogSyncWorker(
    ICatalogSyncService sync,
    CatalogProviderSelection selection,
    IOptions<CatalogSyncOptions> options,
    IV2SnapshotProvider snapshots,
    ILogger<CatalogSyncWorker> logger,
    CineMatch.Application.Abstractions.IOperationalSignals? signals = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        switch (selection.Kind)
        {
            case CatalogProviderKind.Tmdb:
                logger.LogInformation("Catalog provider: TMDB");
                break;
            case CatalogProviderKind.Development:
                logger.LogWarning("TMDB credentials not configured; using the embedded development catalog (not for production)");
                break;
            default:
                logger.LogError("No catalog provider configured (set Tmdb__ReadAccessToken); serving the existing catalog without sync");
                return;
        }

        if (!settings.Enabled)
        {
            logger.LogInformation("Catalog sync worker disabled");
            return;
        }

        try
        {
            await Task.Delay(settings.InitialDelay, stoppingToken);
            using var timer = new PeriodicTimer(settings.PollInterval);
            do
            {
                await RunCycleAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    private async Task RunCycleAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (await sync.IsDiscoveryDueAsync(stoppingToken))
                await sync.RunDiscoveryAsync(stoppingToken);
            if (await sync.IsTrendsDueAsync(stoppingToken))
                await sync.RunTrendsAsync(stoppingToken);
            await sync.RunEnrichmentAsync(stoppingToken);
            snapshots.RequestRefresh(); // the catalog may have changed: the V2 snapshot re-checks its version (rebuilds only if it did)
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // A failed cycle (database briefly unavailable, provider timeout surfacing as TaskCanceledException, …) must
            // never kill the worker — an unhandled exception here would stop the whole host (BackgroundServiceExceptionBehavior).
            signals?.Record(CineMatch.Application.Abstractions.OperationalSignal.WorkerFailure);
            logger.LogError(ex, "Catalog sync cycle failed");
        }
    }
}
