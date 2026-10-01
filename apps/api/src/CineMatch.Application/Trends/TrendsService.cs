using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Browse;
using CineMatch.Application.Catalog;
using CineMatch.Application.Recommendations;
using CineMatch.Domain.Catalog;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Trends;

public sealed record TrendQuery(TrendWindow Window = TrendWindow.Week, CatalogTypeFilter Type = CatalogTypeFilter.All, int Page = 1, int PageSize = 20);

/// <param name="Rank">Position in the provider's list (1 = most trending).</param>
/// <param name="ProviderScore">The provider's trend score (TMDB popularity) at capture time.</param>
/// <param name="MatchPercent">CineMatch's personal overlay, signed-in viewers only; never influences the rank.</param>
public sealed record TrendItemDto(int Rank, MediaSummaryDto Media, double? ProviderScore, int? MatchPercent, bool InWatchlist);

/// <param name="Source">Provider of the list (e.g. "tmdb"); null until a list has been imported.</param>
/// <param name="CapturedAtUtc">When the list was imported.</param>
public sealed record TrendPageDto(
    TrendWindow Window,
    CatalogTypeFilter Type,
    string? Source,
    DateTime? CapturedAtUtc,
    IReadOnlyList<TrendItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    bool HasMore,
    bool Personalized);

public interface ITrendsService
{
    Task<TrendPageDto> GetAsync(TrendQuery query, Guid? userId, CancellationToken cancellationToken);
}

/// <summary>
/// Serves the provider's trending lists as imported by the catalog sync (<c>media_trends</c>). The order is the
/// provider's; CineMatch behaviour only adds the viewer's match % and watchlist state on top of it.
/// Pages read the list by primary key, so cost depends on the page size, not on the catalog size.
/// </summary>
public sealed class TrendsService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    IArtworkUrlResolver artwork,
    IValidator<TrendQuery> validator) : ITrendsService
{
    public async Task<TrendPageDto> GetAsync(TrendQuery query, Guid? userId, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(query, cancellationToken);

        var scope = query.Type switch
        {
            CatalogTypeFilter.Movie => TrendScope.Movie,
            CatalogTypeFilter.TvShow => TrendScope.TvShow,
            _ => TrendScope.All,
        };
        var list = db.TrendList(query.Window, scope);
        var total = await list.CountAsync(cancellationToken);
        var snapshot = await list.Select(t => new { t.Provider, t.CapturedAtUtc }).FirstOrDefaultAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;
        var ranks = await list.Skip(skip).Take(query.PageSize)
            .Select(t => new { t.Rank, t.MediaId, t.ProviderScore })
            .ToListAsync(cancellationToken);

        var ids = ranks.Select(r => r.MediaId).ToList();
        var rows = await db.Media.AsNoTracking().Where(m => ids.Contains(m.Id)).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);

        Dictionary<Guid, int>? matches = null;
        HashSet<Guid> watchlist = [];
        if (userId is { } viewer && rows.Count > 0)
        {
            var taste = await tasteProfiles.BuildAsync(viewer, cancellationToken);
            var ceiling = await db.PopularityCeilingAsync(cancellationToken);
            matches = recommendationEngine
                .Rank(rows.Values.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList(), taste, ceiling)
                .ToDictionary(s => s.MediaId, s => s.MatchPercent);
            watchlist = (await db.UserMediaInteractions
                .Where(i => i.UserId == viewer && i.InWatchlist && ids.Contains(i.MediaId))
                .Select(i => i.MediaId)
                .ToListAsync(cancellationToken)).ToHashSet();
        }

        var items = ranks
            .Where(r => rows.ContainsKey(r.MediaId))
            .Select(r => new TrendItemDto(r.Rank, rows[r.MediaId].ToDto(artwork), r.ProviderScore, matches?[r.MediaId], watchlist.Contains(r.MediaId)))
            .ToList();
        return new TrendPageDto(
            query.Window, query.Type, snapshot?.Provider, snapshot?.CapturedAtUtc, items,
            query.Page, query.PageSize, total, skip + ranks.Count < total, userId is not null);
    }
}

public sealed class TrendQueryValidator : AbstractValidator<TrendQuery>
{
    public const int MaxPageSize = 48;
    public const int MaxPage = 50;

    public TrendQueryValidator()
    {
        RuleFor(x => x.Window).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Page).InclusiveBetween(1, MaxPage);
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}
