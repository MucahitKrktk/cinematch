using System.Net;
using CineMatch.Domain.Recommendations;
using CineMatch.Infrastructure.Persistence;
using CineMatch.Infrastructure.Recommendations;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CineMatch.IntegrationTests;

/// <summary>Phase 13C: what recommendation surfaces served is recorded — off the request path, minimal, bounded in time.</summary>
[Collection(ApiCollection.Name)]
public sealed class RecommendationMeasurementTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<List<RecommendationImpression>> WaitForImpressionsAsync(Guid userId, int expected, RecommendationSurface surface)
    {
        for (var i = 0; i < 100; i++)
        {
            var rows = await factory.WithDbAsync(db => db.RecommendationImpressions.AsNoTracking().Where(r => r.UserId == userId && r.Surface == surface).OrderBy(r => r.Position).ToListAsync());
            if (rows.Count >= expected) return rows;
            await Task.Delay(50);
        }
        throw new Xunit.Sdk.XunitException($"expected {expected} {surface} impressions");
    }

    [Fact]
    public async Task Home_records_one_impression_per_served_title_with_the_shown_match()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var home = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken)).ReadAsync<HomeBody>();

        var rows = await WaitForImpressionsAsync(session.User.Id, 10, RecommendationSurface.Home);

        Assert.Equal(home.Recommendations.Select((r, i) => (r.Media.Id, i + 1, r.MatchPercent)), rows.Select(r => (r.MediaId, (int)r.Position, (int)r.MatchPercent!.Value)));
        Assert.All(rows, r =>
        {
            Assert.Equal("v1", r.EngineVersion);
            Assert.Equal(0, r.CandidateSources);
            Assert.Null(r.Confidence);
            Assert.True(Math.Abs((r.ShownAtUtc - DateTime.UtcNow).TotalMinutes) < 5);
        });
    }

    [Fact]
    public async Task Swipe_and_Discover_match_sorting_record_their_own_surface_and_positions()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var token = session.AccessToken;

        var swipe = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=5", token)).ReadAsync<SwipeBatchBody>();
        var swipeRows = await WaitForImpressionsAsync(session.User.Id, swipe.Items.Count, RecommendationSurface.Swipe);
        Assert.Equal(swipe.Items.Select(c => c.Media.Id), swipeRows.Select(r => r.MediaId));
        Assert.Equal(Enumerable.Range(1, swipe.Items.Count).Select(i => (short)i), swipeRows.Select(r => r.Position));

        var page2 = await (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Match&page=2&pageSize=5", token)).ReadAsync<CatalogPageBody>();
        var forYou = await WaitForImpressionsAsync(session.User.Id, page2.Items.Count, RecommendationSurface.ForYou);
        Assert.Equal(page2.Items.Select(i => i.Media.Id), forYou.Select(r => r.MediaId));
        Assert.Equal(Enumerable.Range(6, page2.Items.Count).Select(i => (short)i), forYou.Select(r => r.Position)); // positions run across pages
    }

    [Fact]
    public async Task Guests_and_non_recommendation_surfaces_record_nothing()
    {
        var before = await factory.WithDbAsync(db => db.RecommendationImpressions.CountAsync());
        var (session, _) = await _client.RegisterSessionAsync();

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/v1/home")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/v1/catalog?sort=Match&pageSize=5")).StatusCode);   // guests never get a personal order
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/catalog?sort=Popularity&pageSize=5", session.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/library", session.AccessToken)).StatusCode);
        await Task.Delay(400); // longer than the test flush interval

        Assert.Equal(before, await factory.WithDbAsync(db => db.RecommendationImpressions.CountAsync()));
    }

    [Fact]
    public async Task Shadow_is_off_by_default_no_snapshot_is_built_and_no_comparison_is_stored()
    {
        var comparisonsBefore = await factory.WithDbAsync(db => db.ShadowComparisons.CountAsync());
        var queuedBefore = factory.Services.GetRequiredService<RecommendationMetrics>().Snapshot().ShadowQueued;
        var (session, _) = await _client.RegisterSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken)).StatusCode);
        await WaitForImpressionsAsync(session.User.Id, 10, RecommendationSurface.Home);
        await Task.Delay(300);

        Assert.Null(factory.Services.GetRequiredService<IV2SnapshotProvider>().Current);
        Assert.Equal(comparisonsBefore, await factory.WithDbAsync(db => db.ShadowComparisons.CountAsync()));
        Assert.Equal(queuedBefore, factory.Services.GetRequiredService<RecommendationMetrics>().Snapshot().ShadowQueued);
    }

    [Fact]
    public async Task Retention_removes_old_rows_in_bounded_batches_and_keeps_recent_ones()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        var mediaId = await factory.WithDbAsync(db => db.Media.Select(m => m.Id).FirstAsync());
        var now = factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await factory.WithDbAsync(async db =>
        {
            db.RecommendationImpressions.AddRange(Enumerable.Range(0, 5).Select(i => RecommendationImpression.Create(session.User.Id, mediaId, RecommendationSurface.Home, i + 1, "v1", 0, null, null, now.AddDays(-40))));
            db.RecommendationImpressions.AddRange(Enumerable.Range(0, 3).Select(i => RecommendationImpression.Create(session.User.Id, mediaId, RecommendationSurface.Home, i + 1, "v1", 0, null, null, now.AddDays(-1))));
            db.ShadowComparisons.Add(Comparison(now.AddDays(-40)));
            db.ShadowComparisons.Add(Comparison(now.AddDays(-1)));
            db.ShadowRecommendations.AddRange(Enumerable.Range(0, 3).Select(i => ShadowRecommendation.Create(session.User.Id, mediaId, RecommendationSurface.Home, i + 1, "v2-b3", 1, 0.2, 0.5, 2, now.AddDays(-40))));
            db.ShadowRecommendations.Add(ShadowRecommendation.Create(session.User.Id, mediaId, RecommendationSurface.Home, 1, "v2-b3", 1, 0.2, 0.5, 2, now.AddDays(-1)));
            db.RecommendationHealthSamples.Add(HealthSample(now.AddDays(-100)));
            db.RecommendationHealthSamples.Add(HealthSample(now.AddDays(-1)));
            return await db.SaveChangesAsync();
        });

        var retention = new RecommendationRetentionService(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new RetentionOptions { BatchSize = 2 }), factory.Services.GetRequiredService<TimeProvider>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<RecommendationRetentionService>.Instance);
        var removed = await retention.SweepAsync(default);

        Assert.Equal(new RetentionResult(Impressions: 5, ShadowComparisons: 1, ShadowRecommendations: 3, HealthSamples: 1), removed); // five old rows went in three batches of ≤ 2
        var left = await factory.WithDbAsync(db => db.RecommendationImpressions.Where(r => r.UserId == session.User.Id).CountAsync());
        Assert.Equal(3, left);
        Assert.Equal(1, await factory.WithDbAsync(db => db.ShadowComparisons.CountAsync(s => s.CreatedAtUtc > now.AddDays(-2))));
        Assert.Equal(0, (await retention.SweepAsync(default)).Total); // idempotent
    }

    [Fact]
    public async Task Impressions_leave_with_their_user()
    {
        var (session, _) = await _client.RegisterSessionAsync();
        await _client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", session.AccessToken);
        await WaitForImpressionsAsync(session.User.Id, 10, RecommendationSurface.Home);

        await factory.WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM users WHERE id = {session.User.Id}"));

        Assert.Equal(0, await factory.WithDbAsync(db => db.RecommendationImpressions.CountAsync(r => r.UserId == session.User.Id)));
    }

    [Fact]
    public async Task The_measurement_tables_hold_no_profile_snapshot_and_the_shadow_table_is_anonymous()
    {
        async Task<List<string>> Columns(string table) => await factory.WithDbAsync(async db =>
        {
            var names = new List<string>();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"SELECT column_name FROM information_schema.columns WHERE table_name = '{table}' ORDER BY column_name";
            if (command.Connection!.State != System.Data.ConnectionState.Open) await command.Connection.OpenAsync();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) names.Add(reader.GetString(0));
            return names;
        });

        Assert.Equal(
            new[] { "candidate_sources", "confidence", "engine_version", "id", "match_percent", "media_id", "position", "shown_at_utc", "surface", "user_id" },
            await Columns("recommendation_impressions"));
        var shadow = await Columns("shadow_comparisons");
        Assert.DoesNotContain("user_id", shadow);
        Assert.DoesNotContain("media_id", shadow);
        Assert.DoesNotContain("user_id", await Columns("recommendation_health_samples"));
        Assert.Equal(
            new[] { "affinity", "candidate_sources", "confidence", "engine_version", "evidence_state", "id", "media_id", "position", "shown_at_utc", "surface", "user_id" },
            await Columns("shadow_recommendations")); // what V2 would have suggested: separate from real impressions, no profile data
    }

    private static RecommendationHealthSample HealthSample(DateTime at) => RecommendationHealthSample.Create(
        at, 300, true, 0.05, (10, 0, 100, 0), (5, 0, 0, 5, 0, 0), 0, 3, 2, (30, 60, 500, 1, 0), 120);

    private static ShadowComparison Comparison(DateTime at) => ShadowComparison.Create(
        RecommendationSurface.Home, "v1", "v2-b3", k: 10, overlap: 0.4, shared: 4, rankCorrelation: 0.5, servedLatencyMs: 10, shadowLatencyMs: 12, evidenceBucket: 2,
        sources: new Dictionary<string, int>(), tail: 1, shadowConfidence: 0.6, labels: new Dictionary<string, int>(), servedMatch: (60, 70, 80), snapshotVersion: "v", snapshotTitles: 30, createdAtUtc: at);
}
