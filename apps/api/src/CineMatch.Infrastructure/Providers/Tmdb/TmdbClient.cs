using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>Typed HTTP client for the few TMDB v3 endpoints CineMatch needs.</summary>
internal sealed class TmdbClient(HttpClient http, IOptions<TmdbOptions> options)
{
    private readonly TmdbOptions _options = options.Value;

    /// <param name="extraQuery">Already-escaped extra parameters (Discover filters), each starting with "&amp;". Discover omits <c>region</c>: it would re-interpret the release-date filters per country.</param>
    public async Task<TmdbListResponse> GetListAsync(string path, int page, CancellationToken cancellationToken, string? extraQuery = null)
    {
        var region = extraQuery is null ? $"&region={_options.Region}" : "";
        var url = $"{path}?language={_options.Language}{region}&include_adult=false&page={page.ToString(CultureInfo.InvariantCulture)}{extraQuery}";
        return await GetAsync<TmdbListResponse>(url, cancellationToken)
            ?? throw new HttpRequestException($"TMDB list {path} returned no content.");
    }

    public Task<TmdbDetails?> GetDetailsAsync(MediaType type, int id, string language, bool withAppendices, CancellationToken cancellationToken)
    {
        var kind = type == MediaType.Movie ? "movie" : "tv";
        var append = withAppendices ? "&append_to_response=credits,external_ids,recommendations" : "";
        return GetAsync<TmdbDetails>($"{kind}/{id.ToString(CultureInfo.InvariantCulture)}?language={language}{append}", cancellationToken);
    }

    public Task<TmdbWatchProviders?> GetWatchProvidersAsync(MediaType type, int id, CancellationToken cancellationToken) =>
        GetAsync<TmdbWatchProviders>($"{(type == MediaType.Movie ? "movie" : "tv")}/{id.ToString(CultureInfo.InvariantCulture)}/watch/providers", cancellationToken);

    /// <param name="languages">Comma-separated ISO 639-1 codes of the video languages to include (plus "null" for language-less clips).</param>
    public Task<TmdbVideos?> GetVideosAsync(MediaType type, int id, string languages, CancellationToken cancellationToken) =>
        GetAsync<TmdbVideos>($"{(type == MediaType.Movie ? "movie" : "tv")}/{id.ToString(CultureInfo.InvariantCulture)}/videos?include_video_language={languages}", cancellationToken);

    public Task<TmdbPerson?> GetPersonAsync(int id, string language, CancellationToken cancellationToken) =>
        GetAsync<TmdbPerson>($"person/{id.ToString(CultureInfo.InvariantCulture)}?language={language}", cancellationToken);

    private async Task<T?> GetAsync<T>(string url, CancellationToken cancellationToken) where T : class
    {
        using var response = await http.GetAsync(url, cancellationToken);
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotFound:
                return null;
            case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                throw new CatalogProviderException($"TMDB rejected the configured credentials ({(int)response.StatusCode}).", isFatal: true);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(TmdbJson.Options, cancellationToken);
    }
}
