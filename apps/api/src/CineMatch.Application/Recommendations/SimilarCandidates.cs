using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Recommendations;

public static class SimilarCandidates
{
    private const int Max = 300;

    /// <summary>
    /// The titles closest to what the member liked, for candidate pools that otherwise only hold the popular ones.
    /// </summary>
    public static async Task<IReadOnlyList<MediaSummaryRow>> SimilarRowsAsync(
        this IAppDbContext db, TasteProfile taste, Func<Guid, bool> wanted, CancellationToken cancellationToken)
    {
        var ids = taste.Similar
            .Where(s => wanted(s.Key))
            .OrderByDescending(s => s.Value.Strength).ThenBy(s => s.Key)
            .Take(Max)
            .Select(s => s.Key)
            .ToList();
        if (ids.Count == 0) return [];
        return await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id) && !m.IsAdult).SelectSummaryRows().ToListAsync(cancellationToken);
    }
}
