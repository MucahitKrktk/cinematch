using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>TMDB implementation of <see cref="IMovieMetadataProvider"/>: movies and TV share one model.</summary>
/// <remarks>A pooled HttpClient is taken from the factory per operation, so handler rotation keeps working in this singleton.</remarks>
internal sealed class TmdbMetadataProvider(IHttpClientFactory httpClientFactory, IOptions<TmdbOptions> options, ILogger<TmdbMetadataProvider> logger)
    : IMovieMetadataProvider
{
    public const string ProviderName = "tmdb";
    public const string HttpClientName = "tmdb";
    private const int TmdbMaxPages = 500;

    private readonly TmdbOptions _options = options.Value;

    public string Name => ProviderName;

    public IReadOnlyList<CatalogPool> DiscoveryPools => _options.EffectivePools
        .Select(p => new CatalogPool(p.Name, Math.Clamp(p.Pages, 1, TmdbMaxPages)))
        .ToList();

    public IReadOnlyList<TrendPool> TrendPools => _options.TrendPages <= 0
        ? []
        :
        [
            .. from window in new[] { TrendWindow.Day, TrendWindow.Week }
               from scope in new[] { TrendScope.All, TrendScope.Movie, TrendScope.TvShow }
               select new TrendPool(window, scope, new CatalogPool(TrendPoolName(window, scope), Math.Clamp(_options.TrendPages, 1, TmdbMaxPages))),
        ];

    private static string TrendPoolName(TrendWindow window, TrendScope scope) =>
        $"trending-{scope switch { TrendScope.Movie => "movie", TrendScope.TvShow => "tv", _ => "all" }}-{(window == TrendWindow.Day ? "day" : "week")}";

    public async Task<ProviderPage> GetPageAsync(CatalogPool pool, int page, CancellationToken cancellationToken)
    {
        if (!TmdbOptions.PoolEndpoints.TryGetValue(pool.Name, out var endpoint))
            throw new CatalogProviderException($"Unknown TMDB pool '{pool.Name}'.", isFatal: true);

        var response = await Client().GetListAsync(endpoint.Path, page, cancellationToken);
        var items = new List<ProviderMedia>(response.Results.Count);
        var skipped = 0;
        foreach (var result in response.Results)
        {
            if (TmdbMapper.FromListItem(result, endpoint.Type, _options, out var reason) is { } media) items.Add(media);
            else
            {
                skipped++;
                logger.LogDebug("TMDB {Pool} item {Id} skipped: {Reason}", pool.Name, result.Id, reason);
            }
        }

        return new ProviderPage(items, response.Page, Math.Min(response.TotalPages, TmdbMaxPages), skipped);
    }

    public async Task<ProviderMedia?> GetDetailsAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!TmdbMapper.TryParseExternalId(externalId, out var type, out var id)) return null;

        var client = Client();
        var details = await client.GetDetailsAsync(type, id, _options.Language, withAppendices: true, cancellationToken);
        if (details is null) return null;

        string? fallbackOverview = null;
        if (string.IsNullOrWhiteSpace(details.Overview) && !string.IsNullOrWhiteSpace(_options.FallbackLanguage))
            fallbackOverview = (await client.GetDetailsAsync(type, id, _options.FallbackLanguage, withAppendices: false, cancellationToken))?.Overview;

        return TmdbMapper.FromDetails(details, type, _options, fallbackOverview);
    }

    private TmdbClient Client() => new(httpClientFactory.CreateClient(HttpClientName), options);
}
