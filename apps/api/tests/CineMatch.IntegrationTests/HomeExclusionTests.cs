using System.Net;
using CineMatch.IntegrationTests.Infrastructure;

namespace CineMatch.IntegrationTests;

/// <summary>
/// Phase 13C regression: the Home "Senin için önerilenler" row hides every title the user already evaluated
/// (watched, disliked, liked, favorited; rated is covered by unit tests — the API has no rating action) and keeps the
/// watchlist. Discover, Library and the other surfaces are not recommendation rows and must be unaffected.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class HomeExclusionTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<IReadOnlyList<Guid>> HomeAsync(string token) =>
        (await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeBody>()).Recommendations.Select(r => r.Media.Id).ToList();

    private async Task ActAsync(string token, Guid mediaId, string action) =>
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source = "Home" })).StatusCode);

    [Fact]
    public async Task Home_hides_evaluated_titles_and_keeps_the_watchlist()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var before = await HomeAsync(token);
        Assert.True(before.Count >= 6);
        var (liked, favorite, watched, disliked, listed) = (before[0], before[1], before[2], before[3], before[4]);

        await ActAsync(token, liked, "Like");
        await ActAsync(token, favorite, "Favorite");
        await ActAsync(token, watched, "Watched");
        await ActAsync(token, disliked, "Dislike");
        await ActAsync(token, listed, "WatchlistAdd");

        var after = await HomeAsync(token);
        Assert.DoesNotContain(liked, after);
        Assert.DoesNotContain(favorite, after);
        Assert.DoesNotContain(watched, after);
        Assert.DoesNotContain(disliked, after);
        Assert.Contains(listed, after); // intent, not an evaluation
        Assert.Equal(10, after.Count);  // the row is refilled from the rest of the pool
    }

    [Fact]
    public async Task Undoing_a_like_makes_the_title_eligible_again()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var target = (await HomeAsync(token))[0];

        await ActAsync(token, target, "Like");
        Assert.DoesNotContain(target, await HomeAsync(token));

        await ActAsync(token, target, "ClearReaction");
        Assert.Contains(target, await HomeAsync(token));
    }

    [Fact]
    public async Task Discover_and_library_still_show_evaluated_titles()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var home = await HomeAsync(token);
        var (liked, favorite, watched) = (home[0], home[1], home[2]);
        await ActAsync(token, liked, "Like");
        await ActAsync(token, favorite, "Favorite");
        await ActAsync(token, watched, "Watched");

        var discover = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&pageSize=30", token)).ReadAsync<CatalogPageBody>();
        var discoverIds = discover.Items.Select(i => i.Media.Id).ToList();
        Assert.Contains(liked, discoverIds);
        Assert.Contains(favorite, discoverIds);
        Assert.Contains(watched, discoverIds);

        var favorites = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library?view=Favorites", token)).ReadAsync<LibraryPageBody>();
        Assert.Contains(favorite, favorites.Items.Select(i => i.Media.Id));
        var watchedView = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library?view=Watched", token)).ReadAsync<LibraryPageBody>();
        Assert.Contains(watched, watchedView.Items.Select(i => i.Media.Id));
    }

    [Fact]
    public async Task Guests_get_the_cold_start_row_unchanged()
    {
        var home = await (await _client.GetAsync("/api/v1/home")).ReadAsync<HomeBody>();
        Assert.Equal(10, home.Recommendations.Count);
    }
}
