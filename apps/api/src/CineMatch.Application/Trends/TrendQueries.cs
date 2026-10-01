using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Trends;

public static class TrendQueries
{
    /// <summary>One provider trending list (<c>media_trends</c>, imported by the catalog sync) in rank order. Shared by Trends and Home.</summary>
    public static IQueryable<MediaTrend> TrendList(this IAppDbContext db, TrendWindow window, TrendScope scope) =>
        db.MediaTrends.AsNoTracking().Where(t => t.Window == window && t.Scope == scope).OrderBy(t => t.Rank);
}
