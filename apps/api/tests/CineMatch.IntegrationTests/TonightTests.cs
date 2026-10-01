using System.Net;
using System.Net.Http.Json;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record TonightReasonBody(string Kind, IReadOnlyList<string> TasteGenres, string? SimilarTitle, IReadOnlyList<string> MoodGenres, int? TimeLimitMinutes, bool FitsTime, bool InWatchlist);

public sealed record TonightPickBody(CatalogMediaBody Media, string? Overview, int? MatchPercent, TonightReasonBody Reason, IReadOnlyList<string> Relaxed, bool InWatchlist);

public sealed record GenreRefBody(string Slug, string Name);

public sealed record TonightBody(
    string Status, TonightPickBody? Primary, IReadOnlyList<TonightPickBody> Alternatives, bool Personalized, string Confidence,
    int Round, bool CanReroll, IReadOnlyList<GenreRefBody> MoodGenres);

[Collection(ApiCollection.Name)]
public sealed class TonightTests(ApiFactory factory)
{
    private const string Url = "/api/v1/recommendations/tonight";
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<Guid> IdAsync(string title) => factory.WithDbAsync(db => db.Media.Where(m => m.Title == title).Select(m => m.Id).SingleAsync());

    private static object Request(string mood = "dark", string type = "All", string time = "Any", Guid[]? exclude = null, int round = 1, string? genre = null, string? era = null) =>
        new { mood, type, time, genre, era, exclude = exclude ?? [], round };

    private async Task<TonightBody> DecideAsync(object request, string? token = null)
    {
        var response = token is null ? await _client.PostAsJsonAsync(Url, request) : await _client.SendAuthorizedAsync(HttpMethod.Post, Url, token, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<TonightBody>();
    }

    private Task<HttpResponseMessage> ActAsync(string token, Guid mediaId, string action) =>
        _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source = "Tonight" });

    private static IEnumerable<TonightPickBody> All(TonightBody body) => body.Primary is null ? [] : [body.Primary, .. body.Alternatives];

    [Fact]
    public async Task Guests_get_an_impersonal_decision_with_at_most_two_alternatives()
    {
        var body = await DecideAsync(Request());

        Assert.Equal("Decided", body.Status);
        Assert.NotNull(body.Primary);
        Assert.InRange(body.Alternatives.Count, 0, 2);
        Assert.False(body.Personalized);
        Assert.Equal("None", body.Confidence);
        Assert.All(All(body), p => Assert.Null(p.MatchPercent));
        Assert.NotEqual("TasteMatch", body.Primary!.Reason.Kind);
        Assert.NotEmpty(body.Primary.Reason.MoodGenres); // dark titles exist, so the primary fits the mood exactly
        Assert.Contains(body.MoodGenres, g => g.Slug == "crime");
        Assert.Equal(All(body).Count(), All(body).Select(p => p.Media.Id).Distinct().Count());
    }

    [Fact]
    public async Task The_same_request_gives_the_same_decision()
    {
        var first = await DecideAsync(Request("thoughtful", "Movie", "Medium"));
        var second = await DecideAsync(Request("thoughtful", "Movie", "Medium"));

        Assert.Equal(All(first).Select(p => p.Media.Id), All(second).Select(p => p.Media.Id));
    }

    [Fact]
    public async Task Type_and_movie_runtime_are_respected()
    {
        var movies = await DecideAsync(Request("thoughtful", "Movie", "Short"));
        var primary = movies.Primary!;
        Assert.All(All(movies), p => Assert.Equal("Movie", p.Media.Type));
        Assert.True(primary.Media.RuntimeMinutes <= 90);
        Assert.True(primary.Reason.FitsTime);
        Assert.Equal(90, primary.Reason.TimeLimitMinutes);

        var series = await DecideAsync(Request("thoughtful", "TvShow", "Short"));
        Assert.All(All(series), p => Assert.Equal("TvShow", p.Media.Type));
        // The development catalog has no episode lengths: the time choice is loosened and says so.
        Assert.All(All(series), p => Assert.Contains("Runtime", p.Relaxed));
    }

    [Fact]
    public async Task Optional_refinements_narrow_the_primary()
    {
        var byGenre = await DecideAsync(Request("dark", "Movie", genre: "horror"));
        var byEra = await DecideAsync(Request("dark", "All", era: "2020"));

        // No horror in the catalog: the genre refinement is loosened and disclosed rather than returning nothing.
        Assert.Contains("Genre", byGenre.Primary!.Relaxed);
        Assert.True(byEra.Primary!.Media.Year >= 2020);
        Assert.Empty(byEra.Primary.Relaxed);
    }

    [Fact]
    public async Task Signed_in_decisions_skip_rejected_and_watched_titles_and_show_match()
    {
        var token = (await _client.RegisterSessionAsync()).Body.AccessToken;
        var guestPick = (await DecideAsync(Request())).Primary!.Media.Id;

        await ActAsync(token, guestPick, "Dislike");
        var afterDislike = await DecideAsync(Request(), token);
        Assert.DoesNotContain(guestPick, All(afterDislike).Select(p => p.Media.Id));
        Assert.All(All(afterDislike), p => Assert.NotNull(p.MatchPercent));

        var next = afterDislike.Primary!.Media.Id;
        await ActAsync(token, next, "Watched");
        var afterWatched = await DecideAsync(Request(), token);
        Assert.NotEqual(next, afterWatched.Primary!.Media.Id);
        Assert.DoesNotContain(afterWatched.Primary.Relaxed, r => r == "Rewatch");
    }

    [Fact]
    public async Task A_mature_profile_personalises_and_watchlist_is_reported()
    {
        var token = (await _client.RegisterSessionAsync()).Body.AccessToken;
        foreach (var title in new[] { "Interstellar", "Arrival", "Dune", "Moon", "Blade Runner 2049", "Dune: Part Two", "Coherence", "Severance", "Dark", "Fallout", "Poor Things", "Enemy" })
            await ActAsync(token, await IdAsync(title), "Like");
        var watchlisted = await IdAsync("Oppenheimer");
        await ActAsync(token, watchlisted, "WatchlistAdd");

        var body = await DecideAsync(Request("thoughtful", "Movie"), token);

        Assert.True(body.Personalized);
        Assert.Equal("High", body.Confidence);
        Assert.Equal("TasteMatch", body.Primary!.Reason.Kind);
        Assert.NotEmpty(body.Primary.Reason.TasteGenres);
        Assert.All(All(body), p => Assert.NotNull(p.MatchPercent));

        var history = await DecideAsync(Request("thoughtful", "Movie", genre: "history"), token);
        Assert.Equal(watchlisted, history.Primary!.Media.Id);
        Assert.True(history.Primary.InWatchlist && history.Primary.Reason.InWatchlist);
    }

    [Fact]
    public async Task Rerolls_never_repeat_a_title_and_end_after_the_last_round()
    {
        var shown = new List<Guid>();
        TonightBody body = null!;
        for (var round = 1; round <= 4; round++)
        {
            body = await DecideAsync(Request("dark", exclude: [.. shown], round: round));
            var ids = All(body).Select(p => p.Media.Id).ToList();
            Assert.Empty(ids.Intersect(shown));
            shown.AddRange(ids);
            Assert.Equal(round < 4, body.CanReroll);
        }
        Assert.Equal(4, body.Round);

        var series = await DecideAsync(Request("thoughtful", "TvShow"));
        var seriesShown = All(series).Select(p => p.Media.Id).ToList();
        while (true)
        {
            var next = await DecideAsync(Request("thoughtful", "TvShow", exclude: [.. seriesShown], round: 2));
            if (next.Primary is null)
            {
                Assert.Equal("Exhausted", next.Status);
                Assert.False(next.CanReroll);
                break;
            }
            seriesShown.AddRange(All(next).Select(p => p.Media.Id));
        }
    }

    [Fact]
    public async Task Decisions_are_rate_limited_per_client()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:DecisionPermitLimit", "2"));
        var client = limited.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++) statuses.Add((await client.PostAsJsonAsync(Url, Request())).StatusCode);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
    }

    [Theory]
    [InlineData("unknown", "Any", 1)]
    [InlineData("dark", "Forever", 1)]
    [InlineData("dark", "Any", 5)]
    public async Task Invalid_requests_are_rejected(string mood, string time, int round)
    {
        var response = await _client.PostAsJsonAsync(Url, new { mood, type = "All", time, round });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Accepting_records_an_event_without_changing_library_state()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var mediaId = (await DecideAsync(Request(), session.AccessToken)).Primary!.Media.Id;

        var accepted = await ActAsync(session.AccessToken, mediaId, "AcceptRecommendation");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var state = await accepted.ReadAsync<StateBody>();
        Assert.False(state.IsWatched || state.InWatchlist || state.IsFavorite);
        Assert.Equal("None", state.Reaction);

        Assert.Equal(HttpStatusCode.OK, (await ActAsync(session.AccessToken, mediaId, "WatchlistAdd")).StatusCode);

        var events = await factory.WithDbAsync(db => db.InteractionEvents
            .Where(e => e.UserId == session.User.Id && e.MediaId == mediaId).OrderBy(e => e.OccurredAtUtc).ToListAsync());
        Assert.Equal(new[] { InteractionType.RecommendationAccepted, InteractionType.WatchlistAdded }, events.Select(e => e.Type));
        Assert.All(events, e => Assert.Equal(InteractionSource.Tonight, e.Source));
        var row = await factory.WithDbAsync(db => db.UserMediaInteractions.SingleAsync(i => i.UserId == session.User.Id && i.MediaId == mediaId));
        Assert.True(row.InWatchlist);
        Assert.False(row.IsWatched);
        Assert.Equal(Reaction.None, row.Reaction);
    }
}
