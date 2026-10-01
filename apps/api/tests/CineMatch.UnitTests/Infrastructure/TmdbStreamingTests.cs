using System.Net;
using System.Text;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Infrastructure.Artwork;
using CineMatch.Infrastructure.Providers.Tmdb;
using Microsoft.Extensions.Options;

namespace CineMatch.UnitTests.Infrastructure;

public sealed class TmdbStreamingTests
{
    private const string WatchProviders = """
    {
      "id": 157336,
      "results": {
        "TR": {
          "link": "https://www.themoviedb.org/movie/157336-interstellar/watch?locale=TR",
          "flatrate": [
            { "logo_path": "/disney.jpg", "provider_id": 337, "provider_name": "Disney Plus", "display_priority": 5 },
            { "logo_path": "/netflix.jpg", "provider_id": 8, "provider_name": "Netflix", "display_priority": 1 },
            { "logo_path": "/netflix.jpg", "provider_id": 8, "provider_name": "Netflix", "display_priority": 1 }
          ],
          "free": [ { "logo_path": "/tabii.jpg", "provider_id": 1, "provider_name": "tabii", "display_priority": 2 } ],
          "ads": [ { "logo_path": "/youtube.jpg", "provider_id": 192, "provider_name": "YouTube", "display_priority": 9 } ],
          "rent": [ { "logo_path": "/apple.jpg", "provider_id": 2, "provider_name": "Apple TV", "display_priority": 3 },
                    { "logo_path": null, "provider_id": 3, "provider_name": "Google Play Filmler", "display_priority": 4 } ],
          "buy": [ { "logo_path": "/apple.jpg", "provider_id": 2, "provider_name": "Apple TV", "display_priority": 3 } ]
        },
        "US": { "link": "https://www.themoviedb.org/movie/157336-interstellar/watch?locale=US", "flatrate": [ { "logo_path": "/hulu.jpg", "provider_id": 15, "provider_name": "Hulu", "display_priority": 1 } ] }
      }
    }
    """;

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond, TimeSpan? delay = null) : HttpMessageHandler
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public List<string> Paths { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            lock (Paths) Paths.Add(request.RequestUri!.PathAndQuery);
            if (delay is { } d) await Task.Delay(d, CancellationToken.None);
            return respond(request);
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.themoviedb.org/3/") };
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static TmdbStreamingProvider Provider(HttpMessageHandler handler, TimeProvider? clock = null, TmdbOptions? options = null) =>
        new(new StubFactory(handler), Options.Create(options ?? new TmdbOptions { ReadAccessToken = "t" }),
            new ArtworkUrlResolver(Options.Create(new ArtworkOptions())), clock ?? TimeProvider.System);

    private static readonly ExternalMediaRef[] Movie = [new("imdb", "tt0816692"), new("tmdb", "movie:157336")];

    [Fact]
    public async Task Offers_are_grouped_by_how_you_get_them_with_names_logos_and_no_invented_links()
    {
        var handler = new StubHandler(_ => Json(WatchProviders));

        var result = await Provider(handler).GetAvailabilityAsync(Movie, "TR", CancellationToken.None);

        Assert.Equal(
            [
                (StreamingOfferType.Subscription, "Netflix"), (StreamingOfferType.Subscription, "Disney Plus"),
                (StreamingOfferType.Free, "tabii"), (StreamingOfferType.Ads, "YouTube"),
                (StreamingOfferType.Rent, "Apple TV"), (StreamingOfferType.Rent, "Google Play Filmler"),
                (StreamingOfferType.Buy, "Apple TV"),
            ],
            result.Offers.Select(o => (o.Type, o.Service))); // type order, then TMDB's display priority; the duplicate Netflix row is gone
        Assert.All(result.Offers, o => Assert.Equal("TR", o.CountryCode));
        Assert.All(result.Offers, o => Assert.Null(o.Url)); // TMDB gives no per-service link, so none is made up
        Assert.Equal("https://image.tmdb.org/t/p/w92/netflix.jpg", result.Offers[0].LogoUrl);
        Assert.Null(result.Offers.Single(o => o.Service == "Google Play Filmler").LogoUrl);
        Assert.Equal("https://www.themoviedb.org/movie/157336-interstellar/watch?locale=TR", result.InfoUrl);
        Assert.Equal(["/3/movie/157336/watch/providers"], handler.Paths); // no credentials or query data in the URL
    }

    [Fact]
    public async Task Only_the_requested_country_is_used_and_series_use_the_tv_endpoint()
    {
        var handler = new StubHandler(_ => Json(WatchProviders));
        var provider = Provider(handler);

        var us = await provider.GetAvailabilityAsync(Movie, "us", CancellationToken.None);
        Assert.Equal(["Hulu"], us.Offers.Select(o => o.Service));
        Assert.Empty((await provider.GetAvailabilityAsync(Movie, "DE", CancellationToken.None)).Offers);

        await provider.GetAvailabilityAsync([new("tmdb", "tv:106379")], "TR", CancellationToken.None);
        Assert.Contains("/3/tv/106379/watch/providers", handler.Paths);
    }

    [Fact]
    public async Task A_title_without_offers_or_unknown_to_tmdb_is_an_empty_answer_not_an_error()
    {
        Assert.Empty((await Provider(new StubHandler(_ => Json("""{ "id": 1, "results": {} }"""))).GetAvailabilityAsync(Movie, "TR", CancellationToken.None)).Offers);
        Assert.Empty((await Provider(new StubHandler(_ => Json("{}", HttpStatusCode.NotFound))).GetAvailabilityAsync(Movie, "TR", CancellationToken.None)).Offers);

        var none = new StubHandler(_ => Json(WatchProviders));
        var result = await Provider(none).GetAvailabilityAsync([new("imdb", "tt1")], "TR", CancellationToken.None);
        Assert.Empty(result.Offers);
        Assert.Equal(0, none.Count); // nothing to ask TMDB about
    }

    [Theory]
    [InlineData("https://www.themoviedb.org/movie/1/watch?locale=TR", true)]
    [InlineData("https://www.justwatch.com/tr/film/x", true)]
    [InlineData("http://www.themoviedb.org/movie/1/watch", false)]
    [InlineData("https://evil.example.com/themoviedb.org", false)]
    [InlineData("https://themoviedb.org.evil.com/x", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    public async Task The_info_link_is_kept_only_when_it_is_a_plain_https_link_to_the_data_source(string link, bool kept)
    {
        var body = $$"""{ "id": 1, "results": { "TR": { "link": {{System.Text.Json.JsonSerializer.Serialize(link)}}, "flatrate": [ { "provider_id": 8, "provider_name": "Netflix" } ] } } }""";

        var result = await Provider(new StubHandler(_ => Json(body))).GetAvailabilityAsync(Movie, "TR", CancellationToken.None);

        Assert.Equal(kept ? link : null, result.InfoUrl);
        Assert.Single(result.Offers); // an unusable link never hides the offers themselves
    }

    [Fact]
    public async Task Answers_are_cached_per_title_and_country_until_the_ttl_ends()
    {
        var clock = new FakeClock();
        var handler = new StubHandler(_ => Json(WatchProviders));
        var provider = Provider(handler, clock, new TmdbOptions { WatchProvidersCacheTtl = TimeSpan.FromHours(6) });

        await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);
        await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);
        Assert.Equal(1, handler.Count);

        await provider.GetAvailabilityAsync(Movie, "US", CancellationToken.None); // another country is another entry
        await provider.GetAvailabilityAsync([new("tmdb", "movie:1")], "TR", CancellationToken.None); // so is another title
        Assert.Equal(3, handler.Count);

        clock.Advance(TimeSpan.FromHours(5));
        await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);
        Assert.Equal(3, handler.Count);

        clock.Advance(TimeSpan.FromHours(1.1));
        await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);
        Assert.Equal(4, handler.Count);
    }

    [Fact]
    public async Task An_empty_answer_is_cached_too()
    {
        var handler = new StubHandler(_ => Json("""{ "id": 1, "results": {} }"""));
        var provider = Provider(handler, new FakeClock());

        await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);
        await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);

        Assert.Equal(1, handler.Count);
    }

    [Fact]
    public async Task A_failure_throws_is_remembered_briefly_and_never_cached_as_an_answer()
    {
        var clock = new FakeClock();
        var failing = true;
        var handler = new StubHandler(_ => failing ? Json("{}", HttpStatusCode.ServiceUnavailable) : Json(WatchProviders));
        var provider = Provider(handler, clock, new TmdbOptions { WatchProvidersFailureTtl = TimeSpan.FromSeconds(30) });

        await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None));
        Assert.Equal(1, handler.Count); // an outage is not hammered by every page view

        failing = false;
        clock.Advance(TimeSpan.FromSeconds(31));
        var recovered = await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);
        Assert.Equal(2, handler.Count);
        Assert.NotEmpty(recovered.Offers);
    }

    [Fact]
    public async Task Rejected_credentials_surface_as_a_fatal_provider_error()
    {
        var provider = Provider(new StubHandler(_ => Json("{}", HttpStatusCode.Unauthorized)));

        var error = await Assert.ThrowsAsync<CatalogProviderException>(() => provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None));

        Assert.True(error.IsFatal);
    }

    [Fact]
    public async Task Concurrent_requests_for_one_title_share_a_single_tmdb_call()
    {
        var handler = new StubHandler(_ => Json(WatchProviders), delay: TimeSpan.FromMilliseconds(150));
        var provider = Provider(handler);

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None)));

        Assert.Equal(1, handler.Count);
        Assert.All(results, r => Assert.Equal(7, r.Offers.Count));
    }

    [Fact]
    public async Task A_caller_that_gives_up_stops_waiting_but_the_load_still_fills_the_cache()
    {
        var handler = new StubHandler(_ => Json(WatchProviders), delay: TimeSpan.FromMilliseconds(200));
        var provider = Provider(handler);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetAvailabilityAsync(Movie, "TR", cts.Token));
        var later = await provider.GetAvailabilityAsync(Movie, "TR", CancellationToken.None);

        Assert.Equal(1, handler.Count);
        Assert.Equal(7, later.Offers.Count);
    }
}

public sealed class TtlCacheTests
{
    [Fact]
    public async Task The_cache_is_bounded_and_drops_expired_entries_first()
    {
        var clock = new FakeTime();
        var cache = new TtlCache<int>(clock, capacity: 3);
        var ttl = TimeSpan.FromMinutes(10);
        for (var i = 0; i < 3; i++) await cache.GetAsync($"k{i}", () => Task.FromResult(i), ttl, ttl, CancellationToken.None);
        Assert.Equal(3, cache.Count);

        clock.Advance(TimeSpan.FromMinutes(11));
        await cache.GetAsync("k3", () => Task.FromResult(3), ttl, ttl, CancellationToken.None);
        Assert.Equal(1, cache.Count); // the three expired entries made room

        for (var i = 4; i < 8; i++) await cache.GetAsync($"k{i}", () => Task.FromResult(i), ttl, ttl, CancellationToken.None);
        Assert.True(cache.Count <= 3);
    }

    private sealed class FakeTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
