using CineMatch.Api.Infrastructure;
using CineMatch.Application.Seo;
using CineMatch.Domain.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CineMatch.Api.Controllers;

/// <summary>robots.txt and the sitemaps. Served by the API (through the web proxy) so they can never fall back to the app's index.html.</summary>
[ApiController]
[AllowAnonymous]
public sealed class SitemapController(ISitemapService sitemaps, IOptions<SeoOptions> options) : ControllerBase
{
    private const string Xml = "application/xml; charset=utf-8";

    private string CacheControl
    {
        get
        {
            var seconds = (int)Math.Max(0, options.Value.SitemapCache.TotalSeconds);
            return seconds == 0 ? "no-cache" : $"public, max-age={seconds}";
        }
    }

    [HttpGet("robots.txt")]
    [HttpHead("robots.txt")]
    public IActionResult Robots() => ConditionalContent.Create(this, sitemaps.Robots(), "text/plain; charset=utf-8", CacheControl);

    [HttpGet("sitemap.xml")]
    [HttpHead("sitemap.xml")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        ConditionalContent.Create(this, await sitemaps.IndexAsync(cancellationToken), Xml, CacheControl);

    [HttpGet("sitemap-pages.xml")]
    [HttpHead("sitemap-pages.xml")]
    public IActionResult Pages() => ConditionalContent.Create(this, sitemaps.Pages(), Xml, CacheControl);

    [HttpGet("sitemap-films-{page:int}.xml")]
    [HttpHead("sitemap-films-{page:int}.xml")]
    public Task<IActionResult> Films(int page, CancellationToken cancellationToken) => MediaFile(MediaType.Movie, page, cancellationToken);

    [HttpGet("sitemap-series-{page:int}.xml")]
    [HttpHead("sitemap-series-{page:int}.xml")]
    public Task<IActionResult> Series(int page, CancellationToken cancellationToken) => MediaFile(MediaType.TvShow, page, cancellationToken);

    private async Task<IActionResult> MediaFile(MediaType type, int page, CancellationToken cancellationToken)
    {
        var xml = await sitemaps.MediaAsync(type, page, cancellationToken);
        return xml is null ? NotFound() : ConditionalContent.Create(this, xml, Xml, CacheControl);
    }
}
