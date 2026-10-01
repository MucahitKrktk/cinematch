namespace CineMatch.Application.Browse;

/// <summary>
/// Discovery shortcuts. Each one is an honest combination of real data (no invented categories):
/// e.g. "hidden gems" = rated ≥ 7.5 but less popular than the catalog average.
/// </summary>
public static class CatalogPresets
{
    public sealed record Preset(
        string Key,
        CatalogSort Sort,
        decimal? MinRating = null,
        int? RuntimeMax = null,
        CatalogTypeFilter? Type = null,
        bool RecentOnly = false,
        bool BelowAveragePopularity = false,
        bool Personal = false);

    public static readonly IReadOnlyDictionary<string, Preset> All = new Dictionary<string, Preset>(StringComparer.Ordinal)
    {
        ["trending"] = new("trending", CatalogSort.Popularity),
        ["top-rated"] = new("top-rated", CatalogSort.Rating, MinRating: 7.5m),
        ["new"] = new("new", CatalogSort.Newest, RecentOnly: true),
        ["hidden-gems"] = new("hidden-gems", CatalogSort.Rating, MinRating: 7.5m, BelowAveragePopularity: true),
        ["short"] = new("short", CatalogSort.Popularity, RuntimeMax: 90, Type: CatalogTypeFilter.Movie),
        ["for-you"] = new("for-you", CatalogSort.Match, Personal: true),
    };

    /// <summary>Mood → genre slugs (any of). The UI shows the genres, so the mapping stays transparent.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Moods = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["calm"] = ["drama", "family", "animation", "music"],
        ["thrilling"] = ["action", "thriller", "adventure"],
        ["thoughtful"] = ["drama", "science-fiction", "documentary", "history"],
        ["fun"] = ["comedy", "animation", "family"],
        ["romantic"] = ["romance"],
        ["dark"] = ["crime", "thriller", "horror", "mystery"],
    };

    /// <summary>
    /// Neighbouring genres per mood, used only when a decision has to broaden the mood (a disclosed fallback).
    /// Always a superset of <see cref="Moods"/>.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> BroadMoods = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["calm"] = [.. Moods["calm"], "romance", "comedy"],
        ["thrilling"] = [.. Moods["thrilling"], "science-fiction", "crime", "war", "mystery"],
        ["thoughtful"] = [.. Moods["thoughtful"], "mystery", "war"],
        ["fun"] = [.. Moods["fun"], "adventure", "romance", "music"],
        ["romantic"] = [.. Moods["romantic"], "drama", "comedy", "music"],
        ["dark"] = [.. Moods["dark"], "drama", "science-fiction", "war"],
    };
}
