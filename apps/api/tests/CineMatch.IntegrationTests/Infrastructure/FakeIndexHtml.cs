using CineMatch.Application.Seo;

namespace CineMatch.IntegrationTests.Infrastructure;

/// <summary>Stands in for the web proxy's index.html: the same kinds of tags the built app has, including defaults a public page must replace.</summary>
public sealed class FakeIndexHtml : IIndexHtmlTemplate
{
    public const string Default = """
        <!doctype html>
        <html lang="tr" data-theme="dark">
          <head>
            <meta charset="UTF-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <meta name="description" content="CineMatch — ne izleyeceğine karar vermenin en kolay yolu." />
            <meta property="og:site_name" content="CineMatch" />
            <meta property="og:title" content="CineMatch" />
            <meta name="twitter:card" content="summary" />
            <title>CineMatch</title>
            <script>try { document.documentElement.dataset.theme = 'dark' } catch {}</script>
            <script type="module" crossorigin src="/assets/index-TEST.js"></script>
            <link rel="stylesheet" crossorigin href="/assets/index-TEST.css">
          </head>
          <body>
            <div id="root"></div>
          </body>
        </html>
        """;

    /// <summary>Null simulates a web container that cannot be reached.</summary>
    public string? Html { get; set; } = Default;

    public Task<string?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Html);
}
