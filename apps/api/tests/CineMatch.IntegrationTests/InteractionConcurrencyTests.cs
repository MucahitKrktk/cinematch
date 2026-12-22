using System.Net;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class InteractionConcurrencyTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Theory]
    [InlineData("Watched", "WatchlistAdd")]
    [InlineData("Like", "Dislike")]
    [InlineData("Like", "ClearReaction")]
    public async Task Concurrent_conflicting_actions_keep_domain_rules_and_never_fail(string first, string second)
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var titles = await factory.WithDbAsync(db => db.Media.OrderBy(m => m.Id).Select(m => m.Id).Take(6).ToListAsync());

        foreach (var mediaId in titles)
        {
            var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => _client.SendAuthorizedAsync(
                HttpMethod.Post, "/api/v1/interactions", session.AccessToken, new { mediaId, action = i % 2 == 0 ? first : second, source = "Detail" })));
            Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        }

        var states = await factory.WithDbAsync(db => db.UserMediaInteractions.Where(i => i.UserId == session.User.Id).ToListAsync());
        Assert.Equal(titles.Count, states.Count);
        // The timestamp always belongs to the state it was written with; a lost update (stale read) could split them.
        Assert.All(states, s => Assert.Equal(s.Reaction != Reaction.None, s.ReactedAtUtc is not null));
        Assert.All(states, s => Assert.Equal(s.IsWatched, s.WatchedAtUtc is not null));
    }

    [Fact]
    public async Task A_write_based_on_a_stale_read_is_rejected()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var mediaId = await factory.WithDbAsync(db => db.Media.OrderBy(m => m.Id).Select(m => m.Id).FirstAsync());
        await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", session.AccessToken, new { mediaId, action = "Like", source = "Detail" });

        // Two units of work read the same state; the second write would silently drop the first one's domain effects.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => factory.WithDbAsync(async first =>
            await factory.WithDbAsync(async second =>
            {
                var a = await first.UserMediaInteractions.SingleAsync(i => i.UserId == session.User.Id && i.MediaId == mediaId);
                var b = await second.UserMediaInteractions.SingleAsync(i => i.UserId == session.User.Id && i.MediaId == mediaId);
                a.MarkWatched(InteractionSource.Detail, DateTime.UtcNow);
                await first.SaveChangesAsync();
                b.React(Reaction.Dislike, InteractionSource.Detail, DateTime.UtcNow);
                return await second.SaveChangesAsync();
            })));
    }
}
