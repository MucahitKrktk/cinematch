using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Recommendations.V2;

/// <summary>
/// Catalog-wide frequencies V2 needs: genre document frequency (IDF), the share of each feature value (to centre
/// affinities on "an average title") and the mean rating (Bayesian prior). Built once per catalog snapshot.
/// </summary>
public sealed class CatalogStatsV2
{
    private readonly Dictionary<string, double> _genreIdf;

    private CatalogStatsV2(
        Dictionary<string, double> genreIdf,
        Dictionary<string, double> genreShare,
        Dictionary<Guid, double> directorShare,
        Dictionary<Guid, double> castShare,
        Dictionary<int, double> eraShare,
        Dictionary<string, double> languageShare,
        Dictionary<MediaType, double> typeShare,
        Dictionary<int, double> runtimeShare,
        double meanRating,
        double popularityCeiling,
        bool useGenreIdf,
        int castPerTitle)
    {
        _genreIdf = genreIdf;
        GenreShare = genreShare;
        DirectorShare = directorShare;
        CastShare = castShare;
        EraShare = eraShare;
        LanguageShare = languageShare;
        TypeShare = typeShare;
        RuntimeShare = runtimeShare;
        MeanRating = meanRating;
        PopularityCeiling = popularityCeiling;
        UseGenreIdf = useGenreIdf;
        CastPerTitle = castPerTitle;
    }

    public IReadOnlyDictionary<string, double> GenreShare { get; }
    public IReadOnlyDictionary<Guid, double> DirectorShare { get; }
    public IReadOnlyDictionary<Guid, double> CastShare { get; }
    public IReadOnlyDictionary<int, double> EraShare { get; }
    public IReadOnlyDictionary<string, double> LanguageShare { get; }
    public IReadOnlyDictionary<MediaType, double> TypeShare { get; }
    public IReadOnlyDictionary<int, double> RuntimeShare { get; }
    public double MeanRating { get; }
    public double PopularityCeiling { get; }

    /// <summary>Catalog popularity, ascending (for percentiles).</summary>
    private double[] _popularity = [];

    /// <summary>Share of the catalog at or below this popularity ∈ (0, 1]: the exposure a title has had.</summary>
    public double PopularityPercentile(double popularity)
    {
        if (_popularity.Length == 0) return 1;
        int lo = 0, hi = _popularity.Length; // first index with value > popularity
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (_popularity[mid] <= popularity) lo = mid + 1; else hi = mid;
        }
        return Math.Max(lo, 1) / (double)_popularity.Length;
    }
    public bool UseGenreIdf { get; }
    public int CastPerTitle { get; }

    /// <summary>ln(1 + N / df): Dram (in a third of the catalog) weighs far less than Western.</summary>
    public double Idf(string genre) => _genreIdf.GetValueOrDefault(genre, 1.0);

    /// <summary>The IDF table when the stats were built with IDF on, else null (ablation: position weights only).</summary>
    public IReadOnlyDictionary<string, double>? GenreIdf => UseGenreIdf ? _genreIdf : null;

    public static CatalogStatsV2 Build(IReadOnlyCollection<TitleFeatures> catalog, EngineV2Options options)
    {
        var df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var t in catalog)
            foreach (var g in t.Genres.Distinct(StringComparer.Ordinal))
                df[g] = df.GetValueOrDefault(g) + 1;
        var n = Math.Max(1, catalog.Count);
        var idf = df.ToDictionary(kv => kv.Key, kv => Math.Log(1 + n / (double)kv.Value), StringComparer.Ordinal);

        var genre = new Dictionary<string, double>(StringComparer.Ordinal);
        var director = new Dictionary<Guid, double>();
        var cast = new Dictionary<Guid, double>();
        var era = new Dictionary<int, double>();
        var language = new Dictionary<string, double>(StringComparer.Ordinal);
        var type = new Dictionary<MediaType, double>();
        var runtime = new Dictionary<int, double>();
        double ratingSum = 0, ratingCount = 0, ceiling = 1;

        foreach (var t in catalog)
        {
            foreach (var (g, w) in TitleVectorsV2.GenreCredits(t.Genres, options.UseGenreIdf ? idf : null)) genre[g] = genre.GetValueOrDefault(g) + w;
            foreach (var (d, w) in TitleVectorsV2.Split(t.Directors, t.Directors.Count)) director[d] = director.GetValueOrDefault(d) + w;
            foreach (var (c, w) in TitleVectorsV2.Split(t.Cast, options.CastPerTitle)) cast[c] = cast.GetValueOrDefault(c) + w;
            if (TitleVectorsV2.Era(t.Year) is { } e) era[e] = era.GetValueOrDefault(e) + 1;
            if (TitleVectorsV2.Language(t.Language) is { } l) language[l] = language.GetValueOrDefault(l) + 1;
            type[t.Type] = type.GetValueOrDefault(t.Type) + 1;
            if (TitleVectorsV2.RuntimeBucket(t.RuntimeMinutes) is { } r) runtime[r] = runtime.GetValueOrDefault(r) + 1;
            if (t.Rating is { } rating) { ratingSum += (double)rating; ratingCount++; }
            ceiling = Math.Max(ceiling, t.Popularity);
        }

        return new CatalogStatsV2(idf, Normalize(genre), Normalize(director), Normalize(cast), Normalize(era), Normalize(language),
            Normalize(type), Normalize(runtime), ratingCount > 0 ? ratingSum / ratingCount : 6.0, ceiling, options.UseGenreIdf, options.CastPerTitle)
        {
            _popularity = catalog.Select(t => t.Popularity).Order().ToArray(),
        };
    }

    private static Dictionary<TKey, double> Normalize<TKey>(Dictionary<TKey, double> counts) where TKey : notnull
    {
        var total = counts.Values.Sum();
        return total <= 0 ? counts : counts.ToDictionary(kv => kv.Key, kv => kv.Value / total, counts.Comparer);
    }
}

/// <summary>How a title maps onto V2's feature values (shared by profile building and scoring).</summary>
public static class TitleVectorsV2
{
    private static readonly double[] GenrePositionWeights = [1.0, 0.7, 0.5];

    /// <summary>Genre credits summing to 1: earlier genres weigh more, and with IDF common genres weigh less.</summary>
    public static IEnumerable<(string Genre, double Weight)> GenreCredits(IReadOnlyList<string> genres, IReadOnlyDictionary<string, double>? idf)
    {
        if (genres.Count == 0) yield break;
        var raw = new double[genres.Count];
        double total = 0;
        for (var i = 0; i < genres.Count; i++)
        {
            raw[i] = GenrePositionWeights[Math.Min(i, GenrePositionWeights.Length - 1)] * (idf?.GetValueOrDefault(genres[i], 1.0) ?? 1.0);
            total += raw[i];
        }
        for (var i = 0; i < genres.Count; i++) yield return (genres[i], raw[i] / total);
    }

    /// <summary>The first <paramref name="take"/> people share one unit of credit.</summary>
    public static IEnumerable<(Guid Person, double Weight)> Split(IReadOnlyList<Guid> people, int take)
    {
        var n = Math.Min(take, people.Count);
        for (var i = 0; i < n; i++) yield return (people[i], 1.0 / n);
    }

    /// <summary>Release decade (1990 → 1990).</summary>
    public static int? Era(int? year) => year is { } y and > 1800 ? y / 10 * 10 : null;

    public static string? Language(string? code) => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToLowerInvariant();

    /// <summary>&lt; 90, 90–119, 120–149, 150+ minutes.</summary>
    public static int? RuntimeBucket(int? minutes) => minutes switch
    {
        null or <= 0 => null,
        < 90 => 0,
        < 120 => 1,
        < 150 => 2,
        _ => 3,
    };
}
