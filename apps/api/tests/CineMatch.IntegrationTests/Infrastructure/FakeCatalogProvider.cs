using System.Collections.Concurrent;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;

namespace CineMatch.IntegrationTests.Infrastructure;

/// <summary>In-memory provider with scriptable pages, failures and details (fixtures instead of live TMDB).</summary>
public sealed class FakeCatalogProvider : IMovieMetadataProvider
{
    public const string ProviderName = "tmdb";

    private static readonly (string Slug, string Name)[] Genres =
    [
        ("drama", "Dram"), ("crime", "Suç"), ("comedy", "Komedi"), ("science-fiction", "Bilim Kurgu"),
        ("thriller", "Gerilim"), ("romance", "Romantik"), ("animation", "Animasyon"), ("documentary", "Belgesel"),
    ];

    private readonly ConcurrentDictionary<(string Pool, int Page), Func<ProviderPage>> _pages = new();
    private readonly ConcurrentDictionary<string, Func<ProviderMedia?>> _details = new();

    public string Name => ProviderName;
    public List<CatalogPool> Pools { get; } = [];
    public IReadOnlyList<CatalogPool> DiscoveryPools => Pools;
    public List<TrendPool> Trends { get; } = [];
    public IReadOnlyList<TrendPool> TrendPools => Trends;
    public TimeSpan PageDelay { get; set; }
    public TimeSpan DetailDelay { get; set; }
    public ConcurrentQueue<(string Pool, int Page)> PageCalls { get; } = new();
    public ConcurrentQueue<string> DetailCalls { get; } = new();

    public void Reset()
    {
        Pools.Clear();
        Trends.Clear();
        _pages.Clear();
        _details.Clear();
        PageCalls.Clear();
        DetailCalls.Clear();
        PageDelay = TimeSpan.Zero;
        DetailDelay = TimeSpan.Zero;
    }

    public void SetPage(string pool, int page, int totalPages, params ProviderMedia[] items) =>
        _pages[(pool, page)] = () => new ProviderPage(items, page, totalPages, Skipped: 0);

    public void FailPage(string pool, int page, Exception error) => _pages[(pool, page)] = () => throw error;

    public void SetDetails(string externalId, Func<ProviderMedia?> details) => _details[externalId] = details;

    public async Task<ProviderPage> GetPageAsync(CatalogPool pool, int page, CancellationToken cancellationToken)
    {
        PageCalls.Enqueue((pool.Name, page));
        if (PageDelay > TimeSpan.Zero) await Task.Delay(PageDelay, cancellationToken);
        return _pages.TryGetValue((pool.Name, page), out var factory) ? factory() : new ProviderPage([], page, page, 0);
    }

    public async Task<ProviderMedia?> GetDetailsAsync(string externalId, CancellationToken cancellationToken)
    {
        DetailCalls.Enqueue(externalId);
        if (DetailDelay > TimeSpan.Zero) await Task.Delay(DetailDelay, cancellationToken);
        return _details.TryGetValue(externalId, out var factory) ? factory() : null;
    }

    /// <summary>Deterministic synthetic title; genres rotate so candidate diversity can be verified.</summary>
    public static ProviderMedia Item(
        int n, MediaType type = MediaType.Movie, string? title = null, double? popularity = null,
        bool complete = false, bool adult = false, string? tagline = null, int? runtime = null,
        IReadOnlyList<ExternalMediaRef>? crossReferences = null, IReadOnlyList<ProviderCredit>? credits = null,
        IReadOnlyList<string>? similar = null)
    {
        var (primarySlug, primaryName) = Genres[n % Genres.Length];
        var (secondSlug, secondName) = Genres[(n / Genres.Length + 3) % Genres.Length];
        var genres = new List<ProviderGenre> { new(primarySlug, primaryName) };
        if (secondSlug != primarySlug) genres.Add(new(secondSlug, secondName));

        return new ProviderMedia(
            $"{(type == MediaType.Movie ? "movie" : "tv")}:{n}",
            new MediaMetadata(
                type, title ?? $"{(type == MediaType.Movie ? "Film" : "Dizi")} {n}", title ?? $"Title {n}", null,
                $"Overview {n}", tagline, new DateOnly(2000 + n % 25, 1 + n % 12, 1), null, runtime, "en", ["US"],
                $"/poster{n}.jpg", $"/backdrop{n}.jpg", popularity ?? 1000 - n, adult, null),
            complete,
            genres,
            credits ?? [],
            [new ProviderRating("TMDB", 5.5m + n % 40 / 10m, 500 + n)],
            crossReferences ?? [],
            similar);
    }
}
