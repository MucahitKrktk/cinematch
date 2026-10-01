using CineMatch.Domain.Catalog;

namespace CineMatch.Application.Recommendations.V2;

/// <summary>A title's (decade, language, type, runtime bucket): the "attributes" candidate key.</summary>
public readonly record struct AttributeKey(int? Era, string? Language, MediaType Type, int? Runtime)
{
    public static AttributeKey Of(TitleFeatures t) =>
        new(TitleVectorsV2.Era(t.Year), TitleVectorsV2.Language(t.Language), t.Type, TitleVectorsV2.RuntimeBucket(t.RuntimeMinutes));
}

/// <summary>
/// Everything V2 needs from the catalog, built once per catalog snapshot (after a sync), so a request only does index
/// look-ups: statistics, the quality/popularity prior per title and per-source lists already sorted by prior.
/// </summary>
public sealed class CatalogIndexV2
{
    private readonly Dictionary<string, int> _genreBits = new(StringComparer.Ordinal);

    private CatalogIndexV2(IReadOnlyList<TitleFeatures> catalog, IReadOnlyList<Guid> weeklyTrend, EngineV2Options options)
    {
        Options = options;
        Stats = CatalogStatsV2.Build(catalog, options);
        Titles = catalog.ToDictionary(t => t.MediaId);
        ByPopularity = catalog.OrderByDescending(t => t.Popularity).ThenBy(t => t.MediaId).ToList();
        PopularityRank = ByPopularity.Select((t, i) => (t.MediaId, i + 1)).ToDictionary(x => x.MediaId, x => x.Item2);
        Prior = catalog.ToDictionary(t => t.MediaId, t => ContentEngineV2.Prior(t, Stats, options));
        WeeklyTrend = weeklyTrend.Where(Titles.ContainsKey).ToList();

        var byPrior = catalog.OrderByDescending(t => Prior[t.MediaId]).ThenBy(t => t.MediaId).ToList();
        ByPrior = byPrior.Select(t => t.MediaId).ToList();
        var genre = new Dictionary<string, List<Guid>>(StringComparer.Ordinal);
        var director = new Dictionary<Guid, List<Guid>>();
        var cast = new Dictionary<Guid, List<Guid>>();
        var attributes = new Dictionary<AttributeKey, List<Guid>>();
        var neighbors = new Dictionary<(string, int?), List<Guid>>();
        var longTail = new Dictionary<string, List<Guid>>(StringComparer.Ordinal);
        foreach (var t in byPrior) // prior order is kept inside every list
        {
            foreach (var g in t.Genres.Distinct(StringComparer.Ordinal)) Add(genre, g, t.MediaId);
            foreach (var d in t.Directors.Distinct()) Add(director, d, t.MediaId);
            foreach (var c in t.Cast.Take(options.CastPerTitle).Distinct()) Add(cast, c, t.MediaId);
            Add(attributes, AttributeKey.Of(t), t.MediaId);
            if (t.Genres.Count > 0)
            {
                Add(neighbors, (t.Genres[0], TitleVectorsV2.Era(t.Year)), t.MediaId);
                // Long tail = outside the popular source, at least catalog-average reliable quality.
                if (PopularityRank[t.MediaId] > options.PopularSourceSize && ContentEngineV2.ReliableRating(t, Stats, options) >= Stats.MeanRating)
                    Add(longTail, t.Genres[0], t.MediaId);
            }
        }
        GenreTitles = genre;
        DirectorTitles = director;
        CastTitles = cast;
        AttributeTitles = attributes;
        NeighborTitles = neighbors;
        LongTailTitles = longTail;
        foreach (var g in Stats.GenreShare.Keys.Order(StringComparer.Ordinal)) _genreBits[g] = _genreBits.Count;
    }

    public EngineV2Options Options { get; }
    public CatalogStatsV2 Stats { get; }
    public IReadOnlyDictionary<Guid, TitleFeatures> Titles { get; }
    public IReadOnlyList<TitleFeatures> ByPopularity { get; }
    public IReadOnlyDictionary<Guid, int> PopularityRank { get; }
    public IReadOnlyDictionary<Guid, double> Prior { get; }
    public IReadOnlyList<Guid> ByPrior { get; }
    public IReadOnlyList<Guid> WeeklyTrend { get; }
    public IReadOnlyDictionary<string, List<Guid>> GenreTitles { get; }
    public IReadOnlyDictionary<Guid, List<Guid>> DirectorTitles { get; }
    public IReadOnlyDictionary<Guid, List<Guid>> CastTitles { get; }
    public IReadOnlyDictionary<AttributeKey, List<Guid>> AttributeTitles { get; }
    /// <summary>(primary genre, decade) → titles: the "similar neighbour" key.</summary>
    public IReadOnlyDictionary<(string Genre, int? Era), List<Guid>> NeighborTitles { get; }
    /// <summary>Primary genre → good-quality titles outside the popular head (exploration).</summary>
    public IReadOnlyDictionary<string, List<Guid>> LongTailTitles { get; }

    /// <summary>Genre set as a bit mask (≤ 64 genres; others ignored) for fast similarity.</summary>
    public ulong GenreMask(TitleFeatures t)
    {
        ulong mask = 0;
        foreach (var g in t.Genres)
            if (_genreBits.TryGetValue(g, out var bit) && bit < 64) mask |= 1UL << bit;
        return mask;
    }

    public static CatalogIndexV2 Build(IReadOnlyList<TitleFeatures> catalog, IReadOnlyList<Guid> weeklyTrend, EngineV2Options? options = null) =>
        new(catalog, weeklyTrend, options ?? EngineV2Options.Default);

    private static void Add<TKey>(Dictionary<TKey, List<Guid>> map, TKey key, Guid id) where TKey : notnull
    {
        if (!map.TryGetValue(key, out var list)) map[key] = list = [];
        list.Add(id);
    }
}
