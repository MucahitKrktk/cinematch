using System.Net;
using System.Text.Json;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record LibraryItemBody(CatalogMediaBody Media, StateBody State, DateTime? AddedAtUtc, int? MatchPercent);

public sealed record CountsBody(int Watchlist, int Watched, int Liked);

public sealed record LibraryPageBody(IReadOnlyList<LibraryItemBody> Items, int TotalCount, bool HasMore, CountsBody Counts);

public sealed record GenreShareBody(string Slug, string Name, double Share, double Affinity);

public sealed record TasteBody(string Stage, int SignalCount, IReadOnlyList<GenreShareBody> TopGenres, JsonElement? Eras, JsonElement? Types, IReadOnlyList<SwipeMediaBody> Representative);

public sealed record ProfileBody(string DisplayName, DateTime MemberSinceUtc, CountsBody Counts, TasteBody Taste);

public sealed record HomeWatchlistBody(IReadOnlyList<RecommendedBody> Recommendations, IReadOnlyList<Guid> InWatchlist);

[Collection(ApiCollection.Name)]
public sealed class LibraryProfileTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<Guid> IdAsync(string title) => factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private async Task<string> UserAsync() => (await _client.RegisterSessionAsync()).Body.AccessToken;

    private Task<HttpResponseMessage> ActAsync(string token, Guid mediaId, string action) =>
        _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source = "Library" });

    private async Task<LibraryPageBody> LibraryAsync(string token, string query)
    {
        var response = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library" + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<LibraryPageBody>();
    }

    private async Task<ProfileBody> ProfileAsync(string token) =>
        await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/profile", token)).ReadAsync<ProfileBody>();

    [Fact]
    public async Task Library_and_profile_require_authentication()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/library")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/profile")).StatusCode);
    }

    [Fact]
    public async Task A_new_user_has_an_empty_library_and_a_starting_profile()
    {
        var token = await UserAsync();

        var library = await LibraryAsync(token, "?view=Watchlist");
        Assert.Empty(library.Items);
        Assert.Equal(new CountsBody(0, 0, 0), library.Counts);

        var profile = await ProfileAsync(token);
        Assert.Equal("Starting", profile.Taste.Stage);
        Assert.Empty(profile.Taste.TopGenres);
        Assert.Null(profile.Taste.Eras);
    }

    [Fact]
    public async Task Every_sort_pages_through_the_whole_list_without_gaps_or_duplicates()
    {
        var token = await UserAsync();
        string[] titles = ["Interstellar", "Arrival", "Dark", "Parasite", "Se7en", "Joker", "Whiplash"];
        foreach (var title in titles) await ActAsync(token, await IdAsync(title), "WatchlistAdd");

        foreach (var sort in new[] { "Recent", "Rating", "Year", "Title", "Match" })
        {
            var seen = new List<Guid>();
            LibraryPageBody page;
            var number = 1;
            do
            {
                page = await LibraryAsync(token, $"?view=Watchlist&sort={sort}&pageSize=2&page={number++}");
                seen.AddRange(page.Items.Select(i => i.Media.Id));
            } while (page.HasMore);

            Assert.Equal(titles.Length, page.TotalCount);
            Assert.Equal(titles.Length, seen.Distinct().Count());
            Assert.Equal(seen.Count, seen.Distinct().Count());
        }
    }

    [Fact]
    public async Task Views_filters_sorting_and_pagination_work_server_side()
    {
        var token = await UserAsync();
        string[] titles = ["Interstellar", "Arrival", "Dark", "Parasite", "Se7en"];
        foreach (var title in titles) await ActAsync(token, await IdAsync(title), "WatchlistAdd");
        await ActAsync(token, await IdAsync("Joker"), "Watched");
        await ActAsync(token, await IdAsync("Whiplash"), "Like");

        var watchlist = await LibraryAsync(token, "?view=Watchlist");
        Assert.Equal(new CountsBody(5, 1, 1), watchlist.Counts);
        Assert.Equal("Se7en", watchlist.Items[0].Media.Title); // most recently added first
        Assert.All(watchlist.Items, i => Assert.NotNull(i.MatchPercent));
        Assert.All(watchlist.Items, i => Assert.NotNull(i.AddedAtUtc));

        Assert.Equal(["Arrival", "Dark", "Interstellar", "Parasite", "Se7en"], (await LibraryAsync(token, "?view=Watchlist&sort=Title")).Items.Select(i => i.Media.Title));
        Assert.Equal("Dark", Assert.Single((await LibraryAsync(token, "?view=Watchlist&type=TvShow")).Items).Media.Title);
        Assert.Equal("Interstellar", Assert.Single((await LibraryAsync(token, "?view=Watchlist&q=yıldız")).Items).Media.Title);
        Assert.All((await LibraryAsync(token, "?view=Watchlist&genre=science-fiction")).Items, i => Assert.Contains("Bilim Kurgu", i.Media.Genres));
        var years = (await LibraryAsync(token, "?view=Watchlist&sort=Year")).Items.Select(i => i.Media.Year ?? 0).ToList();
        Assert.Equal(years.OrderByDescending(y => y), years);

        var first = await LibraryAsync(token, "?view=Watchlist&pageSize=2&page=1");
        var third = await LibraryAsync(token, "?view=Watchlist&pageSize=2&page=3");
        Assert.True(first.HasMore);
        Assert.False(third.HasMore);
        Assert.Single(third.Items);

        var watched = await LibraryAsync(token, "?view=Watched");
        Assert.Equal("Joker", Assert.Single(watched.Items).Media.Title);
        Assert.Null(watched.Items[0].MatchPercent); // match only where a decision is pending
        Assert.Equal("Whiplash", Assert.Single((await LibraryAsync(token, "?view=Liked")).Items).Media.Title);

        // "Bana göre" (liked, unseen) and the library's hearts (watched and liked) are different views.
        Assert.Equal("Whiplash", Assert.Single((await LibraryAsync(token, "?view=Taste")).Items).Media.Title);
        Assert.Empty((await LibraryAsync(token, "?view=Loved")).Items);
        await ActAsync(token, await IdAsync("Joker"), "Like");
        Assert.Equal("Joker", Assert.Single((await LibraryAsync(token, "?view=Loved")).Items).Media.Title);
        Assert.Equal("Whiplash", Assert.Single((await LibraryAsync(token, "?view=Taste")).Items).Media.Title);

        // A watched title is in the library, never on the list as well.
        await ActAsync(token, await IdAsync("Joker"), "WatchlistAdd");
        Assert.Equal(5, (await LibraryAsync(token, "?view=Watchlist")).TotalCount);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library?view=Everything", token)).StatusCode);
    }

    [Fact]
    public async Task Home_detail_and_library_converge_on_the_same_watchlist_state()
    {
        var token = await UserAsync();
        var home = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeWatchlistBody>();
        Assert.Empty(home.InWatchlist);
        var mediaId = home.Recommendations[0].Media.Id;

        await ActAsync(token, mediaId, "WatchlistAdd");

        var homeAfter = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeWatchlistBody>();
        var detail = await (await _client.SendAuthorizedAsync(HttpMethod.Get, $"/api/v1/media/{mediaId}", token)).ReadAsync<DetailBody>();
        var library = await LibraryAsync(token, "?view=Watchlist");
        Assert.Equal([mediaId], homeAfter.InWatchlist);
        Assert.True(detail.UserState!.InWatchlist);
        Assert.Equal(mediaId, Assert.Single(library.Items).Media.Id);

        await ActAsync(token, mediaId, "Watched"); // domain: watching removes it from the watchlist
        Assert.Empty((await LibraryAsync(token, "?view=Watchlist")).Items);
        Assert.Empty((await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeWatchlistBody>()).InWatchlist);
    }

    [Fact]
    public async Task Profile_grows_from_real_signals_and_is_deterministic()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var catalog = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", token)).ReadAsync<List<MediaBody>>();
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", token,
            new { selections = catalog.Take(3).Select(m => new { mediaId = m.Id, preference = "Like" }) });

        var early = await ProfileAsync(token);
        Assert.Equal("Starting", early.Taste.Stage);
        Assert.Equal(3, early.Counts.Watched);

        foreach (var title in new[] { "Interstellar", "Arrival", "Blade Runner 2049", "Dune", "Moon", "Dark", "Coherence", "Enemy", "Prisoners", "Se7en" })
            await ActAsync(token, await IdAsync(title), "Like");
        await ActAsync(token, await IdAsync("La La Land"), "Dislike");
        await ActAsync(token, await IdAsync("Past Lives"), "Dislike");
        await ActAsync(token, await IdAsync("Aftersun"), "Skip"); // neutral

        var mature = await ProfileAsync(token);
        Assert.NotEqual("Starting", mature.Taste.Stage);
        Assert.Contains(mature.Taste.TopGenres.Take(3), g => g.Slug == "science-fiction");
        Assert.DoesNotContain(mature.Taste.TopGenres, g => g.Slug == "romance");
        Assert.NotNull(mature.Taste.Eras);
        Assert.NotEmpty(mature.Taste.Representative);

        var again = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/profile", token)).Content.ReadAsStringAsync();
        var once = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/profile", token)).Content.ReadAsStringAsync();
        Assert.Equal(once, again);
    }
}
