using System.Net;
using System.Text;
using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Domain.Catalog;
using CineMatch.Infrastructure.Artwork;
using CineMatch.Infrastructure.Catalog;
using CineMatch.Infrastructure.Providers.Tmdb;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CineMatch.UnitTests.Infrastructure;

public sealed class TmdbTests
{
    private static readonly TmdbOptions Settings = new() { ReadAccessToken = "test-token", MaxRetries = 3, RequestsPerSecond = 1000 };

    /// <summary>Routes requests to canned responses and records what was sent.</summary>
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.themoviedb.org/3/") };
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static TmdbMetadataProvider Provider(HttpMessageHandler handler) =>
        new(new StubFactory(handler), Options.Create(Settings), NullLogger<TmdbMetadataProvider>.Instance);

    [Fact]
    public async Task Trend_pools_cover_day_and_week_for_all_movies_and_series_and_read_the_trending_endpoints()
    {
        var handler = new StubHandler(_ => Json(TmdbFixtures.TrendingPage));
        var provider = Provider(handler);

        Assert.Equal(6, provider.TrendPools.Count);
        Assert.Equal(6, provider.TrendPools.Select(t => (t.Window, t.Scope)).Distinct().Count());
        foreach (var trend in provider.TrendPools) await provider.GetPageAsync(trend.Pool, 1, CancellationToken.None);

        Assert.Equal(
            ["trending/all/day", "trending/movie/day", "trending/tv/day", "trending/all/week", "trending/movie/week", "trending/tv/week"],
            handler.Requests.Select(r => r.RequestUri!.AbsolutePath.Replace("/3/", "")));
        Assert.Empty(new TmdbMetadataProvider(new StubFactory(handler), Options.Create(new TmdbOptions { ApiKey = "k", TrendPages = 0 }),
            NullLogger<TmdbMetadataProvider>.Instance).TrendPools);
    }

    [Fact]
    public async Task Discovery_page_maps_movies_and_tv_and_skips_unusable_items()
    {
        var handler = new StubHandler(_ => Json(TmdbFixtures.TrendingPage));

        var page = await Provider(handler).GetPageAsync(new CatalogPool("trending-all-week", 3), 1, CancellationToken.None);

        Assert.Equal(500, page.TotalPages); // TMDB caps paging at 500
        Assert.Equal(4, page.Skipped); // person, adult, no artwork, talk show
        Assert.Equal(["movie:157336", "movie:496243", "tv:106379"], page.Items.Select(i => i.ExternalId));
        Assert.Contains("trending/all/week?language=tr-TR&region=TR&include_adult=false&page=1", handler.Requests[0].RequestUri!.ToString());

        var interstellar = page.Items[0];
        Assert.False(interstellar.IsComplete);
        Assert.Equal("Interstellar", interstellar.Metadata.Title); // Latin-script original wins
        Assert.Equal("Yıldızlararası", interstellar.Metadata.LocalizedTitle);
        Assert.Equal(new DateOnly(2014, 11, 5), interstellar.Metadata.ReleaseDate);
        Assert.Equal("/gEU2Q.jpg", interstellar.Metadata.PosterPath);
        Assert.Equal(["adventure", "drama", "science-fiction"], interstellar.Genres.Select(g => g.Slug));
        Assert.Equal(8.42m, Assert.Single(interstellar.Ratings).Value);

        Assert.Equal("Parazit", page.Items[1].Metadata.Title); // non-Latin original → localized
        Assert.Null(page.Items[1].Metadata.Overview);

        var fallout = page.Items[2];
        Assert.Equal(MediaType.TvShow, fallout.Metadata.Type);
        Assert.Equal(["action", "adventure", "science-fiction", "fantasy", "drama"], fallout.Genres.Select(g => g.Slug));
        Assert.Empty(fallout.Ratings); // 5 votes is below the threshold
        Assert.Equal(["US"], fallout.Metadata.OriginCountries);
    }

    [Fact]
    public async Task Movie_details_are_complete_with_credits_cross_reference_and_fallback_overview()
    {
        var handler = new StubHandler(r => Json(r.RequestUri!.Query.Contains("language=en-US") ? TmdbFixtures.MovieDetailsEnglish : TmdbFixtures.MovieDetails));

        var details = await Provider(handler).GetDetailsAsync("movie:157336", CancellationToken.None);

        Assert.NotNull(details);
        Assert.True(details.IsComplete);
        Assert.Contains("append_to_response=credits,external_ids,recommendations", handler.Requests[0].RequestUri!.Query);
        Assert.Equal(169, details.Metadata.RuntimeMinutes);
        Assert.Equal("Zamanın ötesinde bir yolculuk.", details.Metadata.Tagline);
        Assert.Equal("The adventures of a group of explorers…", details.Metadata.Overview);
        Assert.Equal(["US", "GB"], details.Metadata.OriginCountries);
        Assert.Equal("Released", details.Metadata.Status);
        Assert.Equal(new ExternalMediaRef("imdb", "tt0816692"), Assert.Single(details.CrossReferences));
        Assert.Equal(
            ["Director:Christopher Nolan", "Writer:Christopher Nolan", "Writer:Jonathan Nolan", "Cast:Matthew McConaughey", "Cast:Anne Hathaway"],
            details.Credits.Select(c => $"{c.Role}:{c.Person.Name}"));
    }

    [Fact]
    public async Task Details_carry_what_people_who_liked_the_title_also_liked()
    {
        const string body = """{"id":1,"name":"Ezel","original_name":"Ezel","original_language":"tr","overview":"Özet.","recommendations":{"results":[{"id":7,"media_type":"tv"},{"id":8,"media_type":"movie"},{"id":7,"media_type":"tv"},{"id":9}]}}""";

        var details = await Provider(new StubHandler(_ => Json(body))).GetDetailsAsync("tv:1", CancellationToken.None);

        Assert.Equal(["tv:7", "movie:8", "tv:9"], details!.SimilarExternalIds);
    }

    [Fact]
    public async Task Untranslated_non_latin_titles_fall_back_to_the_english_name()
    {
        const string japanese = """{"id":1,"name":"モブサイコ100","original_name":"モブサイコ100","original_language":"ja","overview":"Özet.","first_air_date":"2016-07-12"}""";
        const string english = """{"id":1,"name":"Mob Psycho 100","original_name":"モブサイコ100","original_language":"ja","overview":"Overview."}""";
        var handler = new StubHandler(r => Json(r.RequestUri!.Query.Contains("language=en-US") ? english : japanese));

        var details = await Provider(handler).GetDetailsAsync("tv:1", CancellationToken.None);

        Assert.Equal("Mob Psycho 100", details!.Metadata.Title);
        Assert.Equal("モブサイコ100", details.Metadata.OriginalTitle);
        Assert.Equal("Özet.", details.Metadata.Overview); // the Turkish overview is kept; only the unreadable name is replaced
        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [InlineData("Kuruluş: Osman", true)]
    [InlineData("Shōgun", true)]
    [InlineData("乱戏", false)]
    [InlineData("기생충", false)]
    [InlineData("Брат 2", false)]
    public void Latin_script_detection_accepts_extended_latin_only(string title, bool expected) =>
        Assert.Equal(expected, TmdbMapper.IsLatinScript(title));

    [Fact]
    public async Task Tv_details_use_episode_runtime_and_creators()
    {
        var details = await Provider(new StubHandler(_ => Json(TmdbFixtures.TvDetails))).GetDetailsAsync("tv:106379", CancellationToken.None);

        Assert.Equal(MediaType.TvShow, details!.Metadata.Type);
        Assert.Equal(61, details.Metadata.RuntimeMinutes);
        Assert.Equal("Graham Wagner", Assert.Single(details.Credits, c => c.Role == CreditRole.Creator).Person.Name);
        Assert.Equal("tt12637874", Assert.Single(details.CrossReferences).ExternalId);
    }

    [Fact]
    public async Task Missing_titles_return_null_and_bad_credentials_are_fatal()
    {
        Assert.Null(await Provider(new StubHandler(_ => Json("{}", HttpStatusCode.NotFound))).GetDetailsAsync("movie:1", CancellationToken.None));
        Assert.Null(await Provider(new StubHandler(_ => Json("{}"))).GetDetailsAsync("not-an-id", CancellationToken.None));

        var error = await Assert.ThrowsAsync<CatalogProviderException>(() =>
            Provider(new StubHandler(_ => Json("{}", HttpStatusCode.Unauthorized))).GetPageAsync(new CatalogPool("movie-popular", 1), 1, CancellationToken.None));
        Assert.True(error.IsFatal);
        Assert.DoesNotContain("test-token", error.Message);
    }

    private static (HttpMessageInvoker Invoker, StubHandler Stub, List<TimeSpan> Delays) Resilient(params HttpResponseMessage[] responses)
    {
        var queue = new Queue<HttpResponseMessage>(responses);
        var stub = new StubHandler(_ => queue.Count > 1 ? queue.Dequeue() : queue.Peek());
        var delays = new List<TimeSpan>();
        var handler = new TmdbResilienceHandler(
            new TmdbRateLimiter(Options.Create(Settings)), Options.Create(Settings), NullLogger<TmdbResilienceHandler>.Instance,
            (delay, _) => { delays.Add(delay); return Task.CompletedTask; })
        { InnerHandler = stub };
        return (new HttpMessageInvoker(handler), stub, delays);
    }

    [Fact]
    public async Task Resilience_honours_retry_after_on_429()
    {
        var throttled = Json("{}", HttpStatusCode.TooManyRequests);
        throttled.Headers.RetryAfter = new(TimeSpan.FromSeconds(2));
        var (invoker, stub, delays) = Resilient(throttled, Json("{}"));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://x/movie/1"), CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, stub.Requests.Count);
        Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(delays));
    }

    [Fact]
    public async Task Resilience_retries_server_errors_a_bounded_number_of_times_with_backoff()
    {
        var (invoker, stub, delays) = Resilient(Json("{}", HttpStatusCode.ServiceUnavailable));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://x/movie/1"), CancellationToken.None);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1 + Settings.MaxRetries, stub.Requests.Count);
        Assert.Equal(Settings.MaxRetries, delays.Count);
        Assert.True(delays[1] > delays[0] && delays.All(d => d <= TimeSpan.FromSeconds(8.3)));
    }

    private sealed class ThrowingHandler(Func<Exception> fault) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            throw fault();
        }
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    public async Task Resilience_retries_network_failures_and_timeouts_a_bounded_number_of_times(string kind)
    {
        var stub = new ThrowingHandler(() => kind == "network" ? new HttpRequestException("connection reset") : new TaskCanceledException("timeout"));
        var delays = new List<TimeSpan>();
        var handler = new TmdbResilienceHandler(
            new TmdbRateLimiter(Options.Create(Settings)), Options.Create(Settings), NullLogger<TmdbResilienceHandler>.Instance,
            (delay, _) => { delays.Add(delay); return Task.CompletedTask; })
        { InnerHandler = stub };

        await Assert.ThrowsAnyAsync<Exception>(() => new HttpMessageInvoker(handler).SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://x/movie/1"), CancellationToken.None));

        Assert.Equal(1 + Settings.MaxRetries, stub.Calls);
        Assert.Equal(Settings.MaxRetries, delays.Count);
    }

    [Theory]
    [InlineData("<html>502 Bad Gateway</html>")]
    [InlineData("{\"results\": \"not-a-list\"}")]
    public async Task Malformed_provider_responses_fail_the_unit_without_being_fatal(string body)
    {
        var provider = Provider(new StubHandler(_ => Json(body)));

        var error = await Record.ExceptionAsync(() => provider.GetPageAsync(new CatalogPool("movie-popular", 1), 1, CancellationToken.None));

        Assert.NotNull(error); // the sync records a unit failure and continues (CatalogSyncService isolates non-fatal errors)
        Assert.False(error is CatalogProviderException { IsFatal: true });
    }

    [Fact]
    public async Task Resilience_does_not_retry_client_errors()
    {
        var (invoker, stub, delays) = Resilient(Json("{}", HttpStatusCode.BadRequest));

        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://x/movie/1"), CancellationToken.None);

        Assert.Single(stub.Requests);
        Assert.Empty(delays);
    }

    [Fact]
    public async Task Authentication_prefers_bearer_and_falls_back_to_api_key()
    {
        async Task<HttpRequestMessage> Send(TmdbOptions options)
        {
            var stub = new StubHandler(_ => Json("{}"));
            var invoker = new HttpMessageInvoker(new TmdbAuthenticationHandler(Options.Create(options)) { InnerHandler = stub });
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://x/movie/1?language=tr-TR"), CancellationToken.None);
            return stub.Requests.Single();
        }

        var bearer = await Send(new TmdbOptions { ReadAccessToken = "token", ApiKey = "key" });
        Assert.Equal("Bearer token", bearer.Headers.Authorization!.ToString());
        Assert.DoesNotContain("api_key", bearer.RequestUri!.Query);

        var apiKey = await Send(new TmdbOptions { ApiKey = "key" });
        Assert.Null(apiKey.Headers.Authorization);
        Assert.EndsWith("?language=tr-TR&api_key=key", apiKey.RequestUri!.ToString());
    }

    [Theory]
    [InlineData(true, false, CatalogProviderKind.Tmdb)]
    [InlineData(true, true, CatalogProviderKind.Tmdb)]
    [InlineData(false, true, CatalogProviderKind.Development)]
    [InlineData(false, false, CatalogProviderKind.None)]
    public void Provider_selection_falls_back_only_when_allowed(bool tmdbConfigured, bool allowDevelopment, CatalogProviderKind expected) =>
        Assert.Equal(expected, CatalogProviderSelection.Select(tmdbConfigured, allowDevelopment).Kind);

    [Fact]
    public void Artwork_urls_are_built_centrally_and_absolute_urls_pass_through()
    {
        IArtworkUrlResolver resolver = new ArtworkUrlResolver(Options.Create(new ArtworkOptions()));

        Assert.Equal("https://image.tmdb.org/t/p/w342/p.jpg", resolver.Poster("/p.jpg", ArtworkSize.Small));
        Assert.Equal("https://image.tmdb.org/t/p/w1280/b.jpg", resolver.Backdrop("/b.jpg", ArtworkSize.Large));
        Assert.Equal("https://cdn.example.com/x.jpg", resolver.Poster("https://cdn.example.com/x.jpg", ArtworkSize.Large));
        Assert.Null(resolver.Backdrop(null, ArtworkSize.Small));
    }
}
