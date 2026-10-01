using CineMatch.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Catalog;

/// <summary>
/// Lets features (e.g. Movie Detail) ask for full details without knowing any provider:
/// the title is flagged and background enrichment serves flagged titles first.
/// </summary>
public interface ICatalogEnrichmentRequests
{
    /// <summary>Returns false when the media does not exist.</summary>
    Task<bool> RequestAsync(Guid mediaId, CancellationToken cancellationToken);
}

public sealed class CatalogEnrichmentRequests(IAppDbContext db, TimeProvider timeProvider) : ICatalogEnrichmentRequests
{
    public async Task<bool> RequestAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        var media = await db.Media.FirstOrDefaultAsync(m => m.Id == mediaId, cancellationToken);
        if (media is null) return false;
        media.RequestEnrichment(timeProvider.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
