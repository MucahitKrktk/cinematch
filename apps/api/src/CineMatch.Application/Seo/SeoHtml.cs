using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace CineMatch.Application.Seo;

/// <summary>
/// Builds a public page from the web app's entry document: its title, description, robots, canonical, Open Graph and
/// Twitter tags are replaced by the page's own and its JSON-LD is added, so clients that never run scripts (link previews,
/// crawlers) read them in the first response. Everything else, including the scripts, is left exactly as built.
/// </summary>
public static partial class SeoHtml
{
    public static string Render(string template, MediaPageHead head)
    {
        var tags = new StringBuilder();
        tags.Append("<title>").Append(Encode(head.DocumentTitle)).AppendLine("</title>");
        Meta(tags, "name", "description", head.Description);
        if (!head.Indexable) Meta(tags, "name", "robots", "noindex, follow");
        tags.Append("<link rel=\"canonical\" href=\"").Append(Encode(head.CanonicalUrl)).AppendLine("\" />");
        Meta(tags, "property", "og:site_name", "CineMatch");
        Meta(tags, "property", "og:locale", "tr_TR");
        Meta(tags, "property", "og:type", head.OpenGraphType);
        Meta(tags, "property", "og:title", head.Title);
        Meta(tags, "property", "og:description", head.Description);
        Meta(tags, "property", "og:url", head.CanonicalUrl);
        if (head.ImageUrl is not null) Meta(tags, "property", "og:image", head.ImageUrl);
        Meta(tags, "name", "twitter:card", head.ImageUrl is not null && head.LargeImageCard ? "summary_large_image" : "summary");
        Meta(tags, "name", "twitter:title", head.Title);
        Meta(tags, "name", "twitter:description", head.Description);
        if (head.ImageUrl is not null) Meta(tags, "name", "twitter:image", head.ImageUrl);
        tags.Append("<script type=\"application/ld+json\">").Append(head.JsonLd).AppendLine("</script>");

        var noscript = new StringBuilder("<noscript><article><h1>").Append(Encode(head.Heading)).Append("</h1><p>").Append(Encode(head.Summary)).Append("</p>");
        if (head.Overview is not null) noscript.Append("<p>").Append(Encode(head.Overview)).Append("</p>");
        noscript.Append("</article></noscript>");

        return Assemble(template, tags.ToString(), noscript.ToString());
    }

    /// <summary>The same shell for a title that does not exist: the app renders its own "not found", search engines drop the URL.</summary>
    public static string RenderNotFound(string template)
    {
        var tags = new StringBuilder();
        tags.AppendLine("<title>Sayfa bulunamadı · CineMatch</title>");
        Meta(tags, "name", "robots", "noindex, nofollow");
        return Assemble(template, tags.ToString(), noscript: null);
    }

    private static string Assemble(string template, string headTags, string? noscript)
    {
        var html = Strip(template);
        var close = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (close < 0) return template; // not a document we know how to extend: serve it untouched
        html = html.Insert(close, headTags);

        if (noscript is not null)
        {
            var root = RootElement().Match(html);
            if (root.Success) html = html.Insert(root.Index + root.Length, noscript);
        }
        return html;
    }

    /// <summary>Removes the tags the page replaces. Script bodies are skipped, so a "&lt;title&gt;" inside a script string survives.</summary>
    private static string Strip(string template) =>
        Replaceable().Replace(template, match => match.Groups["script"].Success ? match.Value : "");

    private static void Meta(StringBuilder sb, string attribute, string key, string content) =>
        sb.Append("<meta ").Append(attribute).Append("=\"").Append(key).Append("\" content=\"").Append(Encode(content)).AppendLine("\" />");

    // Encodes only what HTML needs (& < > " '), leaving Turkish letters and the middle dot as they are.
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

    private static string Encode(string value) => Encoder.Encode(value);

    [GeneratedRegex(
        @"(?<script><script\b.*?</script>)"
        + @"|<title\b[^>]*>.*?</title>\s*"
        + @"|<link\b[^>]*\brel\s*=\s*[""']canonical[""'][^>]*>\s*"
        + @"|<meta\b[^>]*\b(?:name|property)\s*=\s*[""'](?:description|robots|og:[^""']*|twitter:[^""']*)[""'][^>]*>\s*",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Replaceable();

    [GeneratedRegex(@"<div\s+id\s*=\s*[""']root[""']\s*>\s*</div>", RegexOptions.IgnoreCase)]
    private static partial Regex RootElement();
}
