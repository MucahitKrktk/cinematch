using System.Net;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

[Collection(StreamingCollection.Name)]
public sealed class StreamingTests(StreamingApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<Guid> MediaIdAsync(string title) => factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private Task<HttpResponseMessage> GetAsync(Guid id, string query = "") => _client.GetAsync($"/api/v1/media/{id}/availability{query}");

    [Fact]
    public async Task Offers_are_returned_by_type_with_name_logo_and_the_sources_info_link_for_anyone()
    {
        factory.Streaming.Respond = (_, country) => new StreamingAvailability(
        [
            new StreamingOffer("Netflix", StreamingOfferType.Subscription, country, null, "https://image.tmdb.org/t/p/w92/n.jpg"),
            new StreamingOffer("tabii", StreamingOfferType.Free, country, null, null),
            new StreamingOffer("YouTube", StreamingOfferType.Ads, country, null, null),
            new StreamingOffer("Apple TV", StreamingOfferType.Rent, country, null, null),
            new StreamingOffer("Apple TV", StreamingOfferType.Buy, country, null, null),
        ], "https://www.themoviedb.org/movie/1/watch?locale=TR");
        var id = await MediaIdAsync("Interstellar");

        var response = await GetAsync(id); // anonymous
        var body = await response.ReadAsync<AvailabilityBody>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("Available", "TR"), (body.Status, body.CountryCode));
        Assert.Equal(["Subscription", "Free", "Ads", "Rent", "Buy"], body.Offers.Select(o => o.Type));
        Assert.Equal("Netflix", body.Offers[0].Service);
        Assert.Equal("https://image.tmdb.org/t/p/w92/n.jpg", body.Offers[0].LogoUrl);
        Assert.All(body.Offers, o => Assert.Null(o.Url));
        Assert.Equal("https://www.themoviedb.org/movie/1/watch?locale=TR", body.InfoUrl);
    }

    [Fact]
    public async Task The_source_is_asked_for_Turkiye_whatever_the_client_sends_and_given_the_titles_provider_ids()
    {
        factory.Streaming.Respond = (_, _) => new StreamingAvailability([], null);
        var id = await MediaIdAsync("Arrival");
        var expected = await factory.WithDbAsync(db => db.Media.Where(m => m.Id == id).SelectMany(m => m.ExternalIds).Select(e => e.ExternalId).ToListAsync());
        var before = factory.Streaming.Calls.Count;

        var body = await (await GetAsync(id, "?country=DE")).ReadAsync<AvailabilityBody>();
        await GetAsync(id, "?country=%27%3B--");

        Assert.Equal("TR", body.CountryCode);
        var calls = factory.Streaming.Calls.Skip(before).ToList();
        Assert.All(calls, c => Assert.Equal("TR", c.Country));
        Assert.Equal(expected.Order(), calls[0].References.Select(r => r.ExternalId).Order());
    }

    [Fact]
    public async Task A_source_that_answers_with_nothing_is_no_offers_not_an_error()
    {
        factory.Streaming.Respond = (_, _) => new StreamingAvailability([], "https://www.themoviedb.org/movie/2/watch?locale=TR");

        var body = await (await GetAsync(await MediaIdAsync("Dark"))).ReadAsync<AvailabilityBody>();

        Assert.Equal("NoOffers", body.Status);
        Assert.Empty(body.Offers);
    }

    [Theory]
    [InlineData(typeof(HttpRequestException))]
    [InlineData(typeof(TaskCanceledException))] // an HttpClient timeout is a cancellation the caller did not ask for
    [InlineData(typeof(CatalogProviderException))]
    public async Task A_failing_source_is_unavailable_with_a_200_and_no_provider_error_text(Type failure)
    {
        factory.Streaming.Respond = (_, _) => throw (Exception)(failure == typeof(CatalogProviderException)
            ? new CatalogProviderException("secret-detail Bearer abc123", isFatal: true)
            : Activator.CreateInstance(failure, "secret-detail Bearer abc123")!);

        var response = await GetAsync(await MediaIdAsync("Moon"));
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"Unavailable\"", raw);
        Assert.DoesNotContain("secret-detail", raw);
        Assert.DoesNotContain("abc123", raw);
    }

    [Fact]
    public async Task Unknown_titles_are_a_404_and_the_source_is_not_asked()
    {
        var before = factory.Streaming.Calls.Count;

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(Guid.NewGuid())).StatusCode);
        Assert.Equal(before, factory.Streaming.Calls.Count);
    }
}
