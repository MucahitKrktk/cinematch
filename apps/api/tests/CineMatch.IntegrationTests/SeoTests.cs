using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CineMatch.Application.Seo;
using CineMatch.Domain.Catalog;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CineMatch.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed partial class SeoTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Site = "https://cinematch.example.com";
    private const string LongOverview = "Bu özet, arama motorlarının sayfayı dizine eklemesi için yeterince uzun, gerçek bir anlatımdır.";
    private static readonly XNamespace Sitemap = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private readonly HttpClient _client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false, BaseAddress = new Uri("https://localhost") });
    private readonly List<Guid> _inserted = [];
    private readonly SeoOptions _options = factory.Services.GetRequiredService<IOptions<SeoOptions>>().Value;
    private readonly SeoOptions _originalOptions = new()
    {
        SitemapCache = factory.Services.GetRequiredService<IOptions<SeoOptions>>().Value.SitemapCache,
        SitemapPageSize = factory.Services.GetRequiredService<IOptions<SeoOptions>>().Value.SitemapPageSize,
    };

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        factory.IndexHtml.Html = FakeIndexHtml.Default;
        _options.SitemapCache = _originalOptions.SitemapCache;
        _options.SitemapPageSize = _originalOptions.SitemapPageSize;
        if (_inserted.Count > 0)
            await factory.WithDbAsync(async db => await db.Media.Where(m => _inserted.Contains(m.Id)).ExecuteDeleteAsync());
    }

    // ---- helpers --------------------------------------------------------------------------------------------------

    private Task<Guid> IdAsync(string title) =>
        factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private async Task<Guid> InsertAsync(
        string title, MediaType type = MediaType.Movie, string? overview = LongOverview, string? poster = "/poster.jpg",
        bool adult = false, bool enriched = true, bool genre = true, string? imdb = null)
    {
        var metadata = new MediaMetadata(type, title, title, null, overview, null, new DateOnly(2020, 5, 17), null, 100, "en", ["US"], poster, "/backdrop.jpg", 1, adult, null);
        var media = Media.Create(metadata, complete: enriched, DateTime.UtcNow);
        if (imdb is not null) media.LinkExternalId("imdb", imdb);
        await factory.WithDbAsync(async db =>
        {
            if (genre) media.ReplaceGenres([await db.Genres.FirstAsync()]);
            db.Media.Add(media);
            await db.SaveChangesAsync();
            return 0;
        });
        _inserted.Add(media.Id);
        return media.Id;
    }

    private static string FilmPath(string slug, Guid id) => $"/film/{slug}-{id}";

    private static string? Meta(string html, string key)
    {
        var match = Regex.Match(html, $"<meta (?:name|property)=\"{Regex.Escape(key)}\" content=\"([^\"]*)\"");
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    private static JsonElement JsonLd(string html)
    {
        var match = JsonLdBlock().Match(html);
        Assert.True(match.Success, "no JSON-LD block");
        return JsonDocument.Parse(match.Groups[1].Value).RootElement.Clone();
    }

    [GeneratedRegex("<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex JsonLdBlock();

    private static int Occurrences(string html, string pattern) => Regex.Matches(html, pattern).Count;

    private static IReadOnlyList<string> Locs(string xml) => XDocument.Parse(xml).Descendants(Sitemap + "loc").Select(e => e.Value).ToList();

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : response.Content.Headers.TryGetValues(name, out var content) ? string.Join(",", content) : null;

    // ---- canonical URLs and redirects -----------------------------------------------------------------------------

    [Fact]
    public async Task Old_movie_urls_redirect_permanently_to_the_film_or_series_url()
    {
        var film = await IdAsync("Interstellar");
        var series = await IdAsync("Dark");

        var filmResponse = await _client.GetAsync($"/movie/{film}");
        Assert.Equal(HttpStatusCode.MovedPermanently, filmResponse.StatusCode);
        Assert.Equal(FilmPath("interstellar", film), filmResponse.Headers.Location!.OriginalString);

        var seriesResponse = await _client.GetAsync($"/movie/{series}");
        Assert.Equal(HttpStatusCode.MovedPermanently, seriesResponse.StatusCode);
        Assert.Equal($"/dizi/dark-{series}", seriesResponse.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_redirect_keeps_the_query_string()
    {
        var film = await IdAsync("Interstellar");

        var response = await _client.GetAsync($"/movie/{film}?utm_source=mail&x=1");

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(FilmPath("interstellar", film) + "?utm_source=mail&x=1", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/film/yanlis-slug-{id}")]
    [InlineData("/film/{id}")]
    [InlineData("/film/INTERSTELLAR-{id}")]
    [InlineData("/film/interstellar-{ID}")]
    [InlineData("/film/interstellar-{id}/")]
    [InlineData("/dizi/interstellar-{id}")] // a film under the series prefix
    [InlineData("/movie/interstellar-{id}")]
    public async Task A_wrong_slug_prefix_casing_or_trailing_slash_redirects_to_the_one_canonical_url(string template)
    {
        var id = await IdAsync("Interstellar");
        var path = template.Replace("{id}", id.ToString()).Replace("{ID}", id.ToString().ToUpperInvariant());

        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(FilmPath("interstellar", id), response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_series_under_the_film_prefix_redirects_to_the_series_url_and_accents_become_plain_letters()
    {
        var id = await IdAsync("Shōgun");

        var response = await _client.GetAsync($"/film/shogun-{id}");

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal($"/dizi/shogun-{id}", response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/dizi/shogun-{id}")).StatusCode);
    }

    [Fact]
    public async Task The_canonical_url_is_served_not_redirected_again()
    {
        var id = await IdAsync("Interstellar");

        var response = await _client.GetAsync(FilmPath("interstellar", id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html; charset=utf-8", response.Content.Headers.ContentType!.ToString());
    }

    // ---- metadata in the first response ---------------------------------------------------------------------------

    [Fact]
    public async Task A_film_page_carries_title_description_canonical_open_graph_and_twitter_tags_in_the_first_response()
    {
        var id = await IdAsync("Interstellar");
        var canonical = $"{Site}{FilmPath("interstellar", id)}";

        var response = await _client.GetAsync(FilmPath("interstellar", id));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"<title>Interstellar \(\d{4}\) · CineMatch</title>", html);
        Assert.Equal($"<link rel=\"canonical\" href=\"{canonical}\" />", Regex.Match(html, "<link rel=\"canonical\"[^>]*>").Value);

        var description = Meta(html, "description")!;
        Assert.StartsWith("Dünya'nın kuraklık", description);
        Assert.True(description.Length <= 160);

        Assert.Equal("CineMatch", Meta(html, "og:site_name"));
        Assert.Equal("tr_TR", Meta(html, "og:locale"));
        Assert.Equal("video.movie", Meta(html, "og:type"));
        Assert.Matches(@"^Interstellar \(\d{4}\)$", Meta(html, "og:title"));
        Assert.Equal(description, Meta(html, "og:description"));
        Assert.Equal(canonical, Meta(html, "og:url"));
        Assert.StartsWith("https://image.tmdb.org/t/p/w1280/", Meta(html, "og:image"));

        Assert.Equal("summary_large_image", Meta(html, "twitter:card"));
        Assert.Equal(Meta(html, "og:title"), Meta(html, "twitter:title"));
        Assert.Equal(description, Meta(html, "twitter:description"));
        Assert.Equal(Meta(html, "og:image"), Meta(html, "twitter:image"));
    }

    [Fact]
    public async Task The_pages_tags_replace_the_apps_defaults_and_the_app_itself_is_untouched()
    {
        var id = await IdAsync("Interstellar");

        var html = await (await _client.GetAsync(FilmPath("interstellar", id))).Content.ReadAsStringAsync();

        Assert.Equal(1, Occurrences(html, "<title>"));
        Assert.DoesNotContain("<title>CineMatch</title>", html);
        Assert.DoesNotContain("ne izleyeceğine karar vermenin", html);
        Assert.Equal(1, Occurrences(html, "property=\"og:title\""));
        Assert.Equal(1, Occurrences(html, "name=\"twitter:card\""));
        Assert.Equal(1, Occurrences(html, "rel=\"canonical\""));
        Assert.Contains("<script type=\"module\" crossorigin src=\"/assets/index-TEST.js\"></script>", html);
        Assert.Contains("<link rel=\"stylesheet\" crossorigin href=\"/assets/index-TEST.css\">", html);
        Assert.Contains("<div id=\"root\"></div><noscript>", html); // the app mounts exactly where it always did
        Assert.Matches(@"<noscript><article><h1>Interstellar \(\d{4}\)</h1>", html);
    }

    [Fact]
    public async Task A_well_described_title_is_indexable()
    {
        var id = await IdAsync("Interstellar");

        var response = await _client.GetAsync(FilmPath("interstellar", id));
        var html = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("name=\"robots\"", html);
        Assert.Null(Header(response, "X-Robots-Tag"));
    }

    [Fact]
    public async Task A_series_page_uses_the_series_type_in_open_graph_and_json_ld()
    {
        var id = await IdAsync("Severance");

        var html = await (await _client.GetAsync($"/dizi/severance-{id}")).Content.ReadAsStringAsync();

        Assert.Equal("video.tv_show", Meta(html, "og:type"));
        Assert.Equal($"{Site}/dizi/severance-{id}", Meta(html, "og:url"));
        var ld = JsonLd(html);
        Assert.Equal("TVSeries", ld.GetProperty("@type").GetString());
        Assert.Equal("Severance", ld.GetProperty("name").GetString());
        Assert.Equal($"{Site}/dizi/severance-{id}", ld.GetProperty("url").GetString());
        Assert.True(ld.TryGetProperty("startDate", out _));
        Assert.False(ld.TryGetProperty("duration", out _)); // a series has no single runtime
        Assert.False(ld.TryGetProperty("aggregateRating", out _)); // never the provider's rating as if it were ours
    }

    [Fact]
    public async Task A_film_page_has_movie_json_ld_with_makers_cast_and_runtime()
    {
        var id = await IdAsync("Interstellar");

        var html = await (await _client.GetAsync(FilmPath("interstellar", id))).Content.ReadAsStringAsync();
        var ld = JsonLd(html);

        Assert.Equal("https://schema.org", ld.GetProperty("@context").GetString());
        Assert.Equal("Movie", ld.GetProperty("@type").GetString());
        Assert.Equal("Interstellar", ld.GetProperty("name").GetString());
        Assert.Equal($"{Site}{FilmPath("interstellar", id)}", ld.GetProperty("url").GetString());
        Assert.StartsWith("Dünya'nın kuraklık", ld.GetProperty("description").GetString());
        Assert.StartsWith("https://image.tmdb.org/t/p/w500/", ld.GetProperty("image").GetString());
        Assert.StartsWith("2014", ld.GetProperty("datePublished").GetString());
        Assert.Equal("PT169M", ld.GetProperty("duration").GetString());
        Assert.NotEmpty(ld.GetProperty("genre").EnumerateArray());
        var director = ld.GetProperty("director").EnumerateArray().First();
        Assert.Equal("Person", director.GetProperty("@type").GetString());
        Assert.Equal("Christopher Nolan", director.GetProperty("name").GetString());
        Assert.Contains(ld.GetProperty("actor").EnumerateArray(), a => a.GetProperty("@type").GetString() == "Person");
        Assert.False(ld.TryGetProperty("aggregateRating", out _));
    }

    [Fact]
    public async Task An_imdb_id_becomes_sameAs_and_a_malformed_one_does_not()
    {
        var good = await InsertAsync("Seo Fixture Imdb Good", imdb: "tt0816692");
        var bad = await InsertAsync("Seo Fixture Imdb Bad", imdb: "not-an-imdb-id");

        var goodLd = JsonLd(await (await _client.GetAsync(FilmPath("seo-fixture-imdb-good", good))).Content.ReadAsStringAsync());
        var badLd = JsonLd(await (await _client.GetAsync(FilmPath("seo-fixture-imdb-bad", bad))).Content.ReadAsStringAsync());

        Assert.Equal(["https://www.imdb.com/title/tt0816692/"], goodLd.GetProperty("sameAs").EnumerateArray().Select(e => e.GetString()));
        Assert.False(badLd.TryGetProperty("sameAs", out _));
    }

    [Fact]
    public async Task Hostile_text_cannot_break_out_of_the_head_or_the_json_ld()
    {
        const string title = "Şeker </script><b>x</b> & \"Kız\"";
        var id = await InsertAsync(title, overview: "Özet </script><script>alert(1)</script> \"tırnak\" & daha fazlası, yeterince uzun bir metin olsun diye.");

        var response = await _client.GetAsync(FilmPath("seker-script-b-x-b-kiz", id)); // accents and markup reduce to a plain slug
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("</script><b>", html);
        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.Equal(1, Occurrences(html, "application/ld\\+json"));
        Assert.Equal(title, JsonLd(html).GetProperty("name").GetString()); // still valid JSON that says exactly what the title says
        Assert.Contains("Şeker", Meta(html, "og:title"));
        Assert.Contains("\"Kız\"", Meta(html, "og:title"));
        Assert.Contains("alert(1)", Meta(html, "description")); // as text, harmless
    }

    [Fact]
    public async Task Pages_support_head_requests_and_conditional_requests()
    {
        var id = await IdAsync("Interstellar");
        var path = FilmPath("interstellar", id);

        var head = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Head, path));
        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Equal("text/html; charset=utf-8", head.Content.Headers.ContentType!.ToString()); // (Kestrel drops the body of a HEAD answer; the in-memory test server does not)

        var first = await _client.GetAsync(path);
        var etag = first.Headers.ETag!.Tag;
        Assert.Equal("no-cache", first.Headers.CacheControl!.ToString()); // the shell names hashed assets: always revalidated

        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        Assert.Equal(HttpStatusCode.NotModified, (await _client.SendAsync(request)).StatusCode);
    }

    // ---- 404 and index control ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("/film/does-not-exist-{random}")]
    [InlineData("/dizi/does-not-exist-{random}")]
    [InlineData("/movie/{random}")]
    [InlineData("/film/not-an-id")]
    [InlineData("/film/interstellar-12345")]
    [InlineData("/dizi/{random}x")]
    public async Task An_unknown_or_malformed_title_is_a_real_404_that_still_loads_the_app_and_is_not_indexed(string template)
    {
        var response = await _client.GetAsync(template.Replace("{random}", Guid.NewGuid().ToString()));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("<div id=\"root\"></div>", html); // the app renders its own "not found"
        Assert.Contains("/assets/index-TEST.js", html);
        Assert.Contains("<meta name=\"robots\" content=\"noindex, nofollow\" />", html);
        Assert.Contains("<title>Sayfa bulunamadı · CineMatch</title>", html);
        Assert.DoesNotContain("rel=\"canonical\"", html);
        Assert.Equal("noindex, nofollow", Header(response, "X-Robots-Tag"));
    }

    [Fact]
    public async Task An_adult_title_is_a_404_even_with_a_correct_url()
    {
        var id = await InsertAsync("Seo Fixture Adult", adult: true);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(FilmPath("seo-fixture-adult", id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/movie/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("unenriched")]
    [InlineData("no-poster")]
    [InlineData("short-overview")]
    [InlineData("no-overview")]
    [InlineData("no-genre")]
    public async Task A_title_that_is_too_thin_is_served_but_asks_not_to_be_indexed(string kind)
    {
        var id = kind switch
        {
            "unenriched" => await InsertAsync("Seo Fixture Thin", enriched: false),
            "no-poster" => await InsertAsync("Seo Fixture Thin", poster: null),
            "short-overview" => await InsertAsync("Seo Fixture Thin", overview: "Çok kısa."),
            "no-overview" => await InsertAsync("Seo Fixture Thin", overview: null),
            _ => await InsertAsync("Seo Fixture Thin", genre: false),
        };

        var response = await _client.GetAsync(FilmPath("seo-fixture-thin", id));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // people can still open it; the app does the rest
        Assert.Contains("<meta name=\"robots\" content=\"noindex, follow\" />", html);
        Assert.Equal("noindex, follow", Header(response, "X-Robots-Tag"));
        Assert.NotNull(Meta(html, "description")); // a usable fallback
    }

    [Fact]
    public async Task When_the_web_document_cannot_be_fetched_pages_are_a_503_but_redirects_still_work()
    {
        var id = await IdAsync("Interstellar");
        factory.IndexHtml.Html = null;

        var page = await _client.GetAsync(FilmPath("interstellar", id));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, page.StatusCode);
        Assert.Equal("30", Header(page, "Retry-After"));

        Assert.Equal(HttpStatusCode.MovedPermanently, (await _client.GetAsync($"/movie/{id}")).StatusCode);
    }

    [Fact]
    public async Task API_answers_are_marked_noindex_including_errors_and_health()
    {
        var id = await IdAsync("Interstellar");

        foreach (var path in new[] { $"/api/v1/media/{id}", $"/api/v1/media/{Guid.NewGuid()}", "/api/v1/swipe", "/api/v1/catalog?limit=2", "/health" })
        {
            var response = await _client.GetAsync(path);
            Assert.Equal("noindex, nofollow", Header(response, "X-Robots-Tag"));
        }
        Assert.Null(Header(await _client.GetAsync("/robots.txt"), "X-Robots-Tag")); // only the API
    }

    // ---- robots.txt -----------------------------------------------------------------------------------------------

    [Fact]
    public async Task Robots_txt_is_plain_text_allows_the_site_and_names_the_sitemap()
    {
        var response = await _client.GetAsync("/robots.txt");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.DoesNotContain("<html", body, StringComparison.OrdinalIgnoreCase); // never the app's index.html
        Assert.Contains("User-agent: *", body);
        Assert.Contains("Allow: /", body);
        Assert.Contains($"Sitemap: {Site}/sitemap.xml", body);
        Assert.DoesNotMatch(@"(?mi)^\s*Disallow:\s*/(film|dizi|assets|api)?\s*$", body); // the pages, the app's files and the API a crawler renders with stay reachable
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/robots.txt"))).StatusCode);
    }

    // ---- sitemaps -------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_sitemap_index_lists_the_pages_films_and_series_files_as_xml()
    {
        var response = await _client.GetAsync("/sitemap.xml");
        var xml = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/xml; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.Equal("sitemapindex", XDocument.Parse(xml).Root!.Name.LocalName);
        Assert.Equal(
            [$"{Site}/sitemap-pages.xml", $"{Site}/sitemap-films-1.xml", $"{Site}/sitemap-series-1.xml"],
            Locs(xml));
    }

    [Fact]
    public async Task The_pages_sitemap_lists_the_indexable_app_pages()
    {
        var locs = Locs(await (await _client.GetAsync("/sitemap-pages.xml")).Content.ReadAsStringAsync());

        Assert.Equal([$"{Site}/", $"{Site}/discover", $"{Site}/trends", $"{Site}/tonight"], locs);
    }

    [Fact]
    public async Task Film_and_series_sitemaps_are_separate_and_use_canonical_urls()
    {
        var film = await IdAsync("Interstellar");
        var series = await IdAsync("Shōgun");

        var films = Locs(await (await _client.GetAsync("/sitemap-films-1.xml")).Content.ReadAsStringAsync());
        var shows = Locs(await (await _client.GetAsync("/sitemap-series-1.xml")).Content.ReadAsStringAsync());

        Assert.Contains($"{Site}{FilmPath("interstellar", film)}", films);
        Assert.Contains($"{Site}/dizi/shogun-{series}", shows);
        Assert.All(films, l => Assert.StartsWith($"{Site}/film/", l));
        Assert.All(shows, l => Assert.StartsWith($"{Site}/dizi/", l));
        Assert.Empty(films.Intersect(shows));
    }

    [Fact]
    public async Task Only_adult_free_poster_having_described_enriched_titles_are_listed()
    {
        var good = await InsertAsync("Seo Fixture Good Film");
        var goodSeries = await InsertAsync("Seo Fixture Good Series", MediaType.TvShow);
        var adult = await InsertAsync("Seo Fixture Adult Film", adult: true);
        var noPoster = await InsertAsync("Seo Fixture No Poster", poster: null);
        var shortOverview = await InsertAsync("Seo Fixture Short Overview", overview: "Kısa.");
        var noOverview = await InsertAsync("Seo Fixture No Overview", overview: null);
        var unenriched = await InsertAsync("Seo Fixture Unenriched", enriched: false);
        var noGenre = await InsertAsync("Seo Fixture No Genre", genre: false);
        var unenrichedSeries = await InsertAsync("Seo Fixture Unenriched Series", MediaType.TvShow, enriched: false);

        var films = string.Join("\n", Locs(await (await _client.GetAsync("/sitemap-films-1.xml")).Content.ReadAsStringAsync()));
        var shows = string.Join("\n", Locs(await (await _client.GetAsync("/sitemap-series-1.xml")).Content.ReadAsStringAsync()));

        Assert.Contains(good.ToString(), films);
        Assert.Contains(goodSeries.ToString(), shows);
        foreach (var excluded in new[] { adult, noPoster, shortOverview, noOverview, unenriched, noGenre })
            Assert.DoesNotContain(excluded.ToString(), films);
        Assert.DoesNotContain(unenrichedSeries.ToString(), shows);
        Assert.DoesNotContain(good.ToString(), shows); // a film is never listed as a series, nor the reverse
        Assert.DoesNotContain(goodSeries.ToString(), films);
    }

    [Fact]
    public async Task The_sitemaps_contain_exactly_the_eligible_titles_and_every_listed_page_opens_as_indexable()
    {
        var eligible = factory.Services.GetRequiredService<SeoEligibility>();
        var expected = await factory.WithDbAsync(async db => new
        {
            Films = await db.Media.Where(eligible.Query).CountAsync(m => m.Type == MediaType.Movie),
            Series = await db.Media.Where(eligible.Query).CountAsync(m => m.Type == MediaType.TvShow),
            Catalog = await db.Media.CountAsync(),
        });

        var films = Locs(await (await _client.GetAsync("/sitemap-films-1.xml")).Content.ReadAsStringAsync());
        var shows = Locs(await (await _client.GetAsync("/sitemap-series-1.xml")).Content.ReadAsStringAsync());

        Assert.Equal(expected.Films, films.Count);
        Assert.Equal(expected.Series, shows.Count);
        Assert.True(films.Count + shows.Count > 0);
        Assert.Equal(films.Count, films.Distinct().Count());

        foreach (var loc in films.Concat(shows).Take(8))
        {
            var response = await _client.GetAsync(loc[Site.Length..]);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); // listed URLs are canonical: no redirect, no 404
            Assert.DoesNotContain("name=\"robots\"", await response.Content.ReadAsStringAsync());
        }
        Assert.True(expected.Catalog >= expected.Films + expected.Series);
    }

    [Fact]
    public async Task Sitemap_entries_carry_a_lastmod_in_the_sitemap_format()
    {
        await InsertAsync("Seo Fixture Dated");

        var xml = await (await _client.GetAsync("/sitemap-films-1.xml")).Content.ReadAsStringAsync();

        Assert.Matches(@"<lastmod>\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z</lastmod>", xml);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>", xml);
    }

    [Fact]
    public async Task Large_catalogs_are_split_into_pages_that_together_list_every_title_once()
    {
        _options.SitemapPageSize = 2;
        var eligible = factory.Services.GetRequiredService<SeoEligibility>();
        var films = await factory.WithDbAsync(db => db.Media.Where(eligible.Query).CountAsync(m => m.Type == MediaType.Movie));
        var pages = (films + 1) / 2;
        Assert.True(pages >= 2, "the dev catalog is expected to need several pages at two URLs per file");

        var index = Locs(await (await _client.GetAsync("/sitemap.xml")).Content.ReadAsStringAsync());
        for (var page = 1; page <= pages; page++) Assert.Contains($"{Site}/sitemap-films-{page}.xml", index);
        Assert.DoesNotContain($"{Site}/sitemap-films-{pages + 1}.xml", index);

        var all = new List<string>();
        for (var page = 1; page <= pages; page++)
        {
            var locs = Locs(await (await _client.GetAsync($"/sitemap-films-{page}.xml")).Content.ReadAsStringAsync());
            Assert.InRange(locs.Count, 1, 2);
            all.AddRange(locs);
        }
        Assert.Equal(films, all.Count);
        Assert.Equal(films, all.Distinct().Count());
    }

    [Theory]
    [InlineData("/sitemap-films-0.xml")]
    [InlineData("/sitemap-films-999.xml")]
    [InlineData("/sitemap-series-999.xml")]
    [InlineData("/sitemap-films-1000000.xml")]
    [InlineData("/sitemap-films--1.xml")]
    public async Task A_sitemap_page_that_does_not_exist_is_a_404(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(path)).StatusCode);

    [Fact]
    public async Task Sitemaps_and_robots_are_cacheable_and_revalidate_with_an_etag()
    {
        _options.SitemapCache = TimeSpan.FromMinutes(30);

        foreach (var path in new[] { "/sitemap.xml", "/sitemap-pages.xml", "/sitemap-films-1.xml", "/sitemap-series-1.xml", "/robots.txt" })
        {
            var response = await _client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("public, max-age=1800", response.Headers.CacheControl!.ToString());
            var etag = response.Headers.ETag!.Tag;

            var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
            Assert.Equal(HttpStatusCode.NotModified, (await _client.SendAsync(request)).StatusCode);
        }
    }
}
