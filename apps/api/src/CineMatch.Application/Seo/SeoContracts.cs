namespace CineMatch.Application.Seo;

/// <summary>The web app's entry document (index.html), the shell every public page is built from.</summary>
public interface IIndexHtmlTemplate
{
    /// <summary>Null when the document cannot be fetched and none is remembered.</summary>
    Task<string?> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Everything a public title page puts in its head, and the plain-text fallback for clients without scripts.</summary>
public sealed record MediaPageHead(
    string DocumentTitle,
    string Title,
    string Description,
    string CanonicalUrl,
    string OpenGraphType,
    string? ImageUrl,
    bool LargeImageCard,
    bool Indexable,
    string JsonLd,
    string Heading,
    string Summary,
    string? Overview);

public abstract record MediaPageResult
{
    /// <summary>A permanent redirect to the canonical path (old URL, wrong or missing slug, wrong type prefix, odd casing).</summary>
    public sealed record Redirect(string Path) : MediaPageResult;

    public sealed record NotFound : MediaPageResult;

    public sealed record Found(MediaPageHead Head) : MediaPageResult;
}

public interface IMediaPageService
{
    /// <param name="slugAndId">The last path segment as requested.</param>
    /// <param name="requestedPath">The whole requested path, compared with the canonical one.</param>
    Task<MediaPageResult> ResolveAsync(string slugAndId, string requestedPath, CancellationToken cancellationToken);
}

public interface ISitemapService
{
    /// <summary>The sitemap index: the pages sitemap plus one file per block of eligible films and series.</summary>
    Task<string> IndexAsync(CancellationToken cancellationToken);

    string Pages();

    /// <summary>One file of film or series URLs; null when the page does not exist.</summary>
    Task<string?> MediaAsync(Domain.Catalog.MediaType type, int page, CancellationToken cancellationToken);

    string Robots();
}
