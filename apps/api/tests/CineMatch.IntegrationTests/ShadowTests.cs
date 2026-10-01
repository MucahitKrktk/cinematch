using System.Net;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Recommendations;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CineMatch.IntegrationTests;

/// <summary>Phase 13C: V2 shadow on real requests — the user keeps V1, the comparison is stored anonymously, failures stay invisible.</summary>
[Collection(ShadowCollection.Name)]
public sealed class ShadowTests(ShadowApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static async Task<T> PollAsync<T>(Func<Task<T?>> probe, string what, int seconds = 30) where T : class
    {
        for (var i = 0; i < seconds * 20; i++)
        {
            if (await probe() is { } value) return value;
            await Task.Delay(50);
        }
        throw new Xunit.Sdk.XunitException($"timed out waiting for {what}");
    }

    private async Task<int> CountAsync(RecommendationSurface surface) => await factory.WithDbAsync(db => db.ShadowComparisons.CountAsync(s => s.Surface == surface));

    private async Task WaitForCountAsync(RecommendationSurface surface, int expected) =>
        await PollAsync(async () => await CountAsync(surface) >= expected ? "ok" : null, $"{expected} {surface} shadow comparison(s)");

    [Fact]
    public async Task The_snapshot_appears_after_the_catalog_is_seeded()
    {
        var snapshot = await PollAsync(() => Task.FromResult(factory.Services.GetRequiredService<IV2SnapshotProvider>().Current is { TitleCount: 30 } s ? s : null), "a 30-title snapshot");
        Assert.Equal(30, snapshot.TitleCount);
    }

    [Fact]
    public async Task A_home_request_leaves_an_anonymous_comparison_and_the_user_still_gets_V1()
    {
        await PollAsync(() => Task.FromResult(factory.Services.GetRequiredService<IV2SnapshotProvider>().Current is { TitleCount: 30 } s ? s : null), "a 30-title snapshot");
        var (session, _) = await _client.RegisterSessionAsync();
        var before = await CountAsync(RecommendationSurface.Home);

        var response = await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        var home = await response.ReadAsync<HomeBody>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(10, home.Recommendations.Count);

        await WaitForCountAsync(RecommendationSurface.Home, before + 1);
        var row = await factory.WithDbAsync(db => db.ShadowComparisons.AsNoTracking().Where(s => s.Surface == RecommendationSurface.Home).OrderByDescending(s => s.CreatedAtUtc).FirstAsync());

        Assert.Equal(("v1", "v2-b3"), (row.ServedVersion, row.ShadowVersion));
        Assert.Equal(10, row.K);
        Assert.InRange(row.Overlap, 0f, 1f);
        Assert.InRange((int)row.SharedCount, 0, 10);
        Assert.Equal(row.SharedCount / 10f, row.Overlap, 5);
        Assert.True(row.ServedLatencyMs > 0 && row.ShadowLatencyMs > 0);
        Assert.Equal(30, row.SnapshotTitles);
        Assert.Equal(0, row.EvidenceBucket); // a brand-new user
        Assert.InRange(row.SourcePopular, 1, 10);
        Assert.Equal(10, row.LabelNone + row.LabelEarly + row.LabelPersonalized + row.LabelStrong);
        Assert.Equal(10, row.LabelNone); // cold start: V2 shows no match at all
        Assert.NotNull(row.ServedMatchMedian);
    }

    [Fact]
    public async Task Requests_the_shadow_cannot_reproduce_are_not_compared_but_plain_ones_are()
    {
        await PollAsync(() => Task.FromResult(factory.Services.GetRequiredService<IV2SnapshotProvider>().Current is { TitleCount: 30 } s ? s : null), "a 30-title snapshot");
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;
        var swipeBefore = await CountAsync(RecommendationSurface.Swipe);
        var forYouBefore = await CountAsync(RecommendationSurface.ForYou);

        var first = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=6", token)).ReadAsync<SwipeBatchBody>();
        await WaitForCountAsync(RecommendationSurface.Swipe, swipeBefore + 1);          // plain batch: compared
        await _client.SendAuthorizedAsync(HttpMethod.Get, $"/api/v1/swipe?limit=6&exclude={first.Items[0].Media.Id}", token); // client exclusions: not comparable
        await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&page=2&pageSize=5", token);              // later page: not comparable
        await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&pageSize=8&q=a", token);                 // filtered: not comparable
        await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&pageSize=8", token);                     // unfiltered first page: compared
        await WaitForCountAsync(RecommendationSurface.ForYou, forYouBefore + 1);
        await Task.Delay(300); // anything wrongly queued would have been processed by now (single FIFO worker)

        Assert.Equal(swipeBefore + 1, await CountAsync(RecommendationSurface.Swipe));
        Assert.Equal(forYouBefore + 1, await CountAsync(RecommendationSurface.ForYou));
    }

    [Fact]
    public async Task The_snapshot_follows_the_catalog_without_disturbing_readers()
    {
        var provider = factory.Services.GetRequiredService<IV2SnapshotProvider>();
        var old = await PollAsync(() => Task.FromResult(provider.Current is { TitleCount: 30 } s ? s : null), "a 30-title snapshot");

        await factory.WithDbAsync(db => db.Database.ExecuteSqlRawAsync("UPDATE media SET updated_at_utc = now() WHERE id = (SELECT id FROM media LIMIT 1)")); // a sync touched the catalog
        provider.RequestRefresh();

        var fresh = await PollAsync(() => Task.FromResult(provider.Current is { } s && s.Version != old.Version ? s : null), "a rebuilt snapshot");
        Assert.NotSame(old, fresh);
        Assert.Equal(30, fresh.TitleCount);
        Assert.Equal(30, old.TitleCount); // the replaced snapshot was never mutated
        var (session, _) = await _client.RegisterSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken)).StatusCode);
    }

    private sealed class ThrowingSnapshots : IV2SnapshotProvider
    {
        public V2CatalogSnapshot? Current => throw new InvalidOperationException("snapshot store exploded");
        public void RequestRefresh() { }
    }

    [Fact]
    public async Task A_broken_shadow_never_reaches_the_user()
    {
        await using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IV2SnapshotProvider>();
            services.AddSingleton<IV2SnapshotProvider, ThrowingSnapshots>();
        }));
        var client = broken.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false, BaseAddress = new Uri("https://localhost") });
        var (session, _) = await client.RegisterSessionAsync();

        var response = await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        var home = await response.ReadAsync<HomeBody>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(10, home.Recommendations.Count);
        Assert.True(broken.Services.GetRequiredService<RecommendationMetrics>().Snapshot().ObserverFailures >= 1);
    }
}
