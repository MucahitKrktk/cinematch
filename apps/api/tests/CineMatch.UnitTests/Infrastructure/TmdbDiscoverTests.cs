using System.Net;
using System.Text;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using CineMatch.Infrastructure.Providers.Tmdb;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CineMatch.UnitTests.Infrastructure;

public sealed class TmdbDiscoverTests
{
    private sealed class FakeClock(int year) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(year, 6, 1, 0, 0, 0, TimeSpan.Zero);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.themoviedb.org/3/") };
    }

    private static TmdbMetadataProvider Provider(HttpMessageHandler handler, TmdbOptions? options = null, int year = 2026) =>
        new(new StubFactory(handler), Options.Create(options ?? new TmdbOptions { ReadAccessToken = "t" }), NullLogger<TmdbMetadataProvider>.Instance, new FakeClock(year));

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    // ---- slices -------------------------------------------------------------------------------------

    [Fact]
    public void Slices_cover_every_year_newest_first_then_the_original_languages()
    {
        var slices = TmdbDiscover.Slices(new TmdbDiscoverOptions(), 2026);

        var movies = slices.Where(s => s.Name.StartsWith("discover-movie;year=")).ToList();
        var series = slices.Where(s => s.Name.StartsWith("discover-tv;year=")).ToList();
        var languages = slices.Where(s => s.Name.Contains(";lang=")).ToList();

        Assert.Equal(2026 - 1930 + 1, movies.Count);
        Assert.Equal(2026 - 1950 + 1, series.Count);
        Assert.Equal(12 * 2, languages.Count);
        Assert.Equal(movies.Count + series.Count + languages.Count, slices.Count);
        Assert.StartsWith("discover-movie;year=2026;", slices[0].Name); // the most relevant titles first: an interrupted run keeps them
        Assert.Equal(Enumerable.Range(1930, 97).Reverse().Select(y => $"year={y}"), movies.Select(m => m.Name.Split(';')[1]));
        Assert.Equal(slices.Count, slices.Select(s => s.Name).Distinct().Count()); // no slice twice
        Assert.All(slices, s => Assert.True(TmdbDiscover.TryParse(s.Name, out _), s.Name)); // every generated name is one the provider can read back
        Assert.All(slices, s => Assert.InRange(s.MaxPages, 1, 500));
    }

    [Fact]
    public void Quality_bars_are_in_every_slice_films_are_features_series_exclude_talk_and_news_and_turkish_has_a_lower_bar()
    {
        var slices = TmdbDiscover.Slices(new TmdbDiscoverOptions(), 2026);

        Assert.All(slices.Where(s => s.Name.StartsWith("discover-movie;year=")), s =>
        {
            Assert.Contains(";minVotes=150;", s.Name);
            Assert.Contains(";runtimeMin=40;", s.Name);
        });
        Assert.All(slices.Where(s => s.Name.StartsWith("discover-tv;year=")), s =>
        {
            Assert.Contains(";minVotes=40;", s.Name);
            Assert.Contains("withoutGenres=10763,10764,10767", s.Name); // news, reality, talk: the same exclusion the mapper applies
        });
        Assert.Contains(slices, s => s.Name.StartsWith("discover-movie;lang=tr;minVotes=10;"));
        Assert.Contains(slices, s => s.Name.StartsWith("discover-tv;lang=tr;minVotes=5;"));
        Assert.Contains(slices, s => s.Name.StartsWith("discover-movie;lang=ko;minVotes=60;"));
    }

    [Fact]
    public void Slices_follow_the_configuration()
    {
        var options = new TmdbDiscoverOptions
        {
            MovieFirstYear = 2020, TvFirstYear = 2024, MovieMinVotes = 500, TvMinVotes = 100, MaxPagesPerSlice = 7,
            Languages = [new TmdbDiscoverLanguage { Code = "TR", MovieMinVotes = 3, TvMinVotes = 2, MaxPages = 9 }, new TmdbDiscoverLanguage { Code = "bad" }],
        };

        var slices = TmdbDiscover.Slices(options, 2025);

        Assert.Equal(6 + 2 + 2, slices.Count); // 2025..2020 films, 2025..2024 series, tr film + tv; the invalid code is ignored
        Assert.All(slices.Take(8), s => Assert.Equal(7, s.MaxPages));
        Assert.Equal(["discover-movie;lang=tr;minVotes=3;runtimeMin=40;sort=vote_count.desc", "discover-tv;lang=tr;minVotes=2;withoutGenres=10763,10764,10767;sort=vote_count.desc"], slices.TakeLast(2).Select(s => s.Name));
        Assert.All(slices.TakeLast(2), s => Assert.Equal(9, s.MaxPages));
    }

    // ---- names → TMDB queries -----------------------------------------------------------------------

    [Fact]
    public void A_pool_name_becomes_exactly_its_tmdb_filters()
    {
        Assert.True(TmdbDiscover.TryParse("discover-movie;year=2015;minVotes=150;runtimeMin=40;sort=vote_count.desc", out var movie));
        Assert.Equal(MediaType.Movie, movie.Type);
        Assert.Equal("&primary_release_year=2015&vote_count.gte=150&with_runtime.gte=40&sort_by=vote_count.desc", TmdbDiscover.QueryString(movie));

        Assert.True(TmdbDiscover.TryParse("discover-tv;year=2019;minVotes=40;withoutGenres=10763,10764,10767;sort=vote_count.desc", out var tv));
        Assert.Equal(MediaType.TvShow, tv.Type);
        Assert.Equal("&first_air_date_year=2019&vote_count.gte=40&without_genres=10763%2C10764%2C10767&sort_by=vote_count.desc", TmdbDiscover.QueryString(tv));

        Assert.True(TmdbDiscover.TryParse("discover-movie;lang=ko;minVotes=60;sort=popularity.desc", out var korean));
        Assert.Equal("&with_original_language=ko&vote_count.gte=60&sort_by=popularity.desc", TmdbDiscover.QueryString(korean));
    }

    [Theory]
    [InlineData("discover-movie;year=2015&api_key=stolen")] // nothing can smuggle another parameter into the URL
    [InlineData("discover-movie;year=2015;year=2016")] // a key twice
    [InlineData("discover-movie;api_key=abc")] // unknown key
    [InlineData("discover-movie;sort=random")]
    [InlineData("discover-movie;year=1500")]
    [InlineData("discover-movie;year=20x5")]
    [InlineData("discover-movie;lang=TUR")]
    [InlineData("discover-movie;lang=T1")]
    [InlineData("discover-movie;minVotes=-1")]
    [InlineData("discover-movie;minVotes=99999999999")]
    [InlineData("discover-movie;withoutGenres=1,a")]
    [InlineData("discover-movie;year")]
    [InlineData("discover-people;year=2015")]
    [InlineData("movie-popular;year=2015")]
    [InlineData("")]
    public void Anything_that_is_not_a_plain_whitelisted_slice_is_rejected(string name) => Assert.False(TmdbDiscover.TryParse(name, out _));

    // ---- the provider ------------------------------------------------------------------------------

    [Fact]
    public void The_classic_lists_stay_first_and_unchanged_and_discover_can_be_switched_off()
    {
        var handler = new StubHandler(_ => Json("{}"));

        var all = Provider(handler).DiscoveryPools;
        var classic = Provider(handler, new TmdbOptions { ReadAccessToken = "t", Discover = new TmdbDiscoverOptions { Enabled = false } }).DiscoveryPools;

        Assert.Equal(TmdbOptions.DefaultPools.Select(p => (p.Name, p.Pages)), classic.Select(p => (p.Name, p.MaxPages)));
        Assert.Equal(classic.Select(p => (p.Name, p.MaxPages)), all.Take(classic.Count).Select(p => (p.Name, p.MaxPages)));
        Assert.Equal(7, classic.Count);
        Assert.Equal(7 + 97 + 77 + 24, all.Count);
        Assert.Equal(all.Count, all.Select(p => p.Name).Distinct().Count());
    }

    [Fact]
    public void The_current_year_comes_from_the_clock_so_the_newest_titles_are_never_missed()
    {
        var handler = new StubHandler(_ => Json("{}"));
        Assert.Contains(Provider(handler, year: 2031).DiscoveryPools, p => p.Name.StartsWith("discover-movie;year=2031;"));
        Assert.DoesNotContain(Provider(handler, year: 2026).DiscoveryPools, p => p.Name.StartsWith("discover-movie;year=2031;"));
    }

    private const string DiscoverPage = """
    {
      "page": 1, "total_pages": 38, "total_results": 750,
      "results": [
        { "id": 1, "title": "Güzel Film", "original_title": "Good Film", "release_date": "2015-05-01", "genre_ids": [18], "original_language": "en", "poster_path": "/a.jpg", "backdrop_path": "/a2.jpg", "popularity": 20, "vote_average": 7.5, "vote_count": 900, "adult": false },
        { "id": 2, "title": "Sadece Arka Plan", "original_title": "Backdrop Only", "release_date": "2015-06-01", "genre_ids": [18], "original_language": "en", "poster_path": null, "backdrop_path": "/b2.jpg", "popularity": 5, "vote_average": 6.0, "vote_count": 300, "adult": false },
        { "id": 3, "title": "Tarihsiz", "original_title": "Undated", "release_date": "", "genre_ids": [18], "original_language": "en", "poster_path": "/c.jpg", "backdrop_path": "/c2.jpg", "popularity": 5, "vote_average": 6.0, "vote_count": 300, "adult": false },
        { "id": 4, "title": "Görselsiz", "original_title": "No Art", "release_date": "2015-07-01", "genre_ids": [18], "original_language": "en", "poster_path": null, "backdrop_path": null, "popularity": 5, "vote_average": 6.0, "vote_count": 300, "adult": false },
        { "id": 5, "title": "Yetişkin", "original_title": "Adult", "release_date": "2015-08-01", "genre_ids": [18], "original_language": "en", "poster_path": "/e.jpg", "backdrop_path": "/e2.jpg", "popularity": 5, "vote_average": 6.0, "vote_count": 300, "adult": true },
        { "id": 6, "title": "", "original_title": "", "release_date": "2015-09-01", "genre_ids": [18], "original_language": "xx", "poster_path": "/f.jpg", "backdrop_path": "/f2.jpg", "popularity": 5, "vote_average": 6.0, "vote_count": 300, "adult": false }
      ]
    }
    """;

    [Fact]
    public async Task A_discover_page_asks_tmdb_for_the_slice_and_keeps_only_titles_that_meet_the_bar()
    {
        var handler = new StubHandler(_ => Json(DiscoverPage));
        var provider = Provider(handler);
        var pool = new CatalogPool("discover-movie;year=2015;minVotes=150;runtimeMin=40;sort=vote_count.desc", 60);

        var page = await provider.GetPageAsync(pool, 3, CancellationToken.None);

        var url = handler.Requests.Single();
        Assert.Equal("/3/discover/movie", url.AbsolutePath);
        Assert.Contains("page=3", url.Query);
        Assert.Contains("include_adult=false", url.Query);
        Assert.Contains("primary_release_year=2015", url.Query);
        Assert.Contains("vote_count.gte=150", url.Query);
        Assert.Contains("with_runtime.gte=40", url.Query);
        Assert.Contains("sort_by=vote_count.desc", url.Query);
        Assert.DoesNotContain("region=", url.Query); // would re-interpret the date filter per country
        Assert.DoesNotContain("api_key", url.Query); // credentials are added by the HTTP pipeline, never by the pool

        Assert.Equal(["movie:1"], page.Items.Select(i => i.ExternalId)); // poster + date required; no poster / undated / no art / adult / untitled are left out
        Assert.Equal(5, page.Skipped);
        Assert.Equal(38, page.TotalPages);
        Assert.All(page.Items, i => Assert.False(i.IsComplete)); // list data only: no heavy detail fetch during discovery
        Assert.Equal(new DateOnly(2015, 5, 1), page.Items[0].Metadata.ReleaseDate);
    }

    [Fact]
    public async Task Series_slices_use_the_tv_endpoint_and_the_classic_lists_keep_their_looser_artwork_rule()
    {
        var handler = new StubHandler(_ => Json(DiscoverPage.Replace("\"title\"", "\"name\"").Replace("\"original_title\"", "\"original_name\"").Replace("release_date", "first_air_date")));
        var provider = Provider(handler);

        var tv = await provider.GetPageAsync(new CatalogPool("discover-tv;year=2019;minVotes=40;withoutGenres=10763,10764,10767;sort=vote_count.desc", 60), 1, CancellationToken.None);

        Assert.Equal("/3/discover/tv", handler.Requests[0].AbsolutePath);
        Assert.Contains("first_air_date_year=2019", handler.Requests[0].Query);
        Assert.Contains("without_genres=10763%2C10764%2C10767", handler.Requests[0].Query);
        Assert.Equal(["tv:1"], tv.Items.Select(i => i.ExternalId));

        // A classic list still takes a title that has only a backdrop (behaviour of the existing pools is unchanged), and still sends region.
        var classicHandler = new StubHandler(_ => Json(DiscoverPage));
        var classic = await Provider(classicHandler).GetPageAsync(new CatalogPool("movie-popular", 1), 1, CancellationToken.None);
        Assert.Contains("movie:2", classic.Items.Select(i => i.ExternalId));
        Assert.Contains("movie:3", classic.Items.Select(i => i.ExternalId));
        Assert.Contains("region=TR", classicHandler.Requests.Single().Query);
        Assert.Equal("/3/movie/popular", classicHandler.Requests.Single().AbsolutePath);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("discover-movie;api_key=abc")]
    public async Task An_unknown_or_malformed_pool_is_a_fatal_provider_error_and_never_reaches_tmdb(string name)
    {
        var handler = new StubHandler(_ => Json("{}"));

        var error = await Assert.ThrowsAsync<CatalogProviderException>(() => Provider(handler).GetPageAsync(new CatalogPool(name, 1), 1, CancellationToken.None));

        Assert.True(error.IsFatal);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void The_slices_reach_the_catalog_size_target_with_a_bounded_request_budget()
    {
        var slices = TmdbDiscover.Slices(new TmdbDiscoverOptions(), 2026);

        // Upper bound of requests in one run (every slice at its cap) — the real number is far lower because slices end where TMDB's results do.
        var worstCase = slices.Sum(s => s.MaxPages) + TmdbOptions.DefaultPools.Sum(p => p.Pages);
        Assert.InRange(slices.Count, 150, 250);
        Assert.True(worstCase < 15_000, $"{worstCase} requests at worst");
    }
}
