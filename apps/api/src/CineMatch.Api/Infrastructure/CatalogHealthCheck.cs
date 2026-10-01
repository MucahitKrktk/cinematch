using CineMatch.Application.Catalog;
using CineMatch.Domain.Catalog;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CineMatch.Api.Infrastructure;

/// <summary>
/// Catalog diagnostics without an admin UI. Degraded (never Unhealthy) when sync has problems:
/// the API keeps serving the existing catalog even if the provider is down.
/// </summary>
internal sealed class CatalogHealthCheck(ICatalogStatusService status) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var s = await status.GetAsync(cancellationToken);
        var data = new Dictionary<string, object>
        {
            ["provider"] = s.Provider ?? "none",
            ["totalMedia"] = s.TotalMedia,
            ["movies"] = s.Movies,
            ["tvShows"] = s.TvShows,
            ["pendingEnrichment"] = s.PendingEnrichment,
        };
        if (s.LastDiscovery is { } discovery) data["lastDiscovery"] = discovery;
        if (s.LastEnrichment is { } enrichment) data["lastEnrichment"] = enrichment;
        if (s.LastTrends is { } trends) data["lastTrends"] = trends;

        if (s.TotalMedia == 0)
            return HealthCheckResult.Degraded("Catalog is empty; initial sync pending or no provider configured.", data: data);
        if (s.Provider is null)
            return HealthCheckResult.Degraded("No catalog provider configured; serving the existing catalog without sync.", data: data);
        if (s.LastDiscovery?.Status is CatalogSyncStatus.Failed or CatalogSyncStatus.PartiallyFailed)
            return HealthCheckResult.Degraded($"Last catalog discovery {s.LastDiscovery.Status}.", data: data);
        return HealthCheckResult.Healthy("Catalog available.", data);
    }
}
