using CineMatch.Application.Seo;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Seo;

/// <summary>
/// Fetches the built web app's index.html from the web proxy and reuses it briefly. If a refresh fails the last good copy
/// keeps serving, so a hiccup in the web container does not turn public pages into errors.
/// </summary>
public sealed class IndexHtmlTemplate(
    IHttpClientFactory httpClientFactory,
    IOptions<SeoOptions> options,
    TimeProvider timeProvider,
    ILogger<IndexHtmlTemplate> logger) : IIndexHtmlTemplate
{
    public const string HttpClientName = "web-index";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _html;
    private DateTime _fetchedAtUtc;

    public async Task<string?> GetAsync(CancellationToken cancellationToken)
    {
        if (IsFresh()) return _html;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsFresh()) return _html;
            try
            {
                using var client = httpClientFactory.CreateClient(HttpClientName);
                var html = await client.GetStringAsync(options.Value.IndexHtmlUrl, cancellationToken);
                if (html.Contains("</head>", StringComparison.OrdinalIgnoreCase))
                {
                    _html = html;
                    _fetchedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
                }
                else logger.LogWarning("The web entry document at the configured address has no head; keeping the previous copy");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not fetch the web entry document; {State}", _html is null ? "no copy to fall back on" : "serving the previous copy");
            }
            return _html;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IsFresh() => _html is not null && timeProvider.GetUtcNow().UtcDateTime - _fetchedAtUtc < options.Value.IndexHtmlCache;
}
