using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Domain.Catalog;
using CineMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>Reads the catalog features V2 needs and turns them into a snapshot. Runs in the background, never in a request.</summary>
public static class V2SnapshotBuilder
{
    public const int HomeTrendingCount = 10;

    public static async Task<RecommenderV2> BuildAsync(AppDbContext db, EngineV2Options options, CancellationToken cancellationToken)
    {
        var titles = await LoadFeaturesAsync(db.Media.Where(m => !m.IsAdult), cancellationToken);
        var trend = await db.MediaTrends.Where(t => t.Window == TrendWindow.Week && t.Scope == TrendScope.All)
            .OrderBy(t => t.Rank).Select(t => t.MediaId).Take(HomeTrendingCount).ToListAsync(cancellationToken);
        return new RecommenderV2(CatalogIndexV2.Build(titles, trend, options));
    }

    /// <summary>
    /// A cheap fingerprint of everything the snapshot is built from (visible titles and when they, their details, ratings and the trend
    /// list last changed). Different fingerprint ⇒ rebuild; equal ⇒ nothing to do.
    /// </summary>
    public static async Task<string> ProbeVersionAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var media = await db.Media.Where(m => !m.IsAdult).GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Updated = g.Max(m => (DateTime?)m.UpdatedAtUtc), Details = g.Max(m => m.DetailsSyncedAtUtc) })
            .FirstOrDefaultAsync(cancellationToken);
        var ratings = await db.Set<MediaRating>().MaxAsync(r => (DateTime?)r.UpdatedAtUtc, cancellationToken);
        var trends = await db.MediaTrends.MaxAsync(t => (DateTime?)t.CapturedAtUtc, cancellationToken);
        return $"{media?.Count ?? 0}:{media?.Updated?.Ticks}:{media?.Details?.Ticks}:{ratings?.Ticks}:{trends?.Ticks}";
    }

    public static async Task<List<TitleFeatures>> LoadFeaturesAsync(IQueryable<Media> query, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking().AsSplitQuery().Select(m => new
        {
            m.Id, m.Type, m.ReleaseYear, m.RuntimeMinutes, m.OriginalLanguage, m.Popularity, HasPoster = m.PosterPath != null,
            Genres = m.Genres.OrderBy(g => g.Position).Select(g => g.Genre.Name).ToList(),
            Directors = m.Credits.Where(c => c.Role == CreditRole.Director || c.Role == CreditRole.Creator).OrderBy(c => c.Order).Select(c => c.PersonId).ToList(),
            Cast = m.Credits.Where(c => c.Role == CreditRole.Cast).OrderBy(c => c.Order).Take(3).Select(c => c.PersonId).ToList(),
            Ratings = m.Ratings.Select(r => new { r.Source, r.Value, r.VoteCount }).ToList(),
        }).ToListAsync(cancellationToken);
        return rows.Select(m =>
        {
            var primary = MediaSummaryRow.PickPrimaryRating(m.Ratings.Select(r => new RatingDto(r.Source, r.Value)));
            var votes = primary is null ? null : m.Ratings.First(r => r.Source == primary.Source).VoteCount;
            return new TitleFeatures(m.Id, m.Type, m.Genres, m.Directors, m.Cast, m.ReleaseYear, m.OriginalLanguage, m.RuntimeMinutes,
                primary?.Value, votes is > 0 ? votes : null, m.Popularity, m.HasPoster);
        }).ToList();
    }
}
