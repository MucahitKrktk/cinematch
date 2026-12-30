using System.Net;
using CineMatch.IntegrationTests.Infrastructure;

namespace CineMatch.IntegrationTests;

/// <summary>
/// Phase 13C regression: the Home "Senin için önerilenler" row hides every title the user already evaluated
/// (watched, disliked, liked; rated is covered by unit tests — the API has no rating action) and keeps the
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
        var (liked, second, watched, disliked, listed) = (before[0], before[1], before[2], before[3], before[4]);

        await ActAsync(token, liked, "Like");
        await ActAsync(token, second, "Like");
        await ActAsync(token, watched, "Watched");
        await ActAsync(token, disliked, "Dislike");
        await ActAsync(token, listed, "WatchlistAdd");

        var after = await HomeAsync(token);
        Assert.DoesNotContain(liked, after);
        Assert.DoesNotContain(second, after);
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
        var (liked, second, watched) = (home[0], home[1], home[2]);
        await ActAsync(token, liked, "Like");
        await ActAsync(token, second, "Like");
        await ActAsync(token, watched, "Watched");

        var discover = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&pageSize=30", token)).ReadAsync<CatalogPageBody>();
        var discoverIds = discover.Items.Select(i => i.Media.Id).ToList();
        Assert.Contains(liked, discoverIds);
        Assert.Contains(second, discoverIds);
        Assert.Contains(watched, discoverIds);

        var likes = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library?view=Liked", token)).ReadAsync<LibraryPageBody>();
        Assert.Contains(second, likes.Items.Select(i => i.Media.Id));
        var watchedView = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library?view=Watched", token)).ReadAsync<LibraryPageBody>();
        Assert.Contains(watched, watchedView.Items.Select(i => i.Media.Id));
    }

    [Fact]
    public async Task Tonight_comes_from_the_list_first_then_from_unseen_likes_then_from_the_engine()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        async Task<IReadOnlyList<PickBody>> PicksAsync() =>
            (await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<PicksBody>()).Featured;

        var start = await PicksAsync();
        Assert.Equal(8, start.Count);
        Assert.All(start, p => Assert.Equal("Recommendation", p.Source));
        var (liked, listed, seen) = (start[0].Media.Id, start[1].Media.Id, start[2].Media.Id);

        await ActAsync(token, liked, "Like");
        await ActAsync(token, listed, "WatchlistAdd");
        await ActAsync(token, seen, "Like");
        await ActAsync(token, seen, "Watched");

        var after = await PicksAsync();
        Assert.Equal((listed, "Watchlist"), (after[0].Media.Id, after[0].Source));
        Assert.Equal((liked, "Taste"), (after[1].Media.Id, after[1].Source));
        Assert.DoesNotContain(seen, after.Select(p => p.Media.Id));
        Assert.Equal(8, after.Select(p => p.Media.Id).Distinct().Count());
        Assert.All(after.Skip(2), p => Assert.Equal("Recommendation", p.Source));
    }

    [Fact]
    public async Task Todays_highlights_are_six_different_titles_of_both_types_without_the_ones_already_judged()
    {
        async Task<IReadOnlyList<TodayItem>> TodayAsync(string? token) =>
            (await (token is null ? await _client.GetAsync("/api/v1/home") : await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<TodayBody>()).Today;

        var guest = await TodayAsync(null);
        Assert.Equal(6, guest.Select(t => t.Id).Distinct().Count());
        Assert.All(guest, t => Assert.NotNull(t.BackdropUrl));
        Assert.InRange(guest.Count(t => t.Type == "Movie"), 2, 4); // films and series share the row

        var (session, _) = await _client.RegisterSessionAsync();
        await ActAsync(session.AccessToken, guest[0].Id, "Watched");
        await ActAsync(session.AccessToken, guest[1].Id, "Dislike");
        await ActAsync(session.AccessToken, guest[2].Id, "WatchlistAdd");
        var member = await TodayAsync(session.AccessToken);
        Assert.Equal(6, member.Count);
        Assert.DoesNotContain(guest[0].Id, member.Select(t => t.Id));
        Assert.DoesNotContain(guest[1].Id, member.Select(t => t.Id));
        Assert.Contains(guest[2].Id, member.Select(t => t.Id)); // planned, not seen
    }

    private sealed record TodayBody(IReadOnlyList<TodayItem> Today);
    private sealed record TodayItem(Guid Id, string Type, string? BackdropUrl);
    private sealed record PicksBody(IReadOnlyList<PickBody> Featured);
    private sealed record PickBody(MediaIdBody Media, int MatchPercent, string Source);
    private sealed record MediaIdBody(Guid Id);

    [Fact]
    public async Task Guests_get_the_cold_start_row_unchanged()
    {
        var home = await (await _client.GetAsync("/api/v1/home")).ReadAsync<HomeBody>();
        Assert.Equal(10, home.Recommendations.Count);
    }
}
