using System.Net;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record ReasonBody(string Kind, IReadOnlyList<string> Genres, string? SimilarTitle);

public sealed record SwipeMediaBody(Guid Id, string Title, IReadOnlyList<string> Genres);

public sealed record SwipeCardBody(SwipeMediaBody Media, string? Overview, int MatchPercent, string Confidence, ReasonBody Reason);

public sealed record SwipeRecentBody(SwipeMediaBody Media, string Type);

public sealed record SwipeProfileBody(int SignalCount, string Confidence);

public sealed record SwipeBatchBody(IReadOnlyList<SwipeCardBody> Items, bool HasMore, SwipeProfileBody Profile, IReadOnlyList<SwipeRecentBody> Recent);

public sealed record StateBody(Guid MediaId, bool IsWatched, bool InWatchlist, bool IsFavorite, string Reaction);

[Collection(ApiCollection.Name)]
public sealed class SwipeTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<(string Token, Guid UserId, IReadOnlyList<Guid> Onboarded)> OnboardedUserAsync()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var catalog = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", session.AccessToken)).ReadAsync<List<MediaBody>>();
        var picks = catalog.Take(3).Select(m => m.Id).ToList();
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", session.AccessToken,
            new { selections = picks.Select(id => new { mediaId = id, preference = "Like" }) });
        return (session.AccessToken, session.User.Id, picks);
    }

    private async Task<SwipeBatchBody> BatchAsync(string token, string query = "")
    {
        var response = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe" + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<SwipeBatchBody>();
    }

    private Task<HttpResponseMessage> InteractAsync(string token, Guid mediaId, string action, string source = "Swipe") =>
        _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source });

    [Fact]
    public async Task Swipe_endpoints_require_authentication()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/swipe")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/v1/interactions", null)).StatusCode);
    }

    [Fact]
    public async Task Batch_excludes_evaluated_titles_is_deterministic_diverse_and_personalised()
    {
        var (token, _, onboarded) = await OnboardedUserAsync();

        var batch = await BatchAsync(token, "?limit=10");
        var again = await BatchAsync(token, "?limit=10");

        Assert.Equal(10, batch.Items.Count);
        Assert.True(batch.HasMore);
        Assert.DoesNotContain(batch.Items, c => onboarded.Contains(c.Media.Id));
        Assert.Equal(batch.Items.Select(c => (c.Media.Id, c.MatchPercent)), again.Items.Select(c => (c.Media.Id, c.MatchPercent)));
        Assert.All(batch.Items.GroupBy(c => c.Media.Genres.FirstOrDefault()), g => Assert.True(g.Count() <= 3));
        Assert.All(batch.Items, c => Assert.InRange(c.MatchPercent, 1, 99));
        Assert.Equal("Low", batch.Profile.Confidence);
        Assert.Contains(batch.Items, c => c.Reason.Kind == "TasteMatch");
        Assert.Contains(batch.Items, c => c.Reason.Kind == "Exploration");

        var excludeQuery = string.Concat(batch.Items.Select((c, i) => $"{(i == 0 ? "?" : "&")}exclude={c.Media.Id}"));
        var next = await BatchAsync(token, excludeQuery);
        Assert.Empty(next.Items.Select(c => c.Media.Id).Intersect(batch.Items.Select(c => c.Media.Id)));
    }

    [Fact]
    public async Task Like_dislike_skip_and_watchlist_persist_state_and_events_and_leave_the_feed()
    {
        var (token, userId, _) = await OnboardedUserAsync();
        var cards = (await BatchAsync(token, "?limit=4")).Items.Select(c => c.Media.Id).ToList();
        var (liked, disliked, skipped, watchlisted) = (cards[0], cards[1], cards[2], cards[3]);

        var like = await (await InteractAsync(token, liked, "Like")).ReadAsync<StateBody>();
        var likeAgain = await InteractAsync(token, liked, "Like"); // idempotent
        await InteractAsync(token, disliked, "Dislike");
        var skip = await InteractAsync(token, skipped, "Skip");
        var add = await (await InteractAsync(token, watchlisted, "WatchlistAdd")).ReadAsync<StateBody>();

        Assert.Equal("Like", like.Reaction);
        Assert.False(like.IsWatched); // liking in Swipe does not claim the user watched it
        Assert.Equal(HttpStatusCode.OK, likeAgain.StatusCode);
        Assert.Equal(HttpStatusCode.OK, skip.StatusCode);
        Assert.True(add.InWatchlist);
        Assert.Equal("None", add.Reaction); // watchlist is independent from like/dislike

        var states = await factory.WithDbAsync(db => db.UserMediaInteractions.Where(i => i.UserId == userId).ToDictionaryAsync(i => i.MediaId));
        Assert.Equal(Reaction.Like, states[liked].Reaction);
        Assert.Equal(Reaction.Dislike, states[disliked].Reaction);
        Assert.False(states.ContainsKey(skipped)); // skip is an event, not a dislike or a state row

        var events = await factory.WithDbAsync(db => db.InteractionEvents
            .Where(e => e.UserId == userId && e.Source == InteractionSource.Swipe).ToListAsync());
        Assert.Single(events, e => e.MediaId == liked && e.Type == InteractionType.Liked);
        Assert.Single(events, e => e.MediaId == disliked && e.Type == InteractionType.Disliked);
        Assert.Single(events, e => e.MediaId == skipped && e.Type == InteractionType.Skipped);
        Assert.Single(events, e => e.MediaId == watchlisted && e.Type == InteractionType.WatchlistAdded);

        var batch = await BatchAsync(token, "?limit=30");
        Assert.Empty(batch.Items.Select(c => c.Media.Id).Intersect(cards));
        Assert.Equal(new[] { watchlisted, disliked, liked }, batch.Recent.Select(r => r.Media.Id));

        var remove = await (await InteractAsync(token, watchlisted, "WatchlistRemove")).ReadAsync<StateBody>();
        Assert.False(remove.InWatchlist);
        Assert.Contains(await factory.WithDbAsync(db => db.InteractionEvents
            .Where(e => e.UserId == userId && e.MediaId == watchlisted).Select(e => e.Type).ToListAsync()), t => t == InteractionType.WatchlistRemoved);
    }

    [Fact]
    public async Task Invalid_interactions_are_rejected()
    {
        var (token, _, onboarded) = await OnboardedUserAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await InteractAsync(token, Guid.NewGuid(), "Like")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await InteractAsync(token, onboarded[0], "Love")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await InteractAsync(token, onboarded[0], "Like", "Onboarding")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=500", token)).StatusCode);
    }
}
