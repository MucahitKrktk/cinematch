using System.Text.RegularExpressions;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>
/// TMDB implementation of <see cref="ITrailerProvider"/> (GET {movie|tv}/{id}/videos). Only YouTube clips are used, and only
/// the video id leaves this class: it is checked against YouTube's id alphabet, so nothing from the source can shape a URL.
/// </summary>
internal sealed partial class TmdbTrailerProvider(IHttpClientFactory httpClientFactory, IOptions<TmdbOptions> options, TimeProvider timeProvider) : ITrailerProvider
{
    private const int CacheCapacity = 5_000;
    private readonly TmdbOptions _options = options.Value;
    private readonly TtlCache<MediaTrailer?> _cache = new(timeProvider, CacheCapacity);

    [GeneratedRegex("^[A-Za-z0-9_-]{6,20}$")]
    private static partial Regex YouTubeId();

    public Task<MediaTrailer?> GetTrailerAsync(IReadOnlyCollection<ExternalMediaRef> references, CancellationToken cancellationToken)
    {
        var tmdb = references.FirstOrDefault(r => r.Provider == TmdbMetadataProvider.ProviderName);
        if (tmdb is null || !TmdbMapper.TryParseExternalId(tmdb.ExternalId, out var type, out var id))
            return Task.FromResult<MediaTrailer?>(null);

        return _cache.GetAsync(tmdb.ExternalId, () => LoadAsync(type, id), _options.ExtrasCacheTtl, _options.WatchProvidersFailureTtl, cancellationToken);
    }

    private async Task<MediaTrailer?> LoadAsync(MediaType type, int id)
    {
        var client = new TmdbClient(httpClientFactory.CreateClient(TmdbMetadataProvider.HttpClientName), options);
        var response = await client.GetVideosAsync(type, id, $"{Preferred},{Fallback},null", CancellationToken.None);
        return Pick(response?.Results, Preferred);
    }

    private string Preferred => Code(_options.Language);
    private string Fallback => Code(_options.FallbackLanguage ?? "en-US");
    private static string Code(string language) => language.Split('-')[0].ToLowerInvariant();

    /// <summary>A trailer beats a teaser; within a kind the catalog language wins, then official uploads, then the newest.</summary>
    internal static MediaTrailer? Pick(IReadOnlyList<TmdbVideo>? videos, string preferredLanguage)
    {
        var best = (videos ?? [])
            .Where(v => string.Equals(v.Site, "YouTube", StringComparison.OrdinalIgnoreCase) && v.Key is not null && YouTubeId().IsMatch(v.Key))
            .Where(v => v.Type is "Trailer" or "Teaser")
            .OrderBy(v => v.Type == "Trailer" ? 0 : 1)
            .ThenBy(v => string.Equals(v.Iso6391, preferredLanguage, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(v => v.Official ? 0 : 1)
            .ThenByDescending(v => v.PublishedAt, StringComparer.Ordinal)
            .FirstOrDefault();
        return best is null ? null : new MediaTrailer(best.Key!, string.IsNullOrWhiteSpace(best.Name) ? null : best.Name.Trim(), best.Iso6391?.ToLowerInvariant());
    }
}
