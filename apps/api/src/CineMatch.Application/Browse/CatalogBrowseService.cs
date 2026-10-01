using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Catalog;
using System.Diagnostics;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Recommendations.Observation;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Common;
using CineMatch.Domain.Recommendations;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Browse;

public interface ICatalogBrowseService
{
    Task<CatalogPageDto> QueryAsync(CatalogQuery query, Guid? userId, CancellationToken cancellationToken);
    Task<SearchResultsDto> SearchAsync(string q, Guid? userId, int limit, CancellationToken cancellationToken);
    Task<CatalogFacetsDto> FacetsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Server-side filtering, sorting and pagination over the local catalog (Discover + Search).
/// Match % comes from the shared engine with the catalog-wide popularity ceiling, so it equals Home/Swipe/Detail.
/// </summary>
public sealed class CatalogBrowseService(
    IAppDbContext db,
    IRecommendationEngine recommendationEngine,
    ITasteProfileService tasteProfiles,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider,
    IValidator<CatalogQuery> validator,
    IRecommendationObserver observer) : ICatalogBrowseService
{
    /// <summary>Personal sorting ranks at most this many (most popular) filtered titles in memory.</summary>
    public const int MatchPoolSize = 500;
    public const int MinSearchLength = 2;
    private const int PeopleCandidatePool = 30;

    public async Task<CatalogPageDto> QueryAsync(CatalogQuery query, Guid? userId, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(query, cancellationToken);
        var started = Stopwatch.GetTimestamp();

        var preset = query.Collection is { } key ? CatalogPresets.All[key] : null;
        var terms = Terms(query.Q);
        var sort = query.Sort ?? preset?.Sort ?? (terms.Length > 0 ? CatalogSort.Relevance : CatalogSort.Popularity);
        if (sort == CatalogSort.Relevance && terms.Length == 0) sort = CatalogSort.Popularity;
        if (sort == CatalogSort.Match && userId is null) sort = CatalogSort.Popularity; // guests never get a fake personal order

        var source = await FilterAsync(query, preset, terms, cancellationToken);
        var total = await source.CountAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;

        var taste = userId is null ? null : await tasteProfiles.BuildAsync(userId, cancellationToken);
        var ceiling = taste is null ? 0 : await db.PopularityCeilingAsync(cancellationToken);
        List<CatalogItemDto> items;

        if (sort == CatalogSort.Match)
        {
            var pool = await source.OrderByDescending(m => m.Popularity).ThenBy(m => m.Id)
                .Take(MatchPoolSize).SelectSummaryRows().ToListAsync(cancellationToken);
            var rows = pool.ToDictionary(r => r.Id);
            items = Rank(pool, taste!, ceiling)
                .Skip(skip).Take(query.PageSize)
                .Select(s => new CatalogItemDto(rows[s.MediaId].ToDto(artwork), s.MatchPercent))
                .ToList();
            total = pool.Count;
            if (userId is { } viewer)
                observer.Served(new ServedRecommendations(viewer, RecommendationSurface.ForYou,
                    items.Select((c, i) => new ServedItem(c.Media.Id, skip + i + 1, c.MatchPercent)).ToList(),
                    Stopwatch.GetElapsedTime(started).TotalMilliseconds, timeProvider.GetUtcNow().UtcDateTime,
                    ShadowEligible: query.Page == 1 && IsUnfiltered(query)));
        }
        else
        {
            // Order once for the page ids; split summary queries would otherwise repeat an expensive ORDER BY
            // (e.g. the per-title max-rating subquery) for every child collection.
            var pageIds = await Order(source, sort, terms).Skip(skip).Take(query.PageSize).Select(m => m.Id).ToListAsync(cancellationToken);
            var byId = await db.Media.AsNoTracking().Where(m => pageIds.Contains(m.Id)).SelectSummaryRows().ToDictionaryAsync(r => r.Id, cancellationToken);
            var rows = pageIds.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
            var matches = taste is null ? null : Rank(rows, taste, ceiling).ToDictionary(s => s.MediaId, s => s.MatchPercent);
            items = rows.Select(r => new CatalogItemDto(r.ToDto(artwork), matches?[r.Id])).ToList();
        }

        var person = query.PersonId is { } personId ? (await PeopleAsync(db.People.Where(p => p.Id == personId), 1, cancellationToken)).FirstOrDefault() : null;
        return new CatalogPageDto(items, query.Page, query.PageSize, total, skip + items.Count < total, sort, sort == CatalogSort.Match, person);
    }

    public async Task<SearchResultsDto> SearchAsync(string q, Guid? userId, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 12);
        var terms = Terms(q);
        if (terms.Length == 0 || string.Join(' ', terms).Length < MinSearchLength) return new SearchResultsDto([], []);

        var media = await QueryAsync(new CatalogQuery(Q: q, Sort: CatalogSort.Relevance, PageSize: limit), userId, cancellationToken);

        IQueryable<Person> people = db.People;
        foreach (var term in terms) people = people.Where(p => EF.Functions.Like(p.SearchText, "%" + term + "%"));
        var phrase = string.Join(' ', terms);
        var candidates = people
            .OrderBy(p => p.SearchText == phrase ? 0 : EF.Functions.Like(p.SearchText, phrase + "%") ? 1 : EF.Functions.Like(p.SearchText, "% " + phrase + "%") ? 2 : 3)
            .ThenBy(p => p.Name)
            .Take(PeopleCandidatePool);

        return new SearchResultsDto(media.Items, (await PeopleAsync(candidates, limit, cancellationToken)).ToList());
    }

    public async Task<CatalogFacetsDto> FacetsAsync(CancellationToken cancellationToken)
    {
        var visible = db.Media.Where(m => !m.IsAdult);
        // Few genres: one correlated count each.
        var genres = (await db.Genres
                .Select(g => new FacetDto(g.Slug, g.Name, visible.Count(m => m.Genres.Any(x => x.GenreId == g.Id))))
                .ToListAsync(cancellationToken))
            .Where(f => f.Count > 0)
            .OrderByDescending(f => f.Count).ThenBy(f => f.Label, StringComparer.Ordinal)
            .ToList();
        var languages = (await visible.Where(m => m.OriginalLanguage != null)
                .GroupBy(m => m.OriginalLanguage!)
                .Select(g => new { g.Key, Count = g.Count() })
                .OrderByDescending(g => g.Count).ThenBy(g => g.Key).Take(15)
                .ToListAsync(cancellationToken))
            .Select(g => new FacetDto(g.Key, g.Key, g.Count))
            .ToList();
        // Country arrays are tiny (1-3 codes); counting them in memory avoids provider-specific unnest SQL.
        var countryArrays = await visible.Where(m => m.OriginCountries.Length > 0).Select(m => m.OriginCountries).ToListAsync(cancellationToken);
        var countries = countryArrays.SelectMany(c => c)
            .GroupBy(c => c)
            .Select(g => new FacetDto(g.Key, g.Key, g.Count()))
            .OrderByDescending(f => f.Count).ThenBy(f => f.Value, StringComparer.Ordinal).Take(20)
            .ToList();
        return new CatalogFacetsDto(genres, languages, countries);
    }

    /// <summary>No search, filter, person or preset: the list a shadow "Sana özel" would reproduce over the whole catalog.</summary>
    private static bool IsUnfiltered(CatalogQuery q) =>
        q.Q is null && q.Type == CatalogTypeFilter.All && (q.Genres is null || q.Genres.Count == 0) && q.Mood is null && q.YearFrom is null && q.YearTo is null
        && q.MinRating is null && q.RuntimeMin is null && q.RuntimeMax is null && q.Language is null && q.Country is null && q.PersonId is null && q.Collection is null;

    private static string[] Terms(string? q) =>
        string.IsNullOrWhiteSpace(q) ? [] : SearchText.Normalize(q).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private IReadOnlyList<ScoredRecommendation> Rank(IReadOnlyCollection<MediaSummaryRow> rows, TasteProfile taste, double ceiling) =>
        rows.Count == 0
            ? []
            : recommendationEngine.Rank(rows.Select(r => new RecommendationCandidate(r.Id, r.PrimaryRating?.Value, r.Popularity, r.Genres)).ToList(), taste, ceiling);

    private async Task<IQueryable<Media>> FilterAsync(CatalogQuery q, CatalogPresets.Preset? preset, string[] terms, CancellationToken cancellationToken)
    {
        var source = db.Media.AsNoTracking().Where(m => !m.IsAdult);

        // Every word must appear somewhere in the normalized titles (partial, case- and diacritic-insensitive).
        foreach (var term in terms) source = source.Where(m => EF.Functions.Like(m.SearchText, "%" + term + "%"));

        var type = q.Type != CatalogTypeFilter.All ? q.Type : preset?.Type ?? CatalogTypeFilter.All;
        if (type == CatalogTypeFilter.Movie) source = source.Where(m => m.Type == MediaType.Movie);
        if (type == CatalogTypeFilter.TvShow) source = source.Where(m => m.Type == MediaType.TvShow);

        foreach (var slug in q.Genres ?? []) source = source.Where(m => m.Genres.Any(g => g.Genre.Slug == slug));
        if (q.Mood is { } mood)
        {
            var moodGenres = CatalogPresets.Moods[mood];
            source = source.Where(m => m.Genres.Any(g => moodGenres.Contains(g.Genre.Slug)));
        }

        if (q.YearFrom is { } from) source = source.Where(m => m.ReleaseYear >= from);
        if (q.YearTo is { } to) source = source.Where(m => m.ReleaseYear <= to);

        if ((q.MinRating ?? preset?.MinRating) is { } minRating) source = source.Where(m => m.Ratings.Any(r => r.Value >= minRating));
        if (q.RuntimeMin is { } runtimeMin) source = source.Where(m => m.RuntimeMinutes >= runtimeMin);
        if ((q.RuntimeMax ?? preset?.RuntimeMax) is { } runtimeMax) source = source.Where(m => m.RuntimeMinutes <= runtimeMax);
        if (q.Language is { } language) source = source.Where(m => m.OriginalLanguage == language);
        if (q.Country is { } country) source = source.Where(m => m.OriginCountries.Contains(country));
        if (q.PersonId is { } personId) source = source.Where(m => m.Credits.Any(c => c.PersonId == personId));

        if (preset?.RecentOnly == true)
        {
            var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
            var since = today.AddYears(-1);
            source = source.Where(m => m.ReleaseDate != null
                ? m.ReleaseDate >= since && m.ReleaseDate <= today
                : m.ReleaseYear >= since.Year && m.ReleaseYear <= today.Year);
        }

        if (preset?.BelowAveragePopularity == true)
        {
            var average = await db.Media.Where(m => !m.IsAdult).AverageAsync(m => (double?)m.Popularity, cancellationToken) ?? 0;
            source = source.Where(m => m.Popularity < average);
        }

        return source;
    }

    /// <summary>Every order ends with the id, so pages are stable.</summary>
    private static IQueryable<Media> Order(IQueryable<Media> source, CatalogSort sort, string[] terms)
    {
        var phrase = string.Join(' ', terms);
        return sort switch
        {
            CatalogSort.Relevance => source
                .OrderBy(m => m.SearchText == phrase ? 0
                    : EF.Functions.Like(m.SearchText, phrase + "%") ? 1
                    : EF.Functions.Like(m.SearchText, "% " + phrase + "%") ? 2
                    : 3)
                .ThenByDescending(m => m.Popularity).ThenBy(m => m.Id),
            CatalogSort.Rating => source
                .OrderByDescending(m => m.Ratings.Max(r => (decimal?)r.Value) ?? 0)
                .ThenByDescending(m => m.Popularity).ThenBy(m => m.Id),
            CatalogSort.Newest => source
                .OrderBy(m => m.ReleaseDate == null && m.ReleaseYear == null)
                .ThenByDescending(m => m.ReleaseDate)
                .ThenByDescending(m => m.ReleaseYear)
                .ThenByDescending(m => m.Popularity).ThenBy(m => m.Id),
            _ => source.OrderByDescending(m => m.Popularity).ThenBy(m => m.Id),
        };
    }

    /// <summary>People with their most popular titles; two bounded queries, no N+1.</summary>
    private async Task<IReadOnlyList<PersonSummaryDto>> PeopleAsync(IQueryable<Person> people, int limit, CancellationToken cancellationToken)
    {
        var found = await people.Select(p => new { p.Id, p.Name, p.ProfileImageUrl }).ToListAsync(cancellationToken);
        if (found.Count == 0) return [];

        var ids = found.Select(p => p.Id).ToList();
        var credits = await db.Media
            .Where(m => !m.IsAdult)
            .SelectMany(m => m.Credits.Where(c => ids.Contains(c.PersonId)).Select(c => new { c.PersonId, m.Title, m.Popularity }))
            .ToListAsync(cancellationToken);
        var byPerson = credits.GroupBy(c => c.PersonId).ToDictionary(g => g.Key, g => g.DistinctBy(c => c.Title).OrderByDescending(c => c.Popularity).ToList());

        return found
            .Select((p, index) => (Person: p, Index: index, Titles: byPerson.GetValueOrDefault(p.Id) ?? []))
            .Where(x => x.Titles.Count > 0)
            .OrderBy(x => x.Index) // relevance order from the caller
            .ThenByDescending(x => x.Titles.Count)
            .Take(limit)
            .Select(x => new PersonSummaryDto(
                x.Person.Id, x.Person.Name, artwork.Profile(x.Person.ProfileImageUrl, ArtworkSize.Small),
                x.Titles.Take(2).Select(t => t.Title).ToList(), x.Titles.Count))
            .ToList();
    }
}
