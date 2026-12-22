using System.Globalization;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>Pure TMDB → provider-model mapping (unit-tested with fixtures; no HTTP).</summary>
internal static class TmdbMapper
{
    public const string RatingSource = "TMDB";
    private const int MaxCast = 10;
    private const int MaxWriters = 2;

    /// <summary>
    /// Original titles are shown when written in Latin script (e.g. "Interstellar", "Kış Uykusu");
    /// otherwise the localized title ("Parazit" instead of "기생충").
    /// </summary>
    private static readonly HashSet<string> LatinScriptLanguages =
        ["en", "tr", "fr", "de", "es", "it", "pt", "nl", "sv", "da", "no", "nb", "fi", "pl", "cs", "ro", "hu", "id", "ms", "tl", "ca", "hr", "sl", "sk", "et", "lv", "lt", "is", "ga", "cy", "eu", "gl", "af", "sw", "vi"];

    public static string ExternalId(MediaType type, int id) => $"{(type == MediaType.Movie ? "movie" : "tv")}:{id}";

    public static bool TryParseExternalId(string externalId, out MediaType type, out int id)
    {
        type = MediaType.Movie;
        id = 0;
        var separator = externalId.IndexOf(':');
        if (separator < 0 || !int.TryParse(externalId.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out id)) return false;
        switch (externalId[..separator])
        {
            case "movie": type = MediaType.Movie; return true;
            case "tv": type = MediaType.TvShow; return true;
            default: return false;
        }
    }

    public static string DisplayTitle(string? original, string? localized, string? originalLanguage)
    {
        var useOriginal = !string.IsNullOrWhiteSpace(original)
            && originalLanguage is not null && LatinScriptLanguages.Contains(originalLanguage);
        return (useOriginal ? original : localized ?? original)?.Trim() ?? "";
    }

    /// <summary>True when every letter is Latin (including Turkish and other extended Latin letters); digits and punctuation are ignored.</summary>
    public static bool IsLatinScript(string? text) => CineMatch.Domain.Common.LatinScript.IsLatin(text);

    /// <summary>Discovery listing item → partial metadata, or null with a skip reason.</summary>
    /// <param name="strict">
    /// Discover slices only: the catalog is being widened, so the bar is higher than for the classic lists — a poster (cards and
    /// Swipe are poster-first) and a release date are required, not just any artwork.
    /// </param>
    public static ProviderMedia? FromListItem(TmdbListItem item, MediaType? poolType, TmdbOptions options, out string? skipReason, bool strict = false)
    {
        var type = poolType ?? item.MediaType switch
        {
            "movie" => MediaType.Movie,
            "tv" => MediaType.TvShow,
            _ => (MediaType?)null, // people in mixed trending lists
        };

        skipReason = type switch
        {
            null => "not-a-title",
            _ when item.Adult => "adult",
            _ when item.PosterPath is null && item.BackdropPath is null => "no-artwork",
            _ when strict && string.IsNullOrWhiteSpace(item.PosterPath) => "no-poster",
            _ when strict && ParseDate(item.ReleaseDate ?? item.FirstAirDate) is null => "no-release-date",
            MediaType.TvShow when item.GenreIds?.Intersect(options.ExcludedTvGenreIds).Any() == true => "excluded-genre",
            _ => null,
        };

        var localized = item.Title ?? item.Name;
        var original = item.OriginalTitle ?? item.OriginalName;
        var title = DisplayTitle(original, localized, item.OriginalLanguage);
        if (skipReason is null && string.IsNullOrWhiteSpace(title)) skipReason = "no-title";
        if (skipReason is not null) return null;

        var metadata = new MediaMetadata(
            type!.Value,
            title,
            original,
            localized,
            string.IsNullOrWhiteSpace(item.Overview) ? null : item.Overview,
            Tagline: null,
            ParseDate(item.ReleaseDate ?? item.FirstAirDate),
            ReleaseYear: null,
            RuntimeMinutes: null,
            item.OriginalLanguage,
            item.OriginCountry,
            item.PosterPath,
            item.BackdropPath,
            item.Popularity,
            item.Adult,
            Status: null);

        return new ProviderMedia(
            ExternalId(type.Value, item.Id),
            metadata,
            IsComplete: false,
            TmdbGenres.Resolve(item.GenreIds),
            Credits: [],
            Ratings(item.VoteAverage, item.VoteCount, options),
            CrossReferences: []);
    }

    /// <summary>Detail payload (with credits + external ids) → complete metadata.</summary>
    /// <param name="fallbackTitle">The fallback-language name, used only when the display title is not in Latin script and this one is.</param>
    public static ProviderMedia FromDetails(TmdbDetails details, MediaType type, TmdbOptions options, string? fallbackOverview, string? fallbackTitle = null)
    {
        var localized = details.Title ?? details.Name;
        var original = details.OriginalTitle ?? details.OriginalName;
        var runtime = type == MediaType.Movie
            ? details.Runtime
            : details.EpisodeRunTime?.FirstOrDefault(r => r > 0) is > 0 and var episode ? episode : details.LastEpisodeToAir?.Runtime;
        var countries = details.OriginCountry is { Length: > 0 }
            ? details.OriginCountry
            : details.ProductionCountries?.Select(c => c.Iso31661).ToArray();

        var display = DisplayTitle(original, localized, details.OriginalLanguage);
        if (!IsLatinScript(display) && !string.IsNullOrWhiteSpace(fallbackTitle) && IsLatinScript(fallbackTitle)) display = fallbackTitle.Trim();

        var metadata = new MediaMetadata(
            type,
            display is { Length: > 0 } title ? title : $"#{details.Id}",
            original,
            localized,
            string.IsNullOrWhiteSpace(details.Overview) ? fallbackOverview : details.Overview,
            details.Tagline,
            ParseDate(details.ReleaseDate ?? details.FirstAirDate),
            ReleaseYear: null,
            runtime is > 0 ? runtime : null,
            details.OriginalLanguage,
            countries,
            details.PosterPath,
            details.BackdropPath,
            details.Popularity,
            details.Adult,
            details.Status);

        var imdb = details.ImdbId ?? details.ExternalIds?.ImdbId;
        return new ProviderMedia(
            ExternalId(type, details.Id),
            metadata,
            IsComplete: true,
            TmdbGenres.Resolve(details.Genres?.Select(g => g.Id)),
            Credits(details, type),
            Ratings(details.VoteAverage, details.VoteCount, options),
            string.IsNullOrWhiteSpace(imdb) ? [] : [new ExternalMediaRef("imdb", imdb)],
            Similar(details, type));
    }

    private static IReadOnlyList<string>? Similar(TmdbDetails details, MediaType type) =>
        details.Recommendations?.Results?
            .Select(r => r.MediaType switch
            {
                "movie" => ExternalId(MediaType.Movie, r.Id),
                "tv" => ExternalId(MediaType.TvShow, r.Id),
                _ => ExternalId(type, r.Id),
            })
            .Distinct()
            .ToList();

    private static IReadOnlyList<ProviderCredit> Credits(TmdbDetails details, MediaType type)
    {
        static ProviderPerson Person(int id, string name, string? profile) => new(id.ToString(CultureInfo.InvariantCulture), name, profile);

        var credits = new List<ProviderCredit>();
        if (type == MediaType.TvShow)
            credits.AddRange((details.CreatedBy ?? []).Select(c => new ProviderCredit(Person(c.Id, c.Name, c.ProfilePath), CreditRole.Creator, null)));

        var crew = details.Credits?.Crew ?? [];
        credits.AddRange(crew.Where(c => c.Job == "Director").DistinctBy(c => c.Id)
            .Select(c => new ProviderCredit(Person(c.Id, c.Name, c.ProfilePath), CreditRole.Director, null)));
        credits.AddRange(crew.Where(c => c.Job is "Screenplay" or "Writer").DistinctBy(c => c.Id).Take(MaxWriters)
            .Select(c => new ProviderCredit(Person(c.Id, c.Name, c.ProfilePath), CreditRole.Writer, null)));
        credits.AddRange((details.Credits?.Cast ?? []).OrderBy(c => c.Order).DistinctBy(c => c.Id).Take(MaxCast)
            .Select(c => new ProviderCredit(Person(c.Id, c.Name, c.ProfilePath), CreditRole.Cast, string.IsNullOrWhiteSpace(c.Character) ? null : c.Character)));

        // The same person can hold several roles; keep one credit per (person, role).
        return credits.DistinctBy(c => (c.Person.ExternalId, c.Role)).ToList();
    }

    private static IReadOnlyList<ProviderRating> Ratings(decimal average, int count, TmdbOptions options) =>
        count >= options.MinVoteCountForRating && average is > 0 and <= 10
            ? [new ProviderRating(RatingSource, Math.Round(average, 2), count)]
            : [];

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
