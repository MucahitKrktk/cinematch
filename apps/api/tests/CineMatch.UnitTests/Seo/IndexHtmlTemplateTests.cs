using System.Net;
using CineMatch.Application.Seo;
using CineMatch.Infrastructure.Seo;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CineMatch.UnitTests.Seo;

public sealed class IndexHtmlTemplateTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Handler : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Respond { get; set; } = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html><head></head><body></body></html>") };
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(Respond());
        }
    }

    private sealed class Factory(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static (IndexHtmlTemplate Template, Handler Handler, Clock Clock) Create()
    {
        var handler = new Handler();
        var clock = new Clock();
        var options = Options.Create(new SeoOptions { IndexHtmlUrl = "http://web/index.html", IndexHtmlCache = TimeSpan.FromMinutes(1) });
        return (new IndexHtmlTemplate(new Factory(handler), options, clock, NullLogger<IndexHtmlTemplate>.Instance), handler, clock);
    }

    [Fact]
    public async Task The_document_is_fetched_once_per_cache_window_and_again_after_it()
    {
        var (template, handler, clock) = Create();

        Assert.Contains("<head>", await template.GetAsync(default));
        await template.GetAsync(default);
        Assert.Equal(1, handler.Requests);

        clock.Now += TimeSpan.FromMinutes(2);
        await template.GetAsync(default);
        Assert.Equal(2, handler.Requests);
    }

    [Fact]
    public async Task A_failed_refresh_keeps_serving_the_last_good_copy()
    {
        var (template, handler, clock) = Create();
        var first = await template.GetAsync(default);

        clock.Now += TimeSpan.FromMinutes(2);
        handler.Respond = () => throw new HttpRequestException("web is restarting");

        Assert.Equal(first, await template.GetAsync(default));
    }

    [Fact]
    public async Task Without_any_copy_a_failure_is_null_not_an_exception()
    {
        var (template, handler, _) = Create();
        handler.Respond = () => throw new HttpRequestException("web is down");

        Assert.Null(await template.GetAsync(default));
    }

    [Fact]
    public async Task An_error_status_is_not_remembered_as_the_document()
    {
        var (template, handler, _) = Create();
        handler.Respond = () => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html><head></head>bad gateway</html>") };

        Assert.Null(await template.GetAsync(default));
    }

    [Fact]
    public async Task Something_that_is_not_a_html_document_is_rejected_and_the_previous_copy_stays()
    {
        var (template, handler, clock) = Create();
        var first = await template.GetAsync(default);
        clock.Now += TimeSpan.FromMinutes(2);
        handler.Respond = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"oops\":true}") };

        Assert.Equal(first, await template.GetAsync(default));
    }
}
