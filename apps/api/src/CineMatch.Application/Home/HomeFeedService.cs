using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Catalog;
using System.Diagnostics;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.Observation;
using CineMatch.Application.Trends;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Home;

public interface IHomeFeedService
{
    Task<HomeFeedDto> GetAsync(Guid? userId, CancellationToken cancellationToken);
}

public sealed class HomeFeedService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    IArtworkUrlResolver artwork,
    IRecommendationObserver observer,
    TimeProvider timeProvider) : IHomeFeedService
{
    private const int CandidatePoolSize = 500;
    private const int TrendingCount = 10;
    private const int RecommendationCount = 10;
    private const int FeaturedCount = 5;

    public async Task<HomeFeedDto> GetAsync(Guid? userId, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var pool = await db.Media
            .AsNoTracking()
            .Where(m => !m.IsAdult)
            .OrderByDescending(m => m.Popularity)
            .Take(CandidatePoolSize)
            .SelectSummaryRows()
            .ToListAsync(cancellationToken);

        var excluded = userId is { } id
            ? (await db.UserMediaInteractions
                .AsNoTracking()
                .Where(i => i.UserId == id)
                .Where(HomeExclusion.CurrentPredicate)
                .Select(i => i.MediaId)
                .ToListAsync(cancellationToken)).ToHashSet()
            : [];

        var trending = await TrendingAsync(pool, cancellationToken);
        var trendingIds = trending.Select(t => t.Media.Id).ToHashSet();

        // Same engine and taste as Swipe, so a title shows the same match % everywhere.
        var taste = await tasteProfiles.BuildAsync(userId, cancellationToken);

        // Home rows should not repeat each other; trending already covers the most popular titles.
        var rowsById = pool.ToDictionary(r => r.Id);
        foreach (var row in await db.SimilarRowsAsync(taste, id => !excluded.Contains(id) && !rowsById.ContainsKey(id), cancellationToken))
            rowsById.Add(row.Id, row);
        var candidates = rowsById.Values
            .Where(r => !trendingIds.Contains(r.Id) && !excluded.Contains(r.Id))
            .Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres))
            .ToList();
        var ceiling = await db.PopularityCeilingAsync(cancellationToken);
        var recommendations = recommendationEngine
            .Rank(candidates, taste, ceiling)
            .Take(RecommendationCount)
            .Select(s => new RecommendedMediaDto(rowsById[s.MediaId].ToDto(artwork), s.MatchPercent))
            .ToList();

        if (userId is { } viewerId)
            observer.Served(new ServedRecommendations(viewerId, RecommendationSurface.Home,
                recommendations.Select((r, i) => new ServedItem(r.Media.Id, i + 1, r.MatchPercent)).ToList(),
                Stopwatch.GetElapsedTime(started).TotalMilliseconds, timeProvider.GetUtcNow().UtcDateTime, ShadowEligible: true));

        var featured = recommendations
            .Where(r => r.Media.BackdropUrl is not null)
            .Take(FeaturedCount)
            .ToList();

        var feedIds = recommendations.Select(r => r.Media.Id).Concat(trending.Select(t => t.Media.Id)).ToList();
        var inWatchlist = userId is { } viewer
            ? await db.UserMediaInteractions
                .Where(i => i.UserId == viewer && i.InWatchlist && feedIds.Contains(i.MediaId))
                .Select(i => i.MediaId)
                .ToListAsync(cancellationToken)
            : [];

        return new HomeFeedDto(featured, recommendations, trending, DiscoveryCollections.Build(pool, artwork), inWatchlist);
    }

    /// <summary>
    /// "Bu hafta yükselenler": the provider's weekly trend list with its ranks — the same source as the Trends screen.
    /// Until a list has been imported (fresh install, no provider), the most popular titles stand in.
    /// </summary>
    private async Task<List<RankedMediaDto>> TrendingAsync(IReadOnlyList<MediaSummaryRow> pool, CancellationToken cancellationToken)
    {
        var ranked = await db.TrendList(TrendWindow.Week, TrendScope.All)
            .Take(TrendingCount)
            .Select(t => new { t.Rank, t.MediaId })
            .ToListAsync(cancellationToken);
        if (ranked.Count == 0)
            return pool.Take(TrendingCount).Select((row, index) => new RankedMediaDto(index + 1, row.ToDto(artwork))).ToList(); // pool is popularity-ordered

        var ids = ranked.Select(t => t.MediaId).ToList();
        var rows = await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id)).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);
        return ranked.Where(t => rows.ContainsKey(t.MediaId)).Select(t => new RankedMediaDto(t.Rank, rows[t.MediaId].ToDto(artwork))).ToList();
    }
}
