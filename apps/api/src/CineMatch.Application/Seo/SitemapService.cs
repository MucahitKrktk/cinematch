using System.Globalization;
using System.Security;
using System.Text;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Seo;

/// <summary>
/// A sitemap index with one file for the app's own pages and separate film and series files, each holding a block of
/// eligible titles (see <see cref="SeoEligibility"/>). A title that is in the catalog but not yet enriched is not listed.
/// </summary>
public sealed class SitemapService(
    IAppDbContext db,
    SeoEligibility eligibility,
    SeoUrls urls,
    SeoDocumentCache cache,
    IOptions<SeoOptions> options) : ISitemapService
{
    public const int MaxUrlsPerFile = 50_000;
    private const int MaxPage = 1_000; // far beyond any real catalog; stops pointless deep scans

    /// <summary>The app's own indexable pages (the ones the web proxy does not mark noindex).</summary>
    private static readonly string[] StaticPaths = ["/", "/discover", "/trends", "/tonight"];

    private SeoOptions Options => options.Value;

    private int PageSize => Math.Clamp(Options.SitemapPageSize, 1, MaxUrlsPerFile);

    public async Task<string> IndexAsync(CancellationToken cancellationToken) =>
        (await cache.GetOrCreateAsync("index", Options.SitemapCache, async () =>
        {
            var films = await CountAsync(MediaType.Movie, cancellationToken);
            var series = await CountAsync(MediaType.TvShow, cancellationToken);

            var sb = Start("sitemapindex");
            Entry(sb, "sitemap", urls.Absolute("/sitemap-pages.xml"), null);
            for (var page = 1; page <= PageCount(films); page++) Entry(sb, "sitemap", urls.Absolute($"/sitemap-films-{page}.xml"), null);
            for (var page = 1; page <= PageCount(series); page++) Entry(sb, "sitemap", urls.Absolute($"/sitemap-series-{page}.xml"), null);
            return End(sb, "sitemapindex");
        }))!;

    public string Pages()
    {
        var sb = Start("urlset");
        foreach (var path in StaticPaths) Entry(sb, "url", urls.Absolute(path), null);
        return End(sb, "urlset");
    }

    public async Task<string?> MediaAsync(MediaType type, int page, CancellationToken cancellationToken)
    {
        if (page is < 1 or > MaxPage) return null;

        return await cache.GetOrCreateAsync($"media:{type}:{page}", Options.SitemapCache, async () =>
        {
            var size = PageSize;
            var rows = await db.Media.AsNoTracking()
                .Where(eligibility.Query)
                .Where(m => m.Type == type)
                .OrderBy(m => m.Id)
                .Skip((page - 1) * size)
                .Take(size)
                .Select(m => new { m.Id, m.Title, m.DetailsSyncedAtUtc })
                .ToListAsync(cancellationToken);
            if (rows.Count == 0) return null;

            var sb = Start("urlset");
            foreach (var row in rows)
                Entry(sb, "url", urls.Absolute(SeoPaths.MediaPath(type, row.Title, row.Id)), row.DetailsSyncedAtUtc);
            return End(sb, "urlset");
        });
    }

    public string Robots() =>
        string.Join('\n',
            "# Private and helper pages are kept out of the index with noindex, not with Disallow: a crawler has to be able",
            "# to fetch a page to see that it asks not to be listed.",
            "User-agent: *",
            "Allow: /",
            "",
            $"Sitemap: {urls.Absolute("/sitemap.xml")}",
            "");

    private Task<int> CountAsync(MediaType type, CancellationToken cancellationToken) =>
        db.Media.AsNoTracking().Where(eligibility.Query).CountAsync(m => m.Type == type, cancellationToken);

    private int PageCount(int total) => (total + PageSize - 1) / PageSize;

    private static StringBuilder Start(string root) =>
        new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<").Append(root).Append(" xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");

    private static string End(StringBuilder sb, string root) => sb.Append("</").Append(root).Append(">\n").ToString();

    private static void Entry(StringBuilder sb, string element, string loc, DateTime? lastModifiedUtc)
    {
        sb.Append("  <").Append(element).Append("><loc>").Append(SecurityElement.Escape(loc)).Append("</loc>");
        if (lastModifiedUtc is { } at)
            sb.Append("<lastmod>").Append(at.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append("</lastmod>");
        sb.Append("</").Append(element).Append(">\n");
    }
}
