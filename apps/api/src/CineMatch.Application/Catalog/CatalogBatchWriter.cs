using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Catalog;

public sealed record CatalogBatchCounts(int Inserted, int Updated, int Skipped);

public sealed record TrendSnapshotCounts(int Ranked);

/// <summary>
/// Upserts one small batch (a provider page or a single detail payload) in one transaction.
/// Titles are matched by provider identity, then by cross-references, so reruns never duplicate media
/// and existing rows — and the user interactions pointing at them — are always updated in place.
/// Resolved per batch from a fresh DI scope, so each batch gets its own short-lived DbContext.
/// </summary>
public sealed class CatalogBatchWriter(IAppDbContext db, TimeProvider timeProvider)
{
    public async Task<CatalogBatchCounts> WriteAsync(string provider, IReadOnlyList<ProviderMedia> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0) return new(0, 0, 0);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var needsCredits = items.Any(i => i.IsComplete);
        var existing = await LoadExistingAsync(provider, items, needsCredits, cancellationToken);
        var genres = await LoadGenresAsync(items, cancellationToken);
        var people = needsCredits ? await LoadPeopleAsync(provider, items, cancellationToken) : [];

        var similar = new List<(Media Media, IReadOnlyList<string> ExternalIds)>();

        int inserted = 0, updated = 0, skipped = 0;
        foreach (var item in items)
        {
            if (item.Metadata.IsAdult)
            {
                skipped++;
                continue;
            }

            var media = Find(existing, provider, item.ExternalId)
                ?? item.CrossReferences.Select(r => Find(existing, r.Provider, r.ExternalId)).FirstOrDefault(m => m is not null);
            if (media is null)
            {
                media = Media.Create(item.Metadata, item.IsComplete, now);
                db.Media.Add(media);
                inserted++;
            }
            else
            {
                media.ApplyMetadata(item.Metadata, item.IsComplete, now, provider);
                updated++;
            }

            Link(existing, media, provider, item.ExternalId);
            foreach (var reference in item.CrossReferences)
                Link(existing, media, reference.Provider, reference.ExternalId);

            if (item.Genres.Count > 0 || item.IsComplete)
                media.ReplaceGenres(item.Genres.Select(g => ResolveGenre(genres, g)));

            if (item.IsComplete)
                media.ReplaceCredits(item.Credits.Select(c => (ResolvePerson(people, provider, c.Person), c.Role, c.Character)).ToList());

            if (item.SimilarExternalIds is { } similarIds) similar.Add((media, similarIds));

            foreach (var rating in item.Ratings)
                media.UpsertRating(rating.Source, rating.Value, rating.VoteCount, now);
        }

        if (similar.Count > 0) await ReplaceSimilarAsync(provider, similar, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new(inserted, updated, skipped);
    }

    /// <summary>Brings the stored "people also liked" lists in line with the provider's; titles the catalog does not hold are left out.</summary>
    private async Task ReplaceSimilarAsync(string provider, List<(Media Media, IReadOnlyList<string> ExternalIds)> lists, CancellationToken cancellationToken)
    {
        var externalIds = lists.SelectMany(l => l.ExternalIds).Distinct().ToList();
        var known = await db.Media
            .SelectMany(m => m.ExternalIds)
            .Where(e => e.Provider == provider && externalIds.Contains(e.ExternalId))
            .ToDictionaryAsync(e => e.ExternalId, e => e.MediaId, cancellationToken);
        var mediaIds = lists.Select(l => l.Media.Id).ToList();
        var stored = (await db.MediaSimilars.Where(s => mediaIds.Contains(s.MediaId)).ToListAsync(cancellationToken)).ToLookup(s => s.MediaId);

        foreach (var (media, ids) in lists)
        {
            var wanted = ids.Where(known.ContainsKey).Select(id => known[id]).Where(id => id != media.Id).Distinct().ToList();
            var current = stored[media.Id].ToDictionary(s => s.SimilarId);
            for (var i = 0; i < wanted.Count; i++)
            {
                if (current.Remove(wanted[i], out var row)) row.MoveTo(i + 1);
                else db.MediaSimilars.Add(new MediaSimilar(media.Id, wanted[i], i + 1));
            }
            db.MediaSimilars.RemoveRange(current.Values);
        }
    }

    /// <summary>
    /// Replaces one trending list with <paramref name="ranked"/> (provider order, already written to the catalog) in one
    /// transaction. Titles the catalog does not hold (rejected by the adapter) are left out, so ranks stay dense.
    /// </summary>
    public async Task<TrendSnapshotCounts> ReplaceTrendAsync(
        string provider, TrendWindow window, TrendScope scope, IReadOnlyList<ProviderMedia> ranked, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var externalIds = ranked.Select(r => r.ExternalId).Distinct().ToList();
        var mediaIds = await db.Media
            .SelectMany(m => m.ExternalIds)
            .Where(e => e.Provider == provider && externalIds.Contains(e.ExternalId))
            .ToDictionaryAsync(e => e.ExternalId, e => e.MediaId, cancellationToken);
        var rows = await db.MediaTrends.Where(t => t.Window == window && t.Scope == scope).ToDictionaryAsync(t => t.Rank, cancellationToken);

        var rank = 0;
        var listed = new HashSet<Guid>();
        foreach (var item in ranked)
        {
            if (!mediaIds.TryGetValue(item.ExternalId, out var mediaId) || !listed.Add(mediaId)) continue;
            rank++;
            if (!rows.TryGetValue(rank, out var row))
            {
                row = new MediaTrend(window, scope, rank);
                db.MediaTrends.Add(row);
            }
            row.Assign(mediaId, provider, item.Metadata.Popularity, now);
        }
        db.MediaTrends.RemoveRange(rows.Values.Where(r => r.Rank > rank));

        await db.SaveChangesAsync(cancellationToken);
        return new(rank);
    }

    /// <summary>Records that the provider no longer has details for this title; the title itself is kept.</summary>
    public async Task MarkDetailsUnavailableAsync(Guid mediaId, string provider, CancellationToken cancellationToken)
    {
        var media = await db.Media.FirstOrDefaultAsync(m => m.Id == mediaId, cancellationToken);
        if (media is null) return;
        media.MarkDetailsUnavailable(timeProvider.GetUtcNow().UtcDateTime, provider);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Dictionary<(string, string), Media>> LoadExistingAsync(
        string provider, IReadOnlyList<ProviderMedia> items, bool withCredits, CancellationToken cancellationToken)
    {
        var refsByProvider = items
            .SelectMany(i => i.CrossReferences.Prepend(new ExternalMediaRef(provider, i.ExternalId)))
            .GroupBy(r => r.Provider, r => r.ExternalId);

        var found = new Dictionary<Guid, Media>();
        foreach (var group in refsByProvider)
        {
            var (name, ids) = (group.Key, group.Distinct().ToList());
            IQueryable<Media> query = db.Media
                .Include(m => m.ExternalIds)
                .Include(m => m.Genres).ThenInclude(g => g.Genre)
                .Include(m => m.Ratings)
                .Where(m => m.ExternalIds.Any(e => e.Provider == name && ids.Contains(e.ExternalId)));
            if (withCredits) query = query.Include(m => m.Credits);

            foreach (var media in await query.ToListAsync(cancellationToken))
                found.TryAdd(media.Id, media);
        }

        var lookup = new Dictionary<(string, string), Media>();
        foreach (var media in found.Values)
            foreach (var id in media.ExternalIds)
                lookup[(id.Provider, id.ExternalId)] = media;
        return lookup;
    }

    private static Media? Find(Dictionary<(string, string), Media> existing, string provider, string externalId) =>
        existing.GetValueOrDefault((provider, externalId));

    /// <summary>Links an id unless it already belongs to a different title (provider ids are unique).</summary>
    private static void Link(Dictionary<(string, string), Media> existing, Media media, string provider, string externalId)
    {
        if (existing.TryGetValue((provider, externalId), out var owner) && owner != media) return;
        media.LinkExternalId(provider, externalId);
        existing[(provider, externalId)] = media;
    }

    private async Task<Dictionary<string, Genre>> LoadGenresAsync(IReadOnlyList<ProviderMedia> items, CancellationToken cancellationToken)
    {
        var slugs = items.SelectMany(i => i.Genres).Select(g => g.Slug).Distinct().ToList();
        return await db.Genres.Where(g => slugs.Contains(g.Slug)).ToDictionaryAsync(g => g.Slug, cancellationToken);
    }

    private Genre ResolveGenre(Dictionary<string, Genre> genres, ProviderGenre source)
    {
        if (genres.TryGetValue(source.Slug, out var genre)) return genre;
        genre = Genre.Create(source.Slug, source.Name);
        db.Genres.Add(genre);
        return genres[genre.Slug] = genre;
    }

    private async Task<Dictionary<string, Person>> LoadPeopleAsync(string provider, IReadOnlyList<ProviderMedia> items, CancellationToken cancellationToken)
    {
        var ids = items.SelectMany(i => i.Credits).Select(c => c.Person.ExternalId).Distinct().ToList();
        return await db.People
            .Where(p => p.ExternalProvider == provider && ids.Contains(p.ExternalId))
            .ToDictionaryAsync(p => p.ExternalId, cancellationToken);
    }

    private Person ResolvePerson(Dictionary<string, Person> people, string provider, ProviderPerson source)
    {
        if (people.TryGetValue(source.ExternalId, out var person))
        {
            person.Update(source.Name, source.ProfileImagePath);
            return person;
        }
        person = Person.Create(provider, source.ExternalId, source.Name, source.ProfileImagePath);
        db.People.Add(person);
        return people[source.ExternalId] = person;
    }
}
