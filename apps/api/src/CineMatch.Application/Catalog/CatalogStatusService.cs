using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Catalog;

public sealed record CatalogRunDto(
    CatalogSyncStatus Status, DateTime StartedAtUtc, DateTime? CompletedAtUtc,
    int Batches, int Inserted, int Updated, int Skipped, int Failures, string? LastError);

public sealed record CatalogStatusDto(
    string? Provider,
    int TotalMedia,
    int Movies,
    int TvShows,
    int PendingEnrichment,
    CatalogRunDto? LastDiscovery,
    CatalogRunDto? LastEnrichment,
    CatalogRunDto? LastTrends);

public interface ICatalogStatusService
{
    Task<CatalogStatusDto> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Diagnostic snapshot for health checks (no admin UI yet).</summary>
public sealed class CatalogStatusService(
    IAppDbContext db,
    IEnumerable<IMovieMetadataProvider> providers,
    IOptions<CatalogSyncOptions> options,
    TimeProvider timeProvider) : ICatalogStatusService
{
    public async Task<CatalogStatusDto> GetAsync(CancellationToken cancellationToken)
    {
        var provider = providers.FirstOrDefault()?.Name;
        var staleBefore = timeProvider.GetUtcNow().UtcDateTime - options.Value.DetailsMaxAge;

        var byType = await db.Media
            .GroupBy(m => m.Type)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var pending = provider is null ? 0 : await db.Media.CountAsync(m =>
            m.ExternalIds.Any(e => e.Provider == provider)
            && (m.EnrichmentRequestedAtUtc != null || m.DetailsSyncedAtUtc == null || m.DetailsSyncedAtUtc < staleBefore || m.DetailsProvider != provider), cancellationToken);

        return new CatalogStatusDto(
            provider,
            byType.Sum(t => t.Count),
            byType.Where(t => t.Key == MediaType.Movie).Sum(t => t.Count),
            byType.Where(t => t.Key == MediaType.TvShow).Sum(t => t.Count),
            pending,
            await LastRunAsync(CatalogSyncKind.Discovery, provider, cancellationToken),
            await LastRunAsync(CatalogSyncKind.Enrichment, provider, cancellationToken),
            await LastRunAsync(CatalogSyncKind.Trends, provider, cancellationToken));
    }

    private Task<CatalogRunDto?> LastRunAsync(CatalogSyncKind kind, string? provider, CancellationToken cancellationToken) =>
        db.CatalogSyncRuns
            .AsNoTracking()
            .Where(r => r.Kind == kind && (provider == null || r.Provider == provider))
            .OrderByDescending(r => r.StartedAtUtc)
            .Select(r => new CatalogRunDto(r.Status, r.StartedAtUtc, r.CompletedAtUtc, r.PagesProcessed, r.Inserted, r.Updated, r.Skipped, r.Failures, r.LastError))
            .FirstOrDefaultAsync(cancellationToken);
}
