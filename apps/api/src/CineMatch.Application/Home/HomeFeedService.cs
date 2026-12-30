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
    private const int FeaturedCount = 8;
    private const int TodayCount = 6;
    /// <summary>At most this many of <see cref="TodayCount"/> may be films (or series), so both are always there.</summary>
    private const int TodayPerType = 4;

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
        var today = await TodayAsync(pool, excluded, cancellationToken);
        var trendingIds = trending.Select(t => t.Media.Id).Concat(today.Select(m => m.Id)).ToHashSet();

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
        var ranked = recommendationEngine.Rank(candidates, taste, ceiling).Take(RecommendationCount).ToList();
        var recommendations = ranked
            .Select(s => new RecommendedMediaDto(rowsById[s.MediaId].ToDto(artwork), s.MatchPercent))
            .ToList();

        if (userId is { } viewerId)
            observer.Served(new ServedRecommendations(viewerId, RecommendationSurface.Home,
                recommendations.Select((r, i) => new ServedItem(r.Media.Id, i + 1, r.MatchPercent)).ToList(),
                Stopwatch.GetElapsedTime(started).TotalMilliseconds, timeProvider.GetUtcNow().UtcDateTime, ShadowEligible: true));

        var featured = await OwnPicksAsync(userId, taste, ceiling, cancellationToken);
        var ownIds = featured.Select(p => p.Media.Id).ToHashSet();
        featured.AddRange(ranked
            .Where(s => !ownIds.Contains(s.MediaId) && rowsById[s.MediaId].BackdropPath is not null)
            .Take(FeaturedCount - featured.Count)
            .Select(s => new TonightPickDto(rowsById[s.MediaId].ToDto(artwork), s.MatchPercent, TonightSource.Recommendation, s.Reason)));

        var feedIds = recommendations.Select(r => r.Media.Id).Concat(trendingIds).ToList();
        var inWatchlist = userId is { } viewer
            ? await db.UserMediaInteractions
                .Where(i => i.UserId == viewer && i.InWatchlist && feedIds.Contains(i.MediaId))
                .Select(i => i.MediaId)
                .ToListAsync(cancellationToken)
            : [];

        return new HomeFeedDto(today, featured, recommendations, trending, DiscoveryCollections.Build(pool, artwork), inWatchlist);
    }

    /// <summary>
    /// What the member already chose but has not seen: the watchlist first, then the titles they called their kind.
    /// Each group is ranked by the engine and starts one place further every day, so the same title does not greet
    /// them every evening while the order stays stable within a day.
    /// </summary>
    private async Task<List<TonightPickDto>> OwnPicksAsync(Guid? userId, TasteProfile taste, double ceiling, CancellationToken cancellationToken)
    {
        if (userId is not { } id) return [];

        var picks = new List<TonightPickDto>();
        var day = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime).DayNumber;
        foreach (var source in (TonightSource[])[TonightSource.Watchlist, TonightSource.Taste])
        {
            var room = FeaturedCount - picks.Count;
            if (room <= 0) break;

            var states = db.UserMediaInteractions.AsNoTracking().Where(i => i.UserId == id && !i.IsWatched);
            states = source == TonightSource.Watchlist
                ? states.Where(i => i.InWatchlist && i.Reaction != Reaction.Dislike)
                : states.Where(i => !i.InWatchlist && i.Reaction == Reaction.Like);
            var rows = await db.Media.AsNoTracking()
                .Where(m => !m.IsAdult && m.BackdropPath != null && states.Any(i => i.MediaId == m.Id))
                .OrderByDescending(m => m.Popularity).ThenBy(m => m.Id)
                .Take(CandidatePoolSize)
                .SelectSummaryRows()
                .ToDictionaryAsync(r => r.Id, cancellationToken);
            if (rows.Count == 0) continue;

            var ranked = recommendationEngine.Rank(
                rows.Values.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList(), taste, ceiling);
            var start = day % ranked.Count;
            picks.AddRange(ranked.Skip(start).Concat(ranked.Take(start)).Take(room)
                .Select(s => new TonightPickDto(rows[s.MediaId].ToDto(artwork), s.MatchPercent, source, s.Reason)));
        }
        return picks;
    }

    /// <summary>
    /// "Bugün öne çıkanlar": the top of the provider's daily list, without what the viewer already judged. Short of
    /// titles (no list yet, or most of it seen), the most popular ones fill the row.
    /// </summary>
    private async Task<List<MediaSummaryDto>> TodayAsync(IReadOnlyList<MediaSummaryRow> pool, HashSet<Guid> excluded, CancellationToken cancellationToken)
    {
        var ids = await db.TrendList(TrendWindow.Day, TrendScope.All).Select(t => t.MediaId).ToListAsync(cancellationToken);
        var rows = await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id) && !m.IsAdult).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);
        var ordered = ids.Where(rows.ContainsKey).Select(id => rows[id]).Concat(pool)
            .Where(r => r.BackdropPath is not null && !excluded.Contains(r.Id))
            .DistinctBy(r => r.Id);

        var picked = new List<MediaSummaryRow>();
        foreach (var row in ordered)
        {
            if (picked.Count == TodayCount) break;
            if (picked.Count(p => p.Type == row.Type) < TodayPerType) picked.Add(row);
        }
        return picked.Select(r => r.ToDto(artwork)).ToList();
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
