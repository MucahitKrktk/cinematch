using CineMatch.Domain.Catalog;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>
/// TMDB adapter settings. Credentials come only from the environment/secret store
/// (<c>Tmdb__ReadAccessToken</c> preferred, or <c>Tmdb__ApiKey</c>).
/// </summary>
public sealed class TmdbOptions
{
    public const string SectionName = "Tmdb";

    public string? ReadAccessToken { get; set; }
    public string? ApiKey { get; set; }

    public string BaseUrl { get; set; } = "https://api.themoviedb.org/3/";

    /// <summary>Catalog language (overviews, localized titles).</summary>
    public string Language { get; set; } = "tr-TR";

    /// <summary>Used during enrichment when the catalog language has no overview.</summary>
    public string? FallbackLanguage { get; set; } = "en-US";

    public string Region { get; set; } = "TR";

    /// <summary>TMDB allows ~40-50 req/s; stay well below.</summary>
    public double RequestsPerSecond { get; set; } = 20;

    public int MaxRetries { get; set; } = 3;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How long a title's watch-provider answer (offers or "none") is reused. TMDB refreshes this data about daily.</summary>
    public TimeSpan WatchProvidersCacheTtl { get; set; } = TimeSpan.FromHours(6);

    /// <summary>After a failed lookup the same title is not asked again for this long (a TMDB outage must not be hammered by page views).</summary>
    public TimeSpan WatchProvidersFailureTtl { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a trailer or person-profile answer is reused; both change rarely.</summary>
    public TimeSpan ExtrasCacheTtl { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Ratings with fewer votes are not stored (a 10.0 from 3 votes is noise).</summary>
    public int MinVoteCountForRating { get; set; } = 20;

    /// <summary>TV genres that are not useful for film/series discovery (News, Reality, Talk).</summary>
    public int[] ExcludedTvGenreIds { get; set; } = [10763, 10764, 10767];

    /// <summary>Pages (20 titles each) imported per trending list (day/week × all/movie/tv); 0 disables trends.</summary>
    public int TrendPages { get; set; } = 3;

    /// <summary>Discover slices (years, languages) that widen the catalog beyond the classic lists.</summary>
    public TmdbDiscoverOptions Discover { get; set; } = new();

    /// <summary>Discovery pools and page limits. Null = <see cref="DefaultPools"/>.</summary>
    public List<TmdbPoolOptions>? Pools { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ReadAccessToken) || !string.IsNullOrWhiteSpace(ApiKey);

    public IReadOnlyList<TmdbPoolOptions> EffectivePools => Pools is { Count: > 0 } ? Pools : DefaultPools;

    /// <summary>≈38 pages ≈ 700 unique titles: a useful local catalog, not a mirror.</summary>
    public static readonly IReadOnlyList<TmdbPoolOptions> DefaultPools =
    [
        new() { Name = "trending-all-week", Pages = 3 },
        new() { Name = "movie-popular", Pages = 10 },
        new() { Name = "tv-popular", Pages = 5 },
        new() { Name = "movie-top-rated", Pages = 10 },
        new() { Name = "tv-top-rated", Pages = 5 },
        new() { Name = "movie-now-playing", Pages = 3 },
        new() { Name = "tv-on-the-air", Pages = 2 },
    ];

    /// <summary>Pool name → TMDB list endpoint and the media type it returns (null = mixed, read media_type).</summary>
    public static readonly IReadOnlyDictionary<string, (string Path, MediaType? Type)> PoolEndpoints =
        new Dictionary<string, (string, MediaType?)>(StringComparer.Ordinal)
        {
            ["trending-all-day"] = ("trending/all/day", null),
            ["trending-movie-day"] = ("trending/movie/day", MediaType.Movie),
            ["trending-tv-day"] = ("trending/tv/day", MediaType.TvShow),
            ["trending-all-week"] = ("trending/all/week", null),
            ["trending-movie-week"] = ("trending/movie/week", MediaType.Movie),
            ["trending-tv-week"] = ("trending/tv/week", MediaType.TvShow),
            ["movie-popular"] = ("movie/popular", MediaType.Movie),
            ["tv-popular"] = ("tv/popular", MediaType.TvShow),
            ["movie-top-rated"] = ("movie/top_rated", MediaType.Movie),
            ["tv-top-rated"] = ("tv/top_rated", MediaType.TvShow),
            ["movie-now-playing"] = ("movie/now_playing", MediaType.Movie),
            ["tv-on-the-air"] = ("tv/on_the_air", MediaType.TvShow),
        };
}

public sealed class TmdbPoolOptions
{
    public string Name { get; set; } = "";
    public int Pages { get; set; } = 1;
}
