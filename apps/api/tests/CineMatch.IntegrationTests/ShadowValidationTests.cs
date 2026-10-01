using System.Net;
using CineMatch.Application.Recommendations.Analytics;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Recommendations;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CineMatch.IntegrationTests;

/// <summary>A configuration source a test can change at runtime, the way a reloaded appsettings / mounted config would.</summary>
public sealed class MutableConfiguration : IConfigurationSource
{
    public Provider Instance { get; } = new();
    public IConfigurationProvider Build(IConfigurationBuilder builder) => Instance;

    public sealed class Provider : ConfigurationProvider
    {
        public override void Set(string key, string? value)
        {
            Data[key] = value;
            OnReload();
        }
    }
}

/// <summary>Phase 13D: controlled rollout (deterministic sampling, live kill switch), shadow suggestions, outcome attribution end to end.</summary>
[Collection(ShadowCollection.Name)]
public sealed class ShadowValidationTests(ShadowApiFactory factory)
{
    private static readonly WebApplicationFactoryClientOptions ClientOptions = new() { HandleCookies = false, BaseAddress = new Uri("https://localhost") };

    private static async Task<T> PollAsync<T>(Func<Task<T?>> probe, string what, int seconds = 30) where T : class
    {
        for (var i = 0; i < seconds * 20; i++)
        {
            if (await probe() is { } value) return value;
            await Task.Delay(50);
        }
        throw new Xunit.Sdk.XunitException($"timed out waiting for {what}");
    }

    private static async Task WaitForSnapshotAsync(IServiceProvider services, bool present) =>
        await PollAsync(() => Task.FromResult(services.GetRequiredService<IV2SnapshotProvider>().Current is { TitleCount: 30 } == present ? "ok" : null), present ? "a snapshot" : "the snapshot to be released", 20);

    private static async Task<int> SuggestionCountAsync(WebApplicationFactory<Program> host, Guid user) =>
        await ScopeDb(host, db => db.ShadowRecommendations.CountAsync(s => s.UserId == user));

    private static async Task<T> ScopeDb<T>(WebApplicationFactory<Program> host, Func<CineMatch.Infrastructure.Persistence.AppDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<CineMatch.Infrastructure.Persistence.AppDbContext>());
    }

    [Fact]
    public async Task Sampling_is_per_user_a_sampled_user_is_compared_on_every_request_and_the_others_never()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Recommendations:Shadow:SampleRate", "0.5"));
        await WaitForSnapshotAsync(host.Services, present: true);
        var client = host.CreateClient(ClientOptions);

        var sessions = new List<(Guid Id, string Token, bool Sampled)>();
        while (sessions.Count(s => s.Sampled) < 2 || sessions.Count(s => !s.Sampled) < 2 || sessions.Count < 8)
        {
            var (session, _) = await client.RegisterSessionAsync();
            sessions.Add((session.User.Id, session.AccessToken, ShadowSampling.IsSampled(session.User.Id, 0.5, "shadow-v1")));
        }

        foreach (var (_, token, _) in sessions)
            for (var i = 0; i < 3; i++)
                Assert.Equal(HttpStatusCode.OK, (await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).StatusCode);

        foreach (var s in sessions.Where(s => s.Sampled))
            await PollAsync(async () => await SuggestionCountAsync(host, s.Id) >= 30 ? "done" : null, "three comparisons per sampled user");
        await Task.Delay(300);

        foreach (var s in sessions)
            Assert.Equal(s.Sampled ? 30 : 0, await SuggestionCountAsync(host, s.Id)); // 3 requests × 10 titles, or nothing at all
    }

    [Fact]
    public async Task Suggestions_pair_with_the_served_impressions_of_the_same_moment()
    {
        var client = factory.CreateApiClient();
        await WaitForSnapshotAsync(factory.Services, present: true);
        var (session, _) = await client.RegisterSessionAsync();
        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);

        var suggestions = await PollAsync(async () =>
            await factory.WithDbAsync(db => db.ShadowRecommendations.AsNoTracking().Where(s => s.UserId == session.User.Id).OrderBy(s => s.Position).ToListAsync()) is { Count: 10 } rows ? rows : null, "10 suggestions");
        var impressions = await PollAsync(async () =>
            await factory.WithDbAsync(db => db.RecommendationImpressions.AsNoTracking().Where(s => s.UserId == session.User.Id).OrderBy(s => s.Position).ToListAsync()) is { Count: 10 } rows ? rows : null, "10 impressions");

        Assert.Single(impressions.Select(i => i.ShownAtUtc).Distinct());
        Assert.Equal(impressions[0].ShownAtUtc, suggestions[0].ShownAtUtc); // the same user moment: how the two lists are compared
        Assert.All(suggestions, s => Assert.Equal(("v2-b3", RecommendationSurface.Home), (s.EngineVersion, s.Surface)));
        Assert.Equal(0, suggestions.Count(s => impressions.Any(i => i.EngineVersion == "v2-b3"))); // never mixed into real impressions
        Assert.All(suggestions, s => Assert.Equal(0, s.EvidenceState)); // a brand-new user: not enough evidence
    }

    [Fact]
    public async Task With_RecordLists_off_only_the_anonymous_comparison_is_stored()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Recommendations:Shadow:RecordLists", "false"));
        await WaitForSnapshotAsync(host.Services, present: true);
        var client = host.CreateClient(ClientOptions);
        var (session, _) = await client.RegisterSessionAsync();
        var before = await ScopeDb(host, db => db.ShadowComparisons.CountAsync());

        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await PollAsync(async () => await ScopeDb(host, db => db.ShadowComparisons.CountAsync()) > before ? "row" : null, "a comparison row");
        await Task.Delay(200);

        Assert.Equal(0, await SuggestionCountAsync(host, session.User.Id));
    }

    [Fact]
    public async Task The_kill_switch_stops_shadow_at_once_releases_the_snapshot_and_switching_back_resumes()
    {
        var config = new MutableConfiguration();
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, cfg) => cfg.Add(config)));
        await WaitForSnapshotAsync(host.Services, present: true);
        var client = host.CreateClient(ClientOptions);
        var (session, _) = await client.RegisterSessionAsync();
        var metrics = host.Services.GetRequiredService<RecommendationMetrics>();

        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await PollAsync(async () => await SuggestionCountAsync(host, session.User.Id) >= 10 ? "on" : null, "the first comparison");

        config.Instance.Set("Recommendations:Shadow:Enabled", "false"); // no restart, no redeploy
        var queuedBefore = metrics.Snapshot().ShadowQueued;
        var response = await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(queuedBefore, metrics.Snapshot().ShadowQueued);            // the very next request was not queued
        await WaitForSnapshotAsync(host.Services, present: false);              // memory goes back within moments
        await Task.Delay(300);
        Assert.Equal(10, await SuggestionCountAsync(host, session.User.Id));    // nothing new stored

        config.Instance.Set("Recommendations:Shadow:Enabled", "true");
        await WaitForSnapshotAsync(host.Services, present: true);
        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await PollAsync(async () => await SuggestionCountAsync(host, session.User.Id) >= 20 ? "resumed" : null, "shadow to resume");
    }

    [Fact]
    public async Task Impressions_can_be_switched_off_and_on_at_runtime_too()
    {
        var config = new MutableConfiguration();
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, cfg) => cfg.Add(config)));
        var client = host.CreateClient(ClientOptions);
        var (session, _) = await client.RegisterSessionAsync();

        config.Instance.Set("Recommendations:Impressions:Enabled", "false");
        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await Task.Delay(500);
        Assert.Equal(0, await ScopeDb(host, db => db.RecommendationImpressions.CountAsync(i => i.UserId == session.User.Id)));

        config.Instance.Set("Recommendations:Impressions:Enabled", "true");
        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await PollAsync(async () => await ScopeDb(host, db => db.RecommendationImpressions.CountAsync(i => i.UserId == session.User.Id)) >= 10 ? "rows" : null, "impressions after switching on");
    }

    [Fact]
    public async Task Outcomes_are_attributed_to_served_titles_and_to_shadow_suggestions_as_a_counterfactual()
    {
        var client = factory.CreateApiClient();
        await WaitForSnapshotAsync(factory.Services, present: true);
        var (session, _) = await client.RegisterSessionAsync();
        var token = session.AccessToken;
        async Task Like(Guid mediaId) => Assert.Equal(HttpStatusCode.OK,
            (await client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", token, new { mediaId, action = "Like", source = "Home" })).StatusCode);

        // A first list, some likes (so the two engines have a taste to disagree about), then the list we attribute.
        var first = await (await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeBody>();
        foreach (var r in first.Recommendations.Take(6)) await Like(r.Media.Id);
        await Task.Delay(50);
        var home = await (await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token)).ReadAsync<HomeBody>();
        var servedIds = home.Recommendations.Select(r => r.Media.Id).ToList();

        var moment = await PollAsync(async () =>
        {
            var moments = await factory.WithDbAsync(db => db.RecommendationImpressions.Where(i => i.UserId == session.User.Id).Select(i => i.ShownAtUtc).Distinct().ToListAsync());
            return moments.Count >= 2 ? (object)moments.Max() : null; // both lists written: the second one is the latest
        }, "the impressions of both lists");
        var latest = (DateTime)moment;
        var suggestions = await PollAsync(async () =>
            await factory.WithDbAsync(db => db.ShadowRecommendations.AsNoTracking().Where(s => s.UserId == session.User.Id && s.ShownAtUtc == latest).OrderBy(s => s.Position).ToListAsync()) is { Count: 10 } rows
                ? rows.Select(r => r.MediaId).ToList() : null, "10 suggestions for the second list");

        var liked = new[] { servedIds[0], suggestions[0] }.Distinct().ToList();
        foreach (var id in liked) await Like(id);

        var now = DateTime.UtcNow;
        var data = await factory.WithDbAsync(db => RecommendationAnalyticsLoader.LoadAsync(
            db, now.AddMinutes(-10), now.AddMinutes(1), new TrafficFilter([]), TimeSpan.FromHours(24), TimeSpan.FromDays(30), default));
        var report = OutcomeAttribution.Build(
            data.Served.Where(i => i.UserId == session.User.Id && i.ShownAtUtc == latest).ToList(), data.Shadow.Where(i => i.UserId == session.User.Id && i.ShownAtUtc == latest).ToList(),
            data.Interactions.Where(e => e.UserId == session.User.Id).ToList(), TimeSpan.FromHours(24), now.AddDays(3), minSample: 1);

        OutcomeGroup Group(string engine, string subset) => report.Groups.Single(g => g.Engine == engine && g.Subset == subset && g.Surface == "Home");
        var v2Only = suggestions.Except(servedIds).ToHashSet();
        Assert.Equal(1, report.PairedMoments);
        Assert.Equal(10, Group("v1", "all").Eligible);
        Assert.Equal(liked.Count(servedIds.Contains), Group("v1", "all").Liked.Count);                 // exposure outcomes of what was shown
        Assert.Equal(liked.Count(suggestions.Contains), Group("v2-b3", "paired-moments").Liked.Count);  // what V2 would have suggested, engaged with anyway
        Assert.Equal(liked.Count(v2Only.Contains), Group("v2-b3", "only").Liked.Count);
        Assert.True(Group("v1", "all").Exposed);
        Assert.False(Group("v2-b3", "paired-moments").Exposed);                                        // a counterfactual diagnostic, not a click-through rate
        Assert.InRange(Group("v1", "all").HoursToFirstOutcome.P50 ?? 0, 0, 0.1);                       // the likes came within moments of the list
        Assert.Equal(0, report.ServedItemsBeforeImpression);                                           // Home hides what was already liked
    }

    [Fact]
    public async Task The_default_traffic_filter_leaves_out_test_accounts_and_counts_them_without_naming_them()
    {
        var client = factory.CreateApiClient();
        var (session, _) = await client.RegisterSessionAsync(); // an @example.com account
        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await PollAsync(async () => await factory.WithDbAsync(db => db.RecommendationImpressions.CountAsync(i => i.UserId == session.User.Id)) >= 10 ? "rows" : null, "impressions");

        var now = DateTime.UtcNow;
        var filtered = await factory.WithDbAsync(db => RecommendationAnalyticsLoader.LoadAsync(db, now.AddMinutes(-10), now.AddMinutes(1), TrafficFilter.Default, TimeSpan.FromHours(24), TimeSpan.FromDays(30), default));
        Assert.DoesNotContain(filtered.Served, i => i.UserId == session.User.Id);
        Assert.True(filtered.ExcludedTestUsers >= 1);
    }

    [Fact]
    public async Task Request_rate_outliers_are_left_out_as_bots()
    {
        var client = factory.CreateApiClient();
        var (session, _) = await client.RegisterSessionAsync();
        var mediaId = await factory.WithDbAsync(db => db.Media.Select(m => m.Id).FirstAsync());
        var hour = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        await factory.WithDbAsync(async db =>
        {
            db.RecommendationImpressions.AddRange(Enumerable.Range(0, 120).Select(i =>
                RecommendationImpression.Create(session.User.Id, mediaId, RecommendationSurface.Home, 1, "v1", 0, null, null, hour.AddSeconds(i * 20))));
            return await db.SaveChangesAsync();
        });

        var data = await factory.WithDbAsync(db => RecommendationAnalyticsLoader.LoadAsync(db, hour.AddMinutes(-1), hour.AddHours(2), new TrafficFilter([], MaxListsPerHour: 100), TimeSpan.FromHours(24), TimeSpan.FromDays(30), default));
        Assert.Equal(1, data.ExcludedBotUsers);
        Assert.DoesNotContain(data.Served, i => i.UserId == session.User.Id);
    }

    [Fact]
    public async Task A_health_sample_is_persisted_with_the_counters_since_the_previous_one()
    {
        var client = factory.CreateApiClient();
        await WaitForSnapshotAsync(factory.Services, present: true);
        var health = factory.Services.GetRequiredService<RecommendationHealthService>();
        await health.SampleOnceAsync(default); // move the baseline
        var (session, _) = await client.RegisterSessionAsync();
        await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await PollAsync(async () => await SuggestionCountAsync(factory, session.User.Id) >= 10 ? "done" : null, "the comparison");
        await Task.Delay(300);

        var sample = await health.SampleOnceAsync(default);

        Assert.NotNull(sample);
        Assert.True(sample.ShadowEnabled);
        Assert.Equal(1, sample.ShadowQueued);
        Assert.Equal(1, sample.ShadowCompleted);
        Assert.Equal((0, 0, 0), (sample.ShadowDropped, sample.ShadowFailures, sample.ObserverFailures));
        Assert.True(sample.ImpressionRowsWritten >= 10);
        Assert.Equal(30, sample.SnapshotTitles);
        Assert.True(sample.ManagedMemoryMegabytes > 1);
        Assert.True(await factory.WithDbAsync(db => db.RecommendationHealthSamples.AnyAsync(s => s.Id == sample.Id)));
    }
}
