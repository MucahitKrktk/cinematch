using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Seo;

public sealed class MediaPageService(IAppDbContext db, IArtworkUrlResolver artwork, SeoUrls urls, SeoEligibility eligibility) : IMediaPageService
{
    private const int DescriptionLength = 160;
    private const int MaxMakers = 3;
    private const int MaxActors = 8;

    private static readonly JsonSerializerOptions JsonLdOptions = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    public async Task<MediaPageResult> ResolveAsync(string slugAndId, string requestedPath, CancellationToken cancellationToken)
    {
        if (!SeoPaths.TryParseMediaId(slugAndId, out var id)) return new MediaPageResult.NotFound();

        var media = await db.Media.AsNoTracking()
            .Include(m => m.Genres).ThenInclude(g => g.Genre)
            .Include(m => m.Credits).ThenInclude(c => c.Person)
            .Include(m => m.ExternalIds)
            .FirstOrDefaultAsync(m => m.Id == id && !m.IsAdult, cancellationToken);
        if (media is null) return new MediaPageResult.NotFound();

        var canonicalPath = SeoPaths.MediaPath(media.Type, media.Title, media.Id);
        if (!string.Equals(canonicalPath, requestedPath, StringComparison.Ordinal)) return new MediaPageResult.Redirect(canonicalPath);

        return new MediaPageResult.Found(Head(media, canonicalPath));
    }

    private MediaPageHead Head(Media media, string canonicalPath)
    {
        var isSeries = media.Type == MediaType.TvShow;
        var kind = isSeries ? "Dizi" : "Film";
        var canonicalUrl = urls.Absolute(canonicalPath);
        var title = media.ReleaseYear is { } year ? $"{media.Title} ({year})" : media.Title;
        var genres = media.Genres.OrderBy(g => g.Position).Select(g => g.Genre.Name).ToList();

        var backdrop = artwork.Backdrop(media.BackdropPath, ArtworkSize.Large);
        var poster = artwork.Poster(media.PosterPath, ArtworkSize.Large);

        var summary = string.Join(" · ", new[] { kind, media.ReleaseYear?.ToString(), genres.Count > 0 ? string.Join(", ", genres) : null }.Where(s => s is not null));

        return new MediaPageHead(
            DocumentTitle: $"{title} · CineMatch",
            Title: title,
            Description: ShareDescription(media.Overview, $"{media.Title} — {kind} · CineMatch"),
            CanonicalUrl: canonicalUrl,
            OpenGraphType: isSeries ? "video.tv_show" : "video.movie",
            ImageUrl: backdrop ?? poster,
            LargeImageCard: backdrop is not null,
            Indexable: eligibility.IsIndexable(media),
            JsonLd: JsonLd(media, canonicalUrl, genres, poster),
            Heading: title,
            Summary: summary,
            Overview: media.Overview);
    }

    /// <summary>Same rule as the web app's share description: one plain line, at most 160 characters.</summary>
    public static string ShareDescription(string? overview, string fallback)
    {
        var text = string.Join(' ', (overview ?? fallback).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length <= DescriptionLength) return text;
        var cut = DescriptionLength - 1;
        if (char.IsHighSurrogate(text[cut - 1])) cut--;
        return text[..cut].TrimEnd() + "…";
    }

    private static string JsonLd(Media media, string canonicalUrl, IReadOnlyList<string> genres, string? posterUrl)
    {
        var isSeries = media.Type == MediaType.TvShow;
        var credits = media.Credits.OrderBy(c => c.Order).ToList();
        var makerRole = isSeries ? CreditRole.Creator : CreditRole.Director;

        var data = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = isSeries ? "TVSeries" : "Movie",
            ["name"] = media.Title,
            ["url"] = canonicalUrl,
        };
        void Add(string key, object? value) { if (value is not null) data[key] = value; }

        Add("alternateName", media.OriginalTitle is { } original && original != media.Title ? original : null);
        Add("description", media.Overview);
        Add("image", posterUrl);
        if (media.ReleaseDate is { } date) Add(isSeries ? "startDate" : "datePublished", date.ToString("yyyy-MM-dd"));
        else if (media.ReleaseYear is { } y) Add(isSeries ? "startDate" : "datePublished", y.ToString("0000"));
        Add("genre", genres.Count > 0 ? genres : null);
        Add("inLanguage", media.OriginalLanguage);
        if (!isSeries && media.RuntimeMinutes is > 0 and var minutes) Add("duration", $"PT{minutes}M");

        var makers = credits.Where(c => c.Role == makerRole).Take(MaxMakers).Select(c => Person(c.Person.Name)).ToList();
        Add(isSeries ? "creator" : "director", makers.Count > 0 ? makers : null);
        var actors = credits.Where(c => c.Role == CreditRole.Cast).Take(MaxActors).Select(c => Person(c.Person.Name)).ToList();
        Add("actor", actors.Count > 0 ? actors : null);

        var imdb = media.ExternalIds.FirstOrDefault(e => e.Provider == "imdb" && ImdbId.IsMatch(e.ExternalId));
        Add("sameAs", imdb is null ? null : new[] { $"https://www.imdb.com/title/{imdb.ExternalId}/" });

        // The encoder already escapes < > & and the like; the explicit replacement keeps "</script>" impossible whatever changes there.
        return JsonSerializer.Serialize(data, JsonLdOptions).Replace("<", "\\u003c");
    }

    private static Dictionary<string, object?> Person(string name) => new() { ["@type"] = "Person", ["name"] = name };

    private static readonly System.Text.RegularExpressions.Regex ImdbId = new(@"^tt\d{5,12}$", System.Text.RegularExpressions.RegexOptions.Compiled);
}
