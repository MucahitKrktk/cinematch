using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>
/// TMDB implementation of <see cref="IStreamingProvider"/> (GET {movie|tv}/{id}/watch/providers; the data is JustWatch's and must be
/// attributed). It reuses the shared TMDB HTTP pipeline — credentials, request budget, retries — and adds a TTL cache.
/// </summary>
/// <remarks>
/// TMDB gives, per country, the services for subscription (<c>flatrate</c>), <c>free</c>, ad-supported (<c>ads</c>), <c>rent</c> and
/// <c>buy</c>, each with a name and a logo, plus one <c>link</c> to its own page for the title. It gives no per-service deep link, so
/// offers carry no URL; nothing is constructed or scraped.
/// </remarks>
internal sealed class TmdbStreamingProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<TmdbOptions> options,
    IArtworkUrlResolver artwork,
    TimeProvider timeProvider) : IStreamingProvider
{
    private const int CacheCapacity = 5_000;
    private static readonly string[] AllowedLinkHosts = ["themoviedb.org", "justwatch.com"];

    private readonly TmdbOptions _options = options.Value;
    private readonly TtlCache<StreamingAvailability> _cache = new(timeProvider, CacheCapacity);

    public Task<StreamingAvailability> GetAvailabilityAsync(
        IReadOnlyCollection<ExternalMediaRef> references, string countryCode, CancellationToken cancellationToken)
    {
        var country = countryCode.ToUpperInvariant();
        var tmdb = references.FirstOrDefault(r => r.Provider == TmdbMetadataProvider.ProviderName);
        if (tmdb is null || !TmdbMapper.TryParseExternalId(tmdb.ExternalId, out var type, out var id))
            return Task.FromResult(new StreamingAvailability([], null)); // not a TMDB title: this source knows nothing about it

        return _cache.GetAsync(
            $"{tmdb.ExternalId}|{country}",
            () => LoadAsync(type, id, country),
            _options.WatchProvidersCacheTtl,
            _options.WatchProvidersFailureTtl,
            cancellationToken);
    }

    private async Task<StreamingAvailability> LoadAsync(MediaType type, int id, string country)
    {
        var client = new TmdbClient(httpClientFactory.CreateClient(TmdbMetadataProvider.HttpClientName), options);
        var response = await client.GetWatchProvidersAsync(type, id, CancellationToken.None); // HttpClient timeout bounds it; callers just stop waiting
        if (response?.Results is null || !response.Results.TryGetValue(country, out var entry)) return new StreamingAvailability([], null);
        return new StreamingAvailability(Offers(entry, country), SafeLink(entry.Link));
    }

    private IReadOnlyList<StreamingOffer> Offers(TmdbCountryProviders entry, string country)
    {
        var offers = new List<StreamingOffer>();
        void Add(IReadOnlyList<TmdbProviderEntry>? providers, StreamingOfferType type)
        {
            if (providers is null) return;
            foreach (var p in providers.Where(p => !string.IsNullOrWhiteSpace(p.ProviderName)).DistinctBy(p => p.ProviderId).OrderBy(p => p.DisplayPriority ?? int.MaxValue))
                offers.Add(new StreamingOffer(p.ProviderName!.Trim(), type, country, null, artwork.Logo(p.LogoPath)));
        }

        // The order the UI shows: ways to watch without paying per title first.
        Add(entry.Flatrate, StreamingOfferType.Subscription);
        Add(entry.Free, StreamingOfferType.Free);
        Add(entry.Ads, StreamingOfferType.Ads);
        Add(entry.Rent, StreamingOfferType.Rent);
        Add(entry.Buy, StreamingOfferType.Buy);
        return offers;
    }

    /// <summary>The link is shown to people, so only a plain https link to the data source itself is accepted.</summary>
    private static string? SafeLink(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && AllowedLinkHosts.Any(h => uri.Host == h || uri.Host.EndsWith("." + h, StringComparison.Ordinal))
            ? uri.AbsoluteUri
            : null;
}
