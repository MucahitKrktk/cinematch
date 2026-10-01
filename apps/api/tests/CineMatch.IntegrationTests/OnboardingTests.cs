using System.Net;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

public sealed record MediaBody(Guid Id, string Title, string? PosterUrl, string? PosterSmallUrl = null);

public sealed record RankedBody(int Rank, MediaBody Media);

public sealed record RecommendedBody(MediaBody Media, int MatchPercent);

public sealed record HomeBody(IReadOnlyList<RecommendedBody> Recommendations);

public sealed record TitledBody(Guid Id, string Title);

[Collection(ApiCollection.Name)]
public sealed class OnboardingTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Completing_onboarding_persists_state_events_and_completion_in_one_step()
    {
        var (session, refreshToken) = await _client.RegisterSessionAsync();
        var catalog = await GetCatalogAsync(session.AccessToken);
        Assert.All(catalog, m => Assert.NotNull(m.PosterUrl));
        var (liked, disliked, favorite, watched) = (catalog[0].Id, catalog[1].Id, catalog[2].Id, catalog[3].Id);

        var response = await CompleteAsync(session.AccessToken, new[]
        {
            new { mediaId = liked, preference = "Like" },
            new { mediaId = disliked, preference = "Dislike" },
            new { mediaId = favorite, preference = "Favorite" },
            new { mediaId = watched, preference = "None" },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.ReadAsync<UserBody>()).OnboardingCompleted);

        var userId = session.User.Id;
        var states = await factory.WithDbAsync(db => db.UserMediaInteractions.Where(i => i.UserId == userId).ToDictionaryAsync(i => i.MediaId));
        Assert.Equal(4, states.Count);
        Assert.All(states.Values, s => Assert.True(s.IsWatched));
        Assert.Equal(Reaction.Like, states[liked].Reaction);
        Assert.Equal(Reaction.Dislike, states[disliked].Reaction);
        Assert.True(states[favorite].IsFavorite);
        Assert.Equal(Reaction.Like, states[favorite].Reaction);
        Assert.Equal(Reaction.None, states[watched].Reaction);

        var events = await factory.WithDbAsync(db => db.InteractionEvents.Where(e => e.UserId == userId).ToListAsync());
        Assert.All(events, e => Assert.Equal(InteractionSource.Onboarding, e.Source));
        Assert.Equal(4, events.Count(e => e.Type == InteractionType.Watched));
        Assert.Equal(2, events.Count(e => e.Type == InteractionType.Liked));
        Assert.Single(events, e => e.Type == InteractionType.Disliked);
        Assert.Single(events, e => e.Type == InteractionType.Favorited);

        // Returning user: login/refresh report onboarding as done.
        var refreshed = await (await _client.RefreshAsync(refreshToken)).ReadAsync<AuthBody>();
        Assert.True(refreshed.User.OnboardingCompleted);

        // Watched titles leave the personal recommendations.
        var home = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", refreshed.AccessToken)).ReadAsync<HomeBody>();
        Assert.DoesNotContain(home.Recommendations, r => states.ContainsKey(r.Media.Id));
    }

    [Fact]
    public async Task Completing_twice_is_idempotent()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var mediaId = (await GetCatalogAsync(session.AccessToken))[0].Id;

        await CompleteAsync(session.AccessToken, new[] { new { mediaId, preference = "Like" } });
        var second = await CompleteAsync(session.AccessToken, new[] { new { mediaId, preference = "Dislike" } });

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var userId = session.User.Id;
        var reaction = await factory.WithDbAsync(db => db.UserMediaInteractions.Where(i => i.UserId == userId).Select(i => i.Reaction).SingleAsync());
        Assert.Equal(Reaction.Like, reaction);
        Assert.Equal(2, await factory.WithDbAsync(db => db.InteractionEvents.CountAsync(e => e.UserId == userId)));
    }

    [Fact]
    public async Task Skipping_with_no_selections_completes_onboarding()
    {
        var (session, _) = await _client.RegisterSessionAsync();

        var response = await CompleteAsync(session.AccessToken, Array.Empty<object>());

        Assert.True((await response.ReadAsync<UserBody>()).OnboardingCompleted);
    }

    [Fact]
    public async Task Invalid_submissions_are_rejected_without_side_effects()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var mediaId = (await GetCatalogAsync(session.AccessToken))[0].Id;

        var unknown = await CompleteAsync(session.AccessToken, new[] { new { mediaId = Guid.NewGuid(), preference = "Like" } });
        var duplicate = await CompleteAsync(session.AccessToken, new[] { new { mediaId, preference = "Like" }, new { mediaId, preference = "None" } });
        var badPreference = await CompleteAsync(session.AccessToken, new[] { new { mediaId, preference = "Love" } });

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badPreference.StatusCode);

        var me = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/auth/me", session.AccessToken)).ReadAsync<UserBody>();
        Assert.False(me.OnboardingCompleted);
        var userId = session.User.Id;
        Assert.Equal(0, await factory.WithDbAsync(db => db.InteractionEvents.CountAsync(e => e.UserId == userId)));
    }

    private async Task<IReadOnlyList<MediaBody>> GetCatalogAsync(string accessToken)
    {
        var response = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", accessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<List<MediaBody>>();
    }

    private Task<HttpResponseMessage> CompleteAsync(string accessToken, object selections) =>
        _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", accessToken, new { selections });
}
