namespace CineMatch.Application.Seo;

public sealed class SeoOptions
{
    public const string SectionName = "Seo";

    /// <summary>The built web app's entry document. Public pages are this document with their own head; the web proxy serves it.</summary>
    public string IndexHtmlUrl { get; set; } = "http://web/index.html";

    /// <summary>How long the fetched entry document is reused (a deploy changes its asset names).</summary>
    public TimeSpan IndexHtmlCache { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>URLs per sitemap file (the protocol allows 50,000).</summary>
    public int SitemapPageSize { get; set; } = 10_000;

    /// <summary>How long a generated sitemap is reused, by the server and by clients (zero = always regenerate).</summary>
    public TimeSpan SitemapCache { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>A shorter overview is too thin to index a page for.</summary>
    public int MinOverviewLength { get; set; } = 40;
}
