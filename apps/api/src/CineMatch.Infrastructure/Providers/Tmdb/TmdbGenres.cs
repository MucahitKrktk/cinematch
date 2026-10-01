using CineMatch.Application.Abstractions.Providers;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>
/// TMDB genre ids (stable, documented) → canonical CineMatch genres. Combined TV genres
/// ("Action &amp; Adventure", "Sci-Fi &amp; Fantasy") map to the same canonical genres as movies,
/// so taste signals from films and series reinforce each other. No genre API call is needed.
/// </summary>
internal static class TmdbGenres
{
    private static readonly ProviderGenre Action = new("action", "Aksiyon");
    private static readonly ProviderGenre Adventure = new("adventure", "Macera");
    private static readonly ProviderGenre ScienceFiction = new("science-fiction", "Bilim Kurgu");
    private static readonly ProviderGenre Fantasy = new("fantasy", "Fantastik");
    private static readonly ProviderGenre War = new("war", "Savaş");

    private static readonly IReadOnlyDictionary<int, ProviderGenre[]> Map = new Dictionary<int, ProviderGenre[]>
    {
        [28] = [Action],
        [12] = [Adventure],
        [16] = [new("animation", "Animasyon")],
        [35] = [new("comedy", "Komedi")],
        [80] = [new("crime", "Suç")],
        [99] = [new("documentary", "Belgesel")],
        [18] = [new("drama", "Dram")],
        [10751] = [new("family", "Aile")],
        [14] = [Fantasy],
        [36] = [new("history", "Tarih")],
        [27] = [new("horror", "Korku")],
        [10402] = [new("music", "Müzik")],
        [9648] = [new("mystery", "Gizem")],
        [10749] = [new("romance", "Romantik")],
        [878] = [ScienceFiction],
        [10770] = [new("tv-movie", "TV Filmi")],
        [53] = [new("thriller", "Gerilim")],
        [10752] = [War],
        [37] = [new("western", "Western")],
        [10759] = [Action, Adventure],
        [10762] = [new("kids", "Çocuk")],
        [10763] = [new("news", "Haber")],
        [10764] = [new("reality", "Reality")],
        [10765] = [ScienceFiction, Fantasy],
        [10766] = [new("soap", "Pembe Dizi")],
        [10767] = [new("talk", "Talk Show")],
        [10768] = [War],
    };

    /// <summary>Canonical genres in TMDB order, deduplicated; unknown ids are ignored.</summary>
    public static IReadOnlyList<ProviderGenre> Resolve(IEnumerable<int>? ids) =>
        (ids ?? []).SelectMany(id => Map.GetValueOrDefault(id) ?? []).DistinctBy(g => g.Slug).ToList();
}
