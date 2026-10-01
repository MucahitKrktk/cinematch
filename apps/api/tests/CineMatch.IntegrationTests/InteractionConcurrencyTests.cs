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
    [InlineData("Favorite", "Dislike")]
    [InlineData("Like", "Dislike")]
    [InlineData("Favorite", "ClearReaction")]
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
        // Holds after any serial order of these actions; a lost update (stale read) is the only way to break it.
        Assert.DoesNotContain(states, s => s.IsFavorite && s.Reaction != Reaction.Like);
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
                a.SetFavorite(true, InteractionSource.Detail, DateTime.UtcNow);
                await first.SaveChangesAsync();
                b.React(Reaction.Dislike, InteractionSource.Detail, DateTime.UtcNow);
                return await second.SaveChangesAsync();
            })));
    }
}
