using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Catalog;
using System.Diagnostics;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.Observation;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Swipe;

public interface ISwipeService
{
    Task<SwipeBatchDto> GetBatchAsync(Guid userId, SwipeBatchRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Candidate feed for Movie Swipe: excludes what the user already judged (or recently skipped),
/// ranks the rest with <see cref="IRecommendationEngine"/> and mixes in exploration and genre diversity.
/// </summary>
public sealed class SwipeService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    TimeProvider timeProvider,
    IValidator<SwipeBatchRequest> validator,
    IArtworkUrlResolver artwork,
    IRecommendationObserver observer) : ISwipeService
{
    /// <summary>
    /// The most popular films, and as many series, that the user has not judged yet. Per type because popularity is not
    /// comparable across them (the top 500 overall are nine tenths series), and counted after the exclusions so the pool
    /// moves down the catalog as the user swipes instead of running dry.
    /// </summary>
    public const int PoolPerType = 1000;
    private const int RecentCount = 3;

    /// <summary>A skipped title may come back after this long, unless it was skipped repeatedly.</summary>
    public static readonly TimeSpan SkipCooldown = TimeSpan.FromDays(14);
    public const int PermanentSkipCount = 3;

    private static readonly InteractionType[] RecentTypes =
        [InteractionType.Liked, InteractionType.Disliked, InteractionType.Watched, InteractionType.WatchlistAdded];

    public async Task<SwipeBatchDto> GetBatchAsync(Guid userId, SwipeBatchRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var started = Stopwatch.GetTimestamp();

        var excluded = await ExcludedMediaAsync(userId, cancellationToken);
        excluded.UnionWith(request.Exclude);

        MediaType[] types = request.Type is { } only ? [only] : [MediaType.Movie, MediaType.TvShow];
        var rows = new Dictionary<Guid, MediaSummaryRow>();
        foreach (var type in types)
        {
            var pool = await db.Media
                .AsNoTracking()
                .Where(m => m.Type == type && m.PosterPath != null && !m.IsAdult && !excluded.Contains(m.Id))
                .OrderByDescending(m => m.Popularity)
                .ThenBy(m => m.Id)
                .Take(PoolPerType)
                .SelectSummaryRows()
                .ToListAsync(cancellationToken);
            foreach (var row in pool) rows.Add(row.Id, row);
        }

        // What people who liked the same titles also liked, however unknown it is.
        var taste = await tasteProfiles.BuildAsync(userId, cancellationToken);
        foreach (var row in await db.SimilarRowsAsync(taste, id => !excluded.Contains(id) && !rows.ContainsKey(id), cancellationToken))
            if (types.Contains(row.Type) && row.PosterPath is not null) rows.Add(row.Id, row);

        var ranked = recommendationEngine.Rank(
            rows.Values.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList(),
            taste,
            await db.PopularityCeilingAsync(cancellationToken));
        var picks = SwipeMix.Compose(ranked, rows.ToDictionary(kv => kv.Key, kv => kv.Value.Genres), taste, request.Limit);

        var pickedIds = picks.Select(p => p.Score.MediaId).ToList();
        var overviews = await db.Media
            .AsNoTracking()
            .Where(m => pickedIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Overview })
            .ToDictionaryAsync(m => m.Id, m => m.Overview, cancellationToken);

        var items = picks.Select(p => new SwipeCardDto(
                rows[p.Score.MediaId].ToDto(artwork),
                overviews.GetValueOrDefault(p.Score.MediaId),
                p.Score.MatchPercent,
                p.Score.Confidence,
                p.Exploration
                    ? new RecommendationReason(ReasonKind.Exploration, rows[p.Score.MediaId].Genres.Take(1).ToList(), null)
                    : p.Score.Reason))
            .ToList();

        // The client's own exclusions and a type filter cannot be reproduced by a shadow engine: only unfiltered requests are comparable.
        observer.Served(new ServedRecommendations(userId, RecommendationSurface.Swipe,
            items.Select((c, i) => new ServedItem(c.Media.Id, i + 1, c.MatchPercent)).ToList(),
            Stopwatch.GetElapsedTime(started).TotalMilliseconds, timeProvider.GetUtcNow().UtcDateTime, ShadowEligible: request.Exclude.Count == 0 && request.Type is null));

        return new SwipeBatchDto(
            items,
            HasMore: ranked.Count > items.Count,
            new SwipeProfileDto(taste.SignalCount, taste.Confidence),
            await RecentAsync(userId, cancellationToken));
    }

    /// <summary>Anything with an opinion or library state, plus recently or repeatedly skipped titles.</summary>
    private async Task<HashSet<Guid>> ExcludedMediaAsync(Guid userId, CancellationToken cancellationToken)
    {
        var judged = await db.UserMediaInteractions
            .Where(i => i.UserId == userId
                && (i.IsWatched || i.InWatchlist || i.Reaction != Reaction.None || i.Rating != null))
            .Select(i => i.MediaId)
            .ToListAsync(cancellationToken);

        var cooldownStart = timeProvider.GetUtcNow().UtcDateTime - SkipCooldown;
        var skipped = await db.InteractionEvents
            .Where(e => e.UserId == userId && e.Type == InteractionType.Skipped)
            .GroupBy(e => e.MediaId)
            .Where(g => g.Count() >= PermanentSkipCount || g.Max(e => e.OccurredAtUtc) >= cooldownStart)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        return [.. judged, .. skipped];
    }

    private async Task<IReadOnlyList<SwipeRecentDto>> RecentAsync(Guid userId, CancellationToken cancellationToken)
    {
        var events = await db.InteractionEvents
            .AsNoTracking()
            .Where(e => e.UserId == userId && RecentTypes.Contains(e.Type)) // any surface: onboarding, swipe, home…
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenBy(e => e.Type == InteractionType.Watched) // marked watched and judged in one step: the opinion is the news
            .Take(20)
            .Select(e => new { e.MediaId, e.Type, e.OccurredAtUtc })
            .ToListAsync(cancellationToken);
        var latest = events.DistinctBy(e => e.MediaId).Take(RecentCount).ToList();
        if (latest.Count == 0) return [];

        var ids = latest.Select(e => e.MediaId).ToList();
        var media = await db.Media
            .AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .SelectSummaryRows()
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        return latest
            .Where(e => media.ContainsKey(e.MediaId))
            .Select(e => new SwipeRecentDto(media[e.MediaId].ToDto(artwork), e.Type, e.OccurredAtUtc))
            .ToList();
    }
}
