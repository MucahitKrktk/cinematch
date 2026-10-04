using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>"Tmdb:Discover": how far the catalog reaches beyond the popular/trending/top-rated lists.</summary>
public sealed class TmdbDiscoverOptions
{
    /// <summary>Adds the Discover slices below to the discovery run. Off = only the classic lists (about 700 titles).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>One slice per release year, most-voted first, so every era is represented — not only what is popular right now.</summary>
    public int MovieFirstYear { get; set; } = 1930;

    public int TvFirstYear { get; set; } = 1950;

    /// <summary>The quality bar: a title needs this many TMDB votes to enter (a 9.0 from 3 votes is noise). Films ≥150 ≈ 17,700, series ≥40 ≈ 7,800 (measured).</summary>
    public int MovieMinVotes { get; set; } = 150;

    public int TvMinVotes { get; set; } = 40;

    /// <summary>Shorter than this is not a feature film (shorts, clips).</summary>
    public int MovieMinRuntimeMinutes { get; set; } = 40;

    /// <summary>Safety cap per slice (20 titles a page; TMDB itself stops at 500 pages).</summary>
    public int MaxPagesPerSlice { get; set; } = 60;

    /// <summary>Original-language slices with lower vote bars, so local cinema is not drowned by English-language volume.</summary>
    public List<TmdbDiscoverLanguage> Languages { get; set; } =
    [
        new() { Code = "tr", MovieMinVotes = 10, TvMinVotes = 5 },
        new() { Code = "ko" }, new() { Code = "ja" }, new() { Code = "hi" }, new() { Code = "es" }, new() { Code = "fr" },
        new() { Code = "de" }, new() { Code = "it" }, new() { Code = "pt" }, new() { Code = "ru" }, new() { Code = "zh" }, new() { Code = "sv" },
    ];
}

public sealed class TmdbDiscoverLanguage
{
    /// <summary>ISO 639-1 original language.</summary>
    public string Code { get; set; } = "";

    public int MovieMinVotes { get; set; } = 60;
    public int TvMinVotes { get; set; } = 25;
    public int MaxPages { get; set; } = 60;
}

/// <summary>A parsed Discover pool: the title type and the TMDB query parameters it stands for.</summary>
internal sealed record DiscoverSpec(MediaType Type, IReadOnlyList<KeyValuePair<string, string>> Query);

/// <summary>
/// Discover slices as ordinary discovery pools: the pool <em>name</em> carries the filters
/// (<c>discover-movie;year=2015;minVotes=150;runtimeMin=40;sort=vote_count.desc</c>), so the sync loop, locking, failure handling and
/// idempotent upserts are exactly the ones every other pool uses. Names are parsed against a whitelist: only known keys with plain
/// values ever reach the TMDB URL.
/// </summary>
internal static partial class TmdbDiscover
{
    public const string MoviePrefix = "discover-movie";
    public const string TvPrefix = "discover-tv";
    private const string Sort = "sort=vote_count.desc";

    /// <summary>Key in a pool name → TMDB query parameter (movie, tv).</summary>
    private static readonly Dictionary<string, (string Movie, string Tv)> Keys = new(StringComparer.Ordinal)
    {
        ["year"] = ("primary_release_year", "first_air_date_year"),
        ["lang"] = ("with_original_language", "with_original_language"),
        ["minVotes"] = ("vote_count.gte", "vote_count.gte"),
        ["runtimeMin"] = ("with_runtime.gte", "with_runtime.gte"),
        ["withoutGenres"] = ("without_genres", "without_genres"),
        ["sort"] = ("sort_by", "sort_by"),
    };

    private static readonly HashSet<string> Sorts = new(StringComparer.Ordinal) { "vote_count.desc", "popularity.desc" };

    [GeneratedRegex("^[A-Za-z0-9._,-]{1,40}$")]
    private static partial Regex PlainValue();

    public static bool IsDiscover(string poolName) => poolName.StartsWith(MoviePrefix, StringComparison.Ordinal) || poolName.StartsWith(TvPrefix, StringComparison.Ordinal);

    /// <summary>False for anything that is not a well-formed Discover pool name (unknown key, odd characters, bad sort, bad number).</summary>
    public static bool TryParse(string poolName, out DiscoverSpec spec)
    {
        spec = null!;
        var parts = poolName.Split(';');
        var type = parts[0] switch { MoviePrefix => MediaType.Movie, TvPrefix => MediaType.TvShow, _ => (MediaType?)null };
        if (type is null) return false;

        var query = new List<KeyValuePair<string, string>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in parts.Skip(1))
        {
            var pair = part.Split('=', 2);
            if (pair.Length != 2 || !Keys.TryGetValue(pair[0], out var target) || !seen.Add(pair[0]) || !PlainValue().IsMatch(pair[1])) return false;
            var ok = pair[0] switch
            {
                "year" => int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y is >= 1870 and <= 2200,
                "minVotes" or "runtimeMin" => int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 1_000_000,
                "lang" => pair[1].Length == 2 && pair[1].All(char.IsAsciiLetterLower),
                "sort" => Sorts.Contains(pair[1]),
                "withoutGenres" => pair[1].Split(',').All(g => int.TryParse(g, NumberStyles.None, CultureInfo.InvariantCulture, out _)),
                _ => false,
            };
            if (!ok) return false;
            query.Add(new(type == MediaType.Movie ? target.Movie : target.Tv, pair[1]));
        }

        spec = new DiscoverSpec(type.Value, query);
        return true;
    }

    /// <summary>The query string tail for the spec (always starts with "&amp;"), e.g. <c>&amp;primary_release_year=2015&amp;vote_count.gte=150</c>.</summary>
    public static string QueryString(DiscoverSpec spec)
    {
        var builder = new StringBuilder();
        foreach (var (key, value) in spec.Query) builder.Append('&').Append(key).Append('=').Append(Uri.EscapeDataString(value));
        return builder.ToString();
    }

    private static string Name(string prefix, params string[] filters) => string.Join(';', [prefix, .. filters]);

    /// <summary>
    /// All slices for the configured bars: films and series by release year (newest first, so an interrupted run still has the
    /// most relevant titles), then the original-language slices. Pure and deterministic.
    /// </summary>
    public static IReadOnlyList<CatalogPool> Slices(TmdbDiscoverOptions o, int currentYear)
    {
        var pools = new List<CatalogPool>();
        var pages = Math.Clamp(o.MaxPagesPerSlice, 1, 500);

        for (var year = currentYear; year >= o.MovieFirstYear; year--)
            pools.Add(new CatalogPool(Name(MoviePrefix, $"year={year}", $"minVotes={o.MovieMinVotes}", $"runtimeMin={o.MovieMinRuntimeMinutes}", Sort), pages));
        for (var year = currentYear; year >= o.TvFirstYear; year--)
            pools.Add(new CatalogPool(Name(TvPrefix, $"year={year}", $"minVotes={o.TvMinVotes}", "withoutGenres=10763,10764,10767", Sort), pages));

        foreach (var language in o.Languages.Where(l => l.Code.Length == 2))
        {
            var code = language.Code.ToLowerInvariant();
            var languagePages = Math.Clamp(language.MaxPages, 1, 500);
            pools.Add(new CatalogPool(Name(MoviePrefix, $"lang={code}", $"minVotes={language.MovieMinVotes}", $"runtimeMin={o.MovieMinRuntimeMinutes}", Sort), languagePages));
            pools.Add(new CatalogPool(Name(TvPrefix, $"lang={code}", $"minVotes={language.TvMinVotes}", "withoutGenres=10763,10764,10767", Sort), languagePages));
        }

        return pools;
    }
}
