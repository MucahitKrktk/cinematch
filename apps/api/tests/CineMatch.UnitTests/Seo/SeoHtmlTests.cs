using System.Text.RegularExpressions;
using CineMatch.Application.Seo;

namespace CineMatch.UnitTests.Seo;

public sealed class SeoHtmlTests
{
    private const string Template = """
        <!doctype html>
        <html lang="tr">
          <head>
            <meta charset="UTF-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <META NAME="Description" CONTENT="default description">
            <meta property="og:title" content="default" />
            <meta property='og:site_name' content='default' />
            <meta name="twitter:card" content="summary" />
            <meta name="robots" content="all" />
            <link rel="canonical" href="https://stale.example/">
            <title>
              CineMatch
            </title>
            <script>try { window.theme = '<title>x</title>' } catch {}</script>
            <script type="module" src="/assets/index-abc.js"></script>
          </head>
          <body>
            <div id="root"></div>
          </body>
        </html>
        """;

    private static MediaPageHead Head(bool indexable = true, string? image = "https://img.example/b.jpg", bool large = true, string title = "Interstellar (2014)") => new(
        DocumentTitle: $"{title} · CineMatch",
        Title: title,
        Description: "Bir grup kâşif \"solucan deliği\" & <geçit> arar.",
        CanonicalUrl: "https://cinematch.example.com/film/interstellar-0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30",
        OpenGraphType: "video.movie",
        ImageUrl: image,
        LargeImageCard: large,
        Indexable: indexable,
        JsonLd: """{"@context":"https://schema.org","@type":"Movie"}""",
        Heading: title,
        Summary: "Film · 2014 · Bilim Kurgu",
        Overview: "Uzun özet");

    private static int Count(string html, string pattern) => Regex.Matches(html, pattern, RegexOptions.IgnoreCase).Count;

    [Fact]
    public void The_pages_own_tags_replace_the_defaults_and_nothing_is_duplicated()
    {
        var html = SeoHtml.Render(Template, Head());

        Assert.Equal(1, Count(html, "<title>(?!x)")); // the one in the script string is not a document title
        Assert.Contains("<title>Interstellar (2014) · CineMatch</title>", html);
        Assert.DoesNotMatch(@"<title>\s*CineMatch\s*</title>", html);
        Assert.DoesNotContain("default description", html);
        Assert.DoesNotContain("stale.example", html);
        Assert.Equal(1, Count(html, "name=\"description\""));
        Assert.Equal(1, Count(html, "property=\"og:title\""));
        Assert.Equal(1, Count(html, "property=\"og:site_name\""));
        Assert.Equal(1, Count(html, "name=\"twitter:card\""));
        Assert.Equal(1, Count(html, "rel=\"canonical\""));
        Assert.DoesNotContain("content=\"all\"", html); // a stale robots tag does not survive
    }

    [Fact]
    public void Every_social_tag_is_present()
    {
        var html = SeoHtml.Render(Template, Head());

        Assert.Contains("<link rel=\"canonical\" href=\"https://cinematch.example.com/film/interstellar-0191f0c2-7d1e-7c3a-9b6f-2a4d5e8f1b30\" />", html);
        foreach (var expected in new[]
        {
            "property=\"og:site_name\" content=\"CineMatch\"", "property=\"og:locale\" content=\"tr_TR\"", "property=\"og:type\" content=\"video.movie\"",
            "property=\"og:title\" content=\"Interstellar (2014)\"", "property=\"og:url\" content=\"https://cinematch.example.com/film/interstellar-",
            "property=\"og:image\" content=\"https://img.example/b.jpg\"", "name=\"twitter:card\" content=\"summary_large_image\"",
            "name=\"twitter:title\" content=\"Interstellar (2014)\"", "name=\"twitter:image\" content=\"https://img.example/b.jpg\"",
        })
            Assert.Contains(expected, html);
        Assert.Contains("<script type=\"application/ld+json\">{\"@context\":\"https://schema.org\",\"@type\":\"Movie\"}</script>", html);
    }

    [Fact]
    public void Text_is_attribute_safe()
    {
        var html = SeoHtml.Render(Template, Head(title: "A \"B\" <script>alert(1)</script> & C"));

        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.Contains("content=\"Bir grup kâşif &quot;solucan deliği&quot; &amp; &lt;geçit&gt; arar.\"", html);
        Assert.Contains("<h1>A &quot;B&quot; &lt;script&gt;alert(1)&lt;/script&gt; &amp; C</h1>", html);
    }

    [Fact]
    public void The_apps_own_scripts_and_root_element_are_untouched_and_a_noscript_fallback_follows_the_root()
    {
        var html = SeoHtml.Render(Template, Head());

        Assert.Contains("<script>try { window.theme = '<title>x</title>' } catch {}</script>", html); // not mistaken for the document title
        Assert.Contains("<script type=\"module\" src=\"/assets/index-abc.js\"></script>", html);
        Assert.Matches(@"<div id=""root""></div><noscript><article><h1>Interstellar \(2014\)</h1><p>Film · 2014 · Bilim Kurgu</p><p>Uzun özet</p></article></noscript>", html);
        Assert.True(html.IndexOf("</title>", StringComparison.Ordinal) < html.IndexOf("</head>", StringComparison.Ordinal));
    }

    [Fact]
    public void A_title_that_should_not_be_indexed_says_so_and_an_indexable_one_does_not()
    {
        Assert.Contains("<meta name=\"robots\" content=\"noindex, follow\" />", SeoHtml.Render(Template, Head(indexable: false)));
        Assert.DoesNotContain("robots", SeoHtml.Render(Template, Head(indexable: true)));
    }

    [Fact]
    public void Without_a_backdrop_the_card_is_the_small_one_and_without_any_image_there_are_no_image_tags()
    {
        Assert.Contains("name=\"twitter:card\" content=\"summary\"", SeoHtml.Render(Template, Head(large: false)));

        var imageless = SeoHtml.Render(Template, Head(image: null));
        Assert.DoesNotContain("og:image", imageless);
        Assert.DoesNotContain("twitter:image", imageless);
        Assert.Contains("name=\"twitter:card\" content=\"summary\"", imageless);
    }

    [Fact]
    public void The_not_found_shell_is_noindex_and_keeps_the_app()
    {
        var html = SeoHtml.RenderNotFound(Template);

        Assert.Contains("<title>Sayfa bulunamadı · CineMatch</title>", html);
        Assert.Contains("<meta name=\"robots\" content=\"noindex, nofollow\" />", html);
        Assert.DoesNotContain("canonical", html);
        Assert.DoesNotContain("og:", html);
        Assert.Contains("<script type=\"module\" src=\"/assets/index-abc.js\"></script>", html);
        Assert.DoesNotContain("<noscript>", html);
    }

    [Fact]
    public void A_document_without_a_head_is_served_as_it_is() =>
        Assert.Equal("<p>no head</p>", SeoHtml.Render("<p>no head</p>", Head()));
}

public sealed class ShareDescriptionTests
{
    [Fact]
    public void Whitespace_collapses_and_long_text_is_cut_with_an_ellipsis_at_160()
    {
        Assert.Equal("Kısa özet", MediaPageService.ShareDescription("  Kısa  \n özet ", "fallback"));

        var cut = MediaPageService.ShareDescription(new string('a', 400), "fallback");
        Assert.Equal(160, cut.Length);
        Assert.EndsWith("…", cut);
    }

    [Fact]
    public void Without_an_overview_the_fallback_is_used() =>
        Assert.Equal("Dune — Film · CineMatch", MediaPageService.ShareDescription(null, "Dune — Film · CineMatch"));

    [Fact]
    public void The_cut_never_splits_a_surrogate_pair()
    {
        var text = new string('a', 158) + "😀😀😀";
        var cut = MediaPageService.ShareDescription(text, "x");
        Assert.True(cut.Length <= 160);
        for (var i = 0; i < cut.Length; i++)
        {
            if (char.IsHighSurrogate(cut[i])) Assert.True(i + 1 < cut.Length && char.IsLowSurrogate(cut[i + 1]), "a surrogate pair was split");
        }
    }
}
