using CineMatch.Application.Abstractions;
using CineMatch.Application.Catalog;

namespace CineMatch.Application.Home;

public static class DiscoveryCollections
{
    public const string TopRated = "top-rated";
    public const string HiddenGems = "hidden-gems";
    public const string ByGenre = "by-genre";
    public const string ByMood = "by-mood";
    public const string ByRuntime = "by-runtime";
    /// <summary>Recent releases (replaces an earlier "award winners" tile: there is no awards data to back it).</summary>
    public const string New = "new";

    /// <summary>
    /// Picks a distinct cover image per collection. Top rated = best rated overall;
    /// hidden gems = best rated among the less popular half; the rest take the next best unused artwork.
    /// </summary>
    public static IReadOnlyList<DiscoveryCollectionDto> Build(IReadOnlyCollection<MediaSummaryRow> pool, IArtworkUrlResolver artwork)
    {
        var byQuality = pool
            .Where(r => r.BackdropPath is not null)
            .OrderByDescending(r => r.PrimaryRating?.Value ?? 0)
            .ThenByDescending(r => r.Popularity)
            .ToList();
        var medianPopularity = byQuality.Select(r => r.Popularity).Order().ElementAtOrDefault(byQuality.Count / 2);
        var used = new HashSet<Guid>();

        return
        [
            new(TopRated, Cover(byQuality)),
            new(HiddenGems, Cover(byQuality.Where(r => r.Popularity <= medianPopularity))),
            new(ByGenre, Cover(byQuality)),
            new(ByMood, Cover(byQuality)),
            new(ByRuntime, Cover(byQuality)),
            new(New, Cover(pool.Where(r => r.BackdropPath is not null).OrderByDescending(r => r.Year ?? 0).ThenByDescending(r => r.Popularity))),
        ];

        string? Cover(IEnumerable<MediaSummaryRow> source) =>
            artwork.Backdrop(source.FirstOrDefault(r => used.Add(r.Id))?.BackdropPath, ArtworkSize.Small);
    }
}
