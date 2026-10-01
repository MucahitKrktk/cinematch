using CineMatch.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Catalog;

public static class CatalogQueries
{
    /// <summary>Shared popularity reference for match scoring (indexed; one cheap query per request).</summary>
    public static async Task<double> PopularityCeilingAsync(this IAppDbContext db, CancellationToken cancellationToken) =>
        await db.Media.Where(m => !m.IsAdult).MaxAsync(m => (double?)m.Popularity, cancellationToken) ?? 1;
}
