using System.Net;
using System.Text;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Infrastructure.Providers.Tmdb;
using Microsoft.Extensions.Options;

namespace CineMatch.UnitTests.Infrastructure;

/// <summary>Trailer choice and person profiles (TMDB videos and person endpoints).</summary>
public sealed class TmdbExtrasTests
{
    private static readonly TmdbOptions Settings = new() { ReadAccessToken = "test-token", MaxRetries = 0, RequestsPerSecond = 1000 };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.themoviedb.org/3/") };
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private const string Videos = """
    { "id": 1, "results": [
      { "key": "teaserTR001", "site": "YouTube", "type": "Teaser", "name": "Teaser", "official": true, "iso_639_1": "tr", "published_at": "2024-03-01" },
      { "key": "trailerEN01", "site": "YouTube", "type": "Trailer", "name": "Official Trailer", "official": true, "iso_639_1": "en", "published_at": "2024-01-01" },
      { "key": "trailerTR01", "site": "YouTube", "type": "Trailer", "name": "Türkçe Fragman", "official": false, "iso_639_1": "tr", "published_at": "2024-02-01" },
      { "key": "vimeo123456", "site": "Vimeo", "type": "Trailer", "name": "Vimeo", "official": true, "iso_639_1": "tr", "published_at": "2024-05-01" },
      { "key": "clipTR00001", "site": "YouTube", "type": "Clip", "name": "Clip", "official": true, "iso_639_1": "tr", "published_at": "2024-06-01" },
      { "key": "bad key\"><script>", "site": "YouTube", "type": "Trailer", "name": "Injected", "official": true, "iso_639_1": "tr", "published_at": "2024-07-01" }
    ] }
    """;

    [Fact]
    public async Task Trailer_prefers_a_turkish_youtube_trailer_and_caches_the_answer()
    {
        var handler = new StubHandler(_ => Json(Videos));
        var provider = new TmdbTrailerProvider(new StubFactory(handler), Options.Create(Settings), TimeProvider.System);
        ExternalMediaRef[] refs = [new("imdb", "tt1"), new("tmdb", "movie:1")];

        var trailer = await provider.GetTrailerAsync(refs, CancellationToken.None);
        await provider.GetTrailerAsync(refs, CancellationToken.None);

        Assert.Equal(new MediaTrailer("trailerTR01", "Türkçe Fragman", "tr"), trailer);
        Assert.Contains("movie/1/videos?include_video_language=tr,en,null", Assert.Single(handler.Paths));
    }

    [Fact]
    public void Trailer_falls_back_to_other_languages_then_teasers_and_ignores_unusable_clips()
    {
        TmdbVideo Video(string key, string type, string language, string site = "YouTube") => new(key, site, type, type, true, language, "2024-01-01");

        Assert.Equal("trailerEN01", TmdbTrailerProvider.Pick([Video("teaserTR001", "Teaser", "tr"), Video("trailerEN01", "Trailer", "en")], "tr")!.YouTubeKey);
        Assert.Equal("teaserTR001", TmdbTrailerProvider.Pick([Video("teaserTR001", "Teaser", "tr"), Video("clipTR00001", "Clip", "tr")], "tr")!.YouTubeKey);
        Assert.Null(TmdbTrailerProvider.Pick([Video("vimeo123456", "Trailer", "tr", "Vimeo"), Video("x y", "Trailer", "tr")], "tr"));
        Assert.Null(TmdbTrailerProvider.Pick(null, "tr"));
    }

    [Fact]
    public async Task Titles_from_another_source_have_no_trailer_without_a_request()
    {
        var handler = new StubHandler(_ => Json(Videos));
        var provider = new TmdbTrailerProvider(new StubFactory(handler), Options.Create(Settings), TimeProvider.System);

        Assert.Null(await provider.GetTrailerAsync([new("imdb", "tt1")], CancellationToken.None));
        Assert.Empty(handler.Paths);
    }

    [Fact]
    public async Task Person_profile_uses_the_fallback_language_biography_and_says_so()
    {
        var handler = new StubHandler(r => Json(r.RequestUri!.Query.Contains("language=en-US")
            ? """{"id":287,"biography":"An American actor.","birthday":"1963-12-18","place_of_birth":"Shawnee, Oklahoma, USA","known_for_department":"Acting","adult":false}"""
            : """{"id":287,"biography":"","birthday":"1963-12-18","deathday":null,"place_of_birth":"Shawnee, Oklahoma, USA","known_for_department":"Acting","adult":false}"""));
        var provider = new TmdbPersonProvider(new StubFactory(handler), Options.Create(Settings), TimeProvider.System);

        var profile = await provider.GetProfileAsync("287", CancellationToken.None);

        Assert.Equal(new PersonProfile("An American actor.", "en", "Acting", new DateOnly(1963, 12, 18), null, "Shawnee, Oklahoma, USA"), profile);
        Assert.Equal(2, handler.Paths.Count);
        Assert.Null(await provider.GetProfileAsync("not-a-number", CancellationToken.None));
    }

    [Fact]
    public async Task Unknown_people_are_null_and_failures_throw()
    {
        var missing = new TmdbPersonProvider(new StubFactory(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound))), Options.Create(Settings), TimeProvider.System);
        Assert.Null(await missing.GetProfileAsync("1", CancellationToken.None));

        var broken = new TmdbPersonProvider(new StubFactory(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))), Options.Create(Settings), TimeProvider.System);
        await Assert.ThrowsAnyAsync<Exception>(() => broken.GetProfileAsync("1", CancellationToken.None));
    }
}
