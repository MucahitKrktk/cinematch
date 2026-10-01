using System.Net;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record CreditBody(string Name, string Role, string? Character, string? ProfileUrl);

public sealed record ExternalIdBody(string Provider, string ExternalId);

public sealed record MatchBody(int MatchPercent, string Confidence, ReasonBody Reason);

public sealed record DetailBody(
    Guid Id, string Type, string Title, string? Overview, string? Tagline, int? RuntimeMinutes, IReadOnlyList<string> Genres,
    string? PosterUrl, string? BackdropUrl, IReadOnlyList<CreditBody> Credits, IReadOnlyList<ExternalIdBody> ExternalIds,
    MatchBody Match, StateBody? UserState, bool DetailsComplete);

public sealed record SimilarBody(SwipeMediaBody Media, int MatchPercent);

public sealed record OfferBody(string Service, string Type, string? Url, string? LogoUrl);

public sealed record AvailabilityBody(string Status, string CountryCode, IReadOnlyList<OfferBody> Offers, string? InfoUrl);

[Collection(ApiCollection.Name)]
public sealed class MediaDetailTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<Guid> MediaIdAsync(string title) =>
        factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private async Task<DetailBody> DetailAsync(Guid id, string? token = null)
    {
        var response = token is null
            ? await _client.GetAsync($"/api/v1/media/{id}")
            : await _client.SendAuthorizedAsync(HttpMethod.Get, $"/api/v1/media/{id}", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<DetailBody>();
    }

    [Fact]
    public async Task Anonymous_viewers_get_the_detail_without_personal_state()
    {
        var detail = await DetailAsync(await MediaIdAsync("Interstellar"));

        Assert.Equal("Interstellar", detail.Title);
        Assert.Equal(169, detail.RuntimeMinutes);
        Assert.True(detail.DetailsComplete);
        Assert.Null(detail.UserState);
        Assert.Equal("None", detail.Match.Confidence);
        Assert.StartsWith("https://image.tmdb.org/t/p/w1280/", detail.BackdropUrl);
        Assert.Equal("Director", detail.Credits[0].Role); // makers first
        Assert.Equal("Christopher Nolan", detail.Credits[0].Name);
        Assert.Contains(detail.Credits, c => c.Role == "Cast" && c.ProfileUrl is null); // missing photos degrade to null
        Assert.Equal([new ExternalIdBody("tmdb", "movie:157336")], detail.ExternalIds); // internal ids never exposed
    }

    [Fact]
    public async Task Unknown_or_malformed_ids_return_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/media/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/v1/media/not-a-guid")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/media/{Guid.NewGuid()}/similar")).StatusCode);
    }

    [Fact]
    public async Task Match_percent_is_identical_on_home_swipe_and_detail_for_the_signed_in_user()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var catalog = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", token)).ReadAsync<List<MediaBody>>();
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", token,
            new { selections = catalog.Take(3).Select(m => new { mediaId = m.Id, preference = "Like" }) });

        var home = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeBody>();
        var swipe = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=30", token)).ReadAsync<SwipeBatchBody>();
        var shared = home.Recommendations.Where(r => swipe.Items.Any(s => s.Media.Id == r.Media.Id)).Take(3).ToList();
        Assert.NotEmpty(shared);

        foreach (var recommendation in shared)
        {
            var detail = await DetailAsync(recommendation.Media.Id, token);
            var card = swipe.Items.Single(s => s.Media.Id == recommendation.Media.Id);
            Assert.Equal(recommendation.MatchPercent, detail.Match.MatchPercent);
            Assert.Equal(card.MatchPercent, detail.Match.MatchPercent);
            Assert.Equal("Low", detail.Match.Confidence);
        }
    }

    [Fact]
    public async Task Detail_reflects_every_interaction_state_change()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var id = await MediaIdAsync("Arrival");

        async Task<StateBody> Act(string action) =>
            await (await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId = id, action, source = "Detail" })).ReadAsync<StateBody>();

        Assert.Equal(new StateBody(id, false, false, false, "None"), (await DetailAsync(id, token)).UserState);

        Assert.True((await Act("WatchlistAdd")).InWatchlist);
        var favorite = await Act("Favorite");
        Assert.True(favorite.IsFavorite);
        Assert.Equal("Like", favorite.Reaction); // favorite implies like
        var watched = await Act("Watched");
        Assert.True(watched.IsWatched);
        Assert.False(watched.InWatchlist); // watching fulfils the watchlist
        Assert.Equal("Dislike", (await Act("Dislike")).Reaction);
        Assert.False((await Act("Unwatched")).IsWatched);
        Assert.False((await Act("Unfavorite")).IsFavorite);

        var state = (await DetailAsync(id, token)).UserState!;
        Assert.Equal((false, false, false, "Dislike"), (state.IsWatched, state.InWatchlist, state.IsFavorite, state.Reaction));
    }

    [Fact]
    public async Task Similar_titles_share_genres_exclude_the_source_and_are_deterministic()
    {
        var id = await MediaIdAsync("Interstellar");
        var source = await DetailAsync(id);

        var first = await (await _client.GetAsync($"/api/v1/media/{id}/similar?limit=6")).ReadAsync<List<SimilarBody>>();
        var second = await (await _client.GetAsync($"/api/v1/media/{id}/similar?limit=6")).ReadAsync<List<SimilarBody>>();

        Assert.InRange(first.Count, 1, 6);
        Assert.DoesNotContain(first, s => s.Media.Id == id);
        Assert.All(first, s => Assert.NotEmpty(s.Media.Genres.Intersect(source.Genres)));
        Assert.Equal(first.Select(s => s.Media.Id), second.Select(s => s.Media.Id));
    }

    [Fact]
    public async Task Availability_reports_not_configured_without_a_streaming_source_and_only_ever_answers_for_Turkiye()
    {
        var id = await MediaIdAsync("Interstellar");

        var availability = await (await _client.GetAsync($"/api/v1/media/{id}/availability?country=de")).ReadAsync<AvailabilityBody>();

        Assert.Equal(("NotConfigured", "TR"), (availability.Status, availability.CountryCode)); // other countries are answered as TR, and say so
        Assert.Empty(availability.Offers);
    }
}
