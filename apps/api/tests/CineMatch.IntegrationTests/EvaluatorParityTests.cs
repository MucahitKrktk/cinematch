using System.Net;
using CineMatch.Application.Recommendations.V2;
using CineMatch.Evaluation.Data;
using CineMatch.Evaluation.Recommenders;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.IntegrationTests;

/// <summary>
/// The offline evaluator's V1 must be the production V1: for the same database state it has to produce exactly what
/// the API serves on Home, Discover "Sana özel" and Swipe (titles, order and match %). Otherwise baseline numbers
/// would describe a different engine.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class EvaluatorParityTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task The_evaluator_reproduces_production_recommendations()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var titles = await factory.WithDbAsync(db => db.Media.OrderBy(m => m.Title).Select(m => m.Id).ToListAsync());
        async Task Act(Guid mediaId, string action) =>
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source = "Swipe" })).StatusCode);
        foreach (var id in titles.Take(4)) await Act(id, "Like");
        await Act(titles[4], "Favorite");
        await Act(titles[5], "Dislike");
        await Act(titles[6], "WatchlistAdd");
        await Act(titles[7], "Watched");
        await Act(titles[8], "Skip");

        var data = await DbDatasetLoader.LoadAsync(factory.DatabaseConnectionString, "parity");
        var history = data.Users.Single(u => u.Id == session.User.Id).Events;
        var engine = new V1Recommender();
        var now = factory.Clock.GetUtcNow().UtcDateTime;

        var home = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeBody>();
        Assert.Equal(
            home.Recommendations.Select(r => (r.Media.Id, r.MatchPercent)),
            engine.Recommend(data, history, Surface.Home, 10, now).Select(r => (r.MediaId, r.MatchPercent)));

        var forYou = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&pageSize=24", token)).ReadAsync<CatalogPageBody>();
        Assert.Equal(
            forYou.Items.Select(i => (i.Media.Id, i.MatchPercent ?? -1)),
            engine.Recommend(data, history, Surface.ForYou, 24, now).Select(r => (r.MediaId, r.MatchPercent)));

        var swipe = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=20", token)).ReadAsync<SwipeBatchBody>();
        Assert.Equal(
            swipe.Items.Select(c => (c.Media.Id, c.MatchPercent, c.Reason.Kind == "Exploration")),
            engine.Recommend(data, history, Surface.Swipe, 20, now).Select(r => (r.MediaId, r.MatchPercent, r.Exploration)));
    }

    /// <summary>
    /// V2 is not served by the API (shadow), so its parity is: the evaluator's V2 (state rows → replayed events) must equal
    /// V2 read straight from the application tables (states + append-only event log + catalog snapshot): titles, order,
    /// match %, exploration flags and candidate sources. Known gap, by construction: the evaluator's loader cannot see a watchlist removal
    /// (no state row survives it), so this user has none.
    /// </summary>
    [Fact]
    public async Task The_evaluator_reproduces_the_V2_shadow_path()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var titles = await factory.WithDbAsync(db => db.Media.OrderByDescending(m => m.Popularity).ThenBy(m => m.Id).Select(m => m.Id).ToListAsync());
        async Task Act(Guid mediaId, string action) =>
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action, source = "Swipe" })).StatusCode);
        foreach (var id in titles.Skip(10).Take(4)) await Act(id, "Like");
        await Act(titles[14], "Favorite");
        await Act(titles[15], "Dislike");
        await Act(titles[16], "WatchlistAdd");
        await Act(titles[17], "Watched");
        for (var i = 0; i < 3; i++) await Act(titles[18], "Skip");
        await Act(titles[19], "Skip");

        var data = await DbDatasetLoader.LoadAsync(factory.DatabaseConnectionString, "parity-v2");
        var history = data.Users.Single(u => u.Id == session.User.Id).Events;
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var pipeline = await factory.WithDbAsync(db => V2Shadow.SnapshotAsync(db, EngineV2Options.Default));
        var evaluator = new V2Recommender();

        foreach (var (surface, count) in new[] { (Surface.Home, 10), (Surface.ForYou, 24), (Surface.Swipe, 20) })
        {
            var shadow = await factory.WithDbAsync(db =>
                V2Shadow.RecommendAsync(db, pipeline, session.User.Id, V2Recommender.ToSurface(surface), count, now, V2Recommender.SeedKey(history)));
            var offline = evaluator.RecommendDetailed(data, history, surface, count, now);
            Assert.NotEmpty(offline);
            Assert.Equal(
                shadow.Select(r => (r.Score.MediaId, r.Score.PersonalMatch, r.Exploration, r.Sources)),
                offline.Select(r => (r.Score.MediaId, r.Score.PersonalMatch, r.Exploration, r.Sources)));
            Assert.DoesNotContain(titles[18], offline.Select(r => r.Score.MediaId)); // skipped 3× → hidden on every surface
        }
    }
}
