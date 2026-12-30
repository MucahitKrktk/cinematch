using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Browse;
using CineMatch.Application.Catalog;
using CineMatch.Application.Interactions;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Common;
using CineMatch.Domain.Interactions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Library;

public interface ILibraryService
{
    Task<LibraryPageDto> QueryAsync(Guid userId, LibraryQuery query, CancellationToken cancellationToken);
    Task<LibraryCountsDto> CountsAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// The user's library straight from interaction state, filtered/sorted/paged in SQL
/// (partial indexes per view on user_media_interactions). Only the requested page is materialized.
/// </summary>
public sealed class LibraryService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    IArtworkUrlResolver artwork,
    IValidator<LibraryQuery> validator) : ILibraryService
{
    /// <summary>
    /// "Match" ranks the user's own titles in memory. Unlike the catalog's popularity pool this must cover the whole
    /// list, so the cap is far above realistic libraries; past it, total/hasMore describe the ranked part only.
    /// </summary>
    public const int MatchRankLimit = 5000;

    public async Task<LibraryPageDto> QueryAsync(Guid userId, LibraryQuery query, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(query, cancellationToken);

        var states = db.UserMediaInteractions.AsNoTracking().Where(i => i.UserId == userId);
        states = query.View switch
        {
            LibraryView.Watchlist => states.Where(i => i.InWatchlist),
            LibraryView.Watched => states.Where(i => i.IsWatched),
            LibraryView.Loved => states.Where(i => i.Reaction == Reaction.Like && i.IsWatched),
            LibraryView.Taste => states.Where(i => i.Reaction == Reaction.Like && !i.IsWatched),
            _ => states.Where(i => i.Reaction == Reaction.Like),
        };

        var entries = states.Join(db.Media.AsNoTracking(), i => i.MediaId, m => m.Id, (i, m) => new
        {
            State = i,
            Media = m,
            AddedAt = query.View == LibraryView.Watchlist ? i.WatchlistedAtUtc
                : query.View == LibraryView.Watched ? i.WatchedAtUtc
                : i.ReactedAtUtc,
        });

        if (query.Type == CatalogTypeFilter.Movie) entries = entries.Where(e => e.Media.Type == MediaType.Movie);
        if (query.Type == CatalogTypeFilter.TvShow) entries = entries.Where(e => e.Media.Type == MediaType.TvShow);
        foreach (var slug in query.Genres ?? []) entries = entries.Where(e => e.Media.Genres.Any(g => g.Genre.Slug == slug));
        if (query.YearFrom is { } from) entries = entries.Where(e => e.Media.ReleaseYear >= from);
        if (query.YearTo is { } to) entries = entries.Where(e => e.Media.ReleaseYear <= to);
        foreach (var term in string.IsNullOrWhiteSpace(query.Q) ? [] : SearchText.Normalize(query.Q).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            entries = entries.Where(e => EF.Functions.Like(e.Media.SearchText, "%" + term + "%"));

        var total = await entries.CountAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;
        var taste = await tasteProfiles.BuildAsync(userId, cancellationToken);
        var ceiling = await db.PopularityCeilingAsync(cancellationToken);

        // Page of (media id, state, added at) in the requested order; artwork/genres fetched for that page only.
        List<(Guid Id, UserMediaInteraction State, DateTime? AddedAt)> page;
        Dictionary<Guid, int>? matches = null;
        if (query.Sort == LibrarySort.Match)
        {
            var all = await entries.OrderBy(e => e.Media.Id).Select(e => new { e.Media.Id, e.State, e.AddedAt }).Take(MatchRankLimit).ToListAsync(cancellationToken);
            total = all.Count;
            var rows = await SummaryRowsAsync(all.Select(a => a.Id), cancellationToken);
            var ranked = Rank(rows.Values, taste, ceiling);
            matches = ranked.ToDictionary(r => r.MediaId, r => r.MatchPercent);
            var byId = all.ToDictionary(a => a.Id);
            page = ranked.Skip(skip).Take(query.PageSize).Select(r => (r.MediaId, byId[r.MediaId].State, byId[r.MediaId].AddedAt)).ToList();
        }
        else
        {
            var ordered = query.Sort switch
            {
                LibrarySort.Rating => entries.OrderByDescending(e => e.Media.Ratings.Max(r => (decimal?)r.Value) ?? 0).ThenByDescending(e => e.AddedAt),
                LibrarySort.Year => entries.OrderByDescending(e => e.Media.ReleaseYear ?? 0).ThenByDescending(e => e.AddedAt),
                LibrarySort.Title => entries.OrderBy(e => e.Media.SearchText),
                _ => entries.OrderByDescending(e => e.AddedAt),
            };
            var rowsPage = await ordered.ThenBy(e => e.Media.Id).Skip(skip).Take(query.PageSize)
                .Select(e => new { e.Media.Id, e.State, e.AddedAt }).ToListAsync(cancellationToken);
            page = rowsPage.Select(r => (r.Id, r.State, r.AddedAt)).ToList();
        }

        var summaries = await SummaryRowsAsync(page.Select(p => p.Id), cancellationToken);
        // Match is meaningful where the user still has to decide: the watchlist (or when explicitly sorting by it).
        if (matches is null && query.View == LibraryView.Watchlist)
            matches = Rank(summaries.Values, taste, ceiling).ToDictionary(r => r.MediaId, r => r.MatchPercent);

        var items = page
            .Where(p => summaries.ContainsKey(p.Id))
            .Select(p => new LibraryItemDto(summaries[p.Id].ToDto(artwork), InteractionStateDto.From(p.State), p.AddedAt, matches?.GetValueOrDefault(p.Id)))
            .ToList();

        return new LibraryPageDto(items, query.Page, query.PageSize, total, skip + items.Count < total, await CountsAsync(userId, cancellationToken));
    }

    public async Task<LibraryCountsDto> CountsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var counts = await db.UserMediaInteractions
            .Where(i => i.UserId == userId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Watchlist = g.Sum(i => i.InWatchlist ? 1 : 0),
                Watched = g.Sum(i => i.IsWatched ? 1 : 0),
                Liked = g.Sum(i => i.Reaction == Reaction.Like ? 1 : 0),
                Loved = g.Sum(i => i.Reaction == Reaction.Like && i.IsWatched ? 1 : 0),
            })
            .FirstOrDefaultAsync(cancellationToken);
        return counts is null ? new LibraryCountsDto(0, 0, 0, 0) : new LibraryCountsDto(counts.Watchlist, counts.Watched, counts.Liked, counts.Loved);
    }

    private async Task<Dictionary<Guid, MediaSummaryRow>> SummaryRowsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var list = ids.ToList();
        return list.Count == 0
            ? []
            : await db.Media.AsNoTracking().Where(m => list.Contains(m.Id)).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);
    }

    private IReadOnlyList<ScoredRecommendation> Rank(IEnumerable<MediaSummaryRow> rows, TasteProfile taste, double ceiling)
    {
        var candidates = rows.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList();
        return candidates.Count == 0 ? [] : recommendationEngine.Rank(candidates, taste, ceiling);
    }
}
