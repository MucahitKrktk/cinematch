using System.Diagnostics;
using System.Net;
using System.Text.Json;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Application.Catalog;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CineMatch.IntegrationTests.Infrastructure.FakeCatalogProvider;

namespace CineMatch.IntegrationTests;

/// <summary>Sync pipeline against a scripted provider. Tests run sequentially in one collection and share one database.</summary>
[Collection(CatalogCollection.Name)]
public sealed class CatalogSyncTests(CatalogApiFactory factory) : IAsyncLifetime
{
    private readonly FakeCatalogProvider _provider = factory.Provider;

    public async Task InitializeAsync()
    {
        _provider.Reset();
        // Every test starts from an empty catalog so counts are exact.
        await factory.WithDbAsync(async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "TRUNCATE media, genres, people, catalog_sync_runs, users RESTART IDENTITY CASCADE");
            return 0;
        });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>movies: 3 pages × 20, tv: 2 pages × 10, trending: overlaps both + an adult title (80 unique titles).</summary>
    private void ScriptStandardCatalog(Func<int, string?>? titleOf = null)
    {
        _provider.Pools.AddRange([new("movies", 5), new("tv", 2), new("trending", 1)]);
        for (var page = 1; page <= 3; page++)
            _provider.SetPage("movies", page, totalPages: 3,
                [.. Enumerable.Range((page - 1) * 20, 20).Select(n => Item(n, title: titleOf?.Invoke(n)))]);
        for (var page = 1; page <= 2; page++)
            _provider.SetPage("tv", page, totalPages: 2,
                [.. Enumerable.Range(1000 + (page - 1) * 10, 10).Select(n => Item(n, MediaType.TvShow))]);
        _provider.SetPage("trending", 1, 1,
            [.. Enumerable.Range(0, 5).Select(n => Item(n)), Item(1001, MediaType.TvShow), Item(5000, adult: true)]);
    }

    [Fact]
    public async Task Initial_sync_imports_movies_and_tv_across_pages_without_duplicates()
    {
        ScriptStandardCatalog();

        var result = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(CatalogSyncStatus.Succeeded, result.Status);
        Assert.Equal(80, result.Inserted);
        Assert.Equal(0, result.Updated);
        Assert.Equal(7, result.Skipped); // 6 duplicates across pools + 1 adult title
        Assert.Equal(6, result.PagesProcessed);
        Assert.DoesNotContain(("movies", 4), _provider.PageCalls); // stopped at the provider's last page

        var (movies, tv, genres, externalIds) = await factory.WithDbAsync(async db => (
            await db.Media.CountAsync(m => m.Type == MediaType.Movie),
            await db.Media.CountAsync(m => m.Type == MediaType.TvShow),
            await db.Genres.CountAsync(),
            await db.Media.SelectMany(m => m.ExternalIds).CountAsync()));
        Assert.Equal((60, 20), (movies, tv));
        Assert.Equal(8, genres); // reused, never duplicated
        Assert.Equal(80, externalIds);

        var run = await factory.WithDbAsync(db => db.CatalogSyncRuns.SingleAsync());
        Assert.Equal(CatalogSyncStatus.Succeeded, run.Status);
        Assert.NotNull(run.CompletedAtUtc);
    }

    [Fact]
    public async Task Rerun_is_idempotent_updates_metadata_and_keeps_user_interactions()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        var client = factory.CreateApiClient();
        var (session, _) = await client.RegisterSessionAsync();
        var mediaId = await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:7")).Select(m => m.Id).SingleAsync());
        await client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", session.AccessToken,
            new { mediaId, action = "Like", source = "Swipe" });

        _provider.Reset();
        ScriptStandardCatalog(n => n == 7 ? "Renamed Title" : null);
        var result = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        Assert.Equal(0, result!.Inserted);
        Assert.Equal(80, result.Updated);
        var media = await factory.WithDbAsync(db => db.Media.SingleAsync(m => m.Id == mediaId));
        Assert.Equal("Renamed Title", media.Title);
        Assert.Equal(80, await factory.WithDbAsync(db => db.Media.CountAsync()));
        var userId = session.User.Id;
        var interaction = await factory.WithDbAsync(db => db.UserMediaInteractions.SingleAsync(i => i.UserId == userId));
        Assert.Equal((mediaId, Reaction.Like), (interaction.MediaId, interaction.Reaction));
    }

    [Fact]
    public async Task Widening_the_pools_later_grows_the_catalog_in_place_without_duplicates_or_lost_state()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        var before = await factory.WithDbAsync(db => db.Media.ToDictionaryAsync(m => m.Title, m => m.Id));
        var client = factory.CreateApiClient();
        var (session, _) = await client.RegisterSessionAsync();
        var liked = before["Film 3"];
        await client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/interactions", session.AccessToken, new { mediaId = liked, action = "Like", source = "Swipe" });
        // An enriched title: its details must survive a discovery pass that only has list data.
        _provider.SetDetails("movie:5", () => Item(5, complete: true, tagline: "Full details", runtime: 111));
        await factory.Sync.RunEnrichmentAsync(CancellationToken.None);

        // The next run has the same classic pools plus Discover slices: one overlaps existing titles (and repeats one inside itself),
        // another is entirely new, and a third page contains an unusable item the provider already filtered out (nothing to write).
        _provider.Reset();
        ScriptStandardCatalog();
        _provider.Pools.AddRange([new("discover-movie;year=2001", 3), new("discover-tv;lang=tr", 2)]);
        _provider.SetPage("discover-movie;year=2001", 1, 2, [.. Enumerable.Range(10, 20).Select(n => Item(n))]); // 10..29: all already known
        _provider.SetPage("discover-movie;year=2001", 2, 2, [.. Enumerable.Range(2000, 30).Select(n => Item(n)), Item(2000)]); // 30 new, one repeated
        _provider.SetPage("discover-tv;lang=tr", 1, 1, [.. Enumerable.Range(3000, 15).Select(n => Item(n, MediaType.TvShow)), Item(5, MediaType.Movie)]);
        var result = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        Assert.Equal(CatalogSyncStatus.Succeeded, result!.Status);
        Assert.Equal(30 + 15, result.Inserted); // only what is new
        Assert.Equal(80 + 45, await factory.WithDbAsync(db => db.Media.CountAsync()));
        Assert.Equal(125, await factory.WithDbAsync(db => db.Media.SelectMany(m => m.ExternalIds).Select(e => e.ExternalId).Distinct().CountAsync())); // one external id per title
        var after = await factory.WithDbAsync(db => db.Media.Where(m => before.Values.Contains(m.Id)).ToDictionaryAsync(m => m.Title, m => m.Id));
        Assert.Equal(before.OrderBy(kv => kv.Key), after.OrderBy(kv => kv.Key)); // every existing title kept its identity
        var interaction = await factory.WithDbAsync(db => db.UserMediaInteractions.SingleAsync(i => i.UserId == session.User.Id));
        Assert.Equal((liked, Reaction.Like), (interaction.MediaId, interaction.Reaction));
        var enriched = await factory.WithDbAsync(db => db.Media.SingleAsync(m => m.Title == "Film 5"));
        Assert.Equal("Full details", enriched.Tagline); // list data never erases what enrichment stored
        Assert.Equal(111, enriched.RuntimeMinutes);
        Assert.Empty(_provider.DetailCalls); // discovery fetched no details: enrichment stays staged and on demand
    }

    [Fact]
    public async Task Partial_provider_failure_keeps_the_rest_of_the_run()
    {
        ScriptStandardCatalog();
        _provider.FailPage("movies", 2, new HttpRequestException("TMDB 503 after retries"));

        var result = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        Assert.Equal(CatalogSyncStatus.PartiallyFailed, result!.Status);
        Assert.Equal(1, result.Failures);
        Assert.Equal(60, await factory.WithDbAsync(db => db.Media.CountAsync())); // 80 minus the failed page
        var run = await factory.WithDbAsync(db => db.CatalogSyncRuns.SingleAsync());
        Assert.Contains("movies page 2", run.LastError);
    }

    [Fact]
    public async Task Provider_timeouts_are_unit_failures_not_run_aborts()
    {
        ScriptStandardCatalog();
        // What HttpClient throws when its Timeout elapses: an OperationCanceledException nobody asked for.
        _provider.FailPage("movies", 2, new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout"));
        var discovery = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        Assert.Equal(CatalogSyncStatus.PartiallyFailed, discovery!.Status);
        Assert.Equal(60, await factory.WithDbAsync(db => db.Media.CountAsync()));

        foreach (var n in Enumerable.Range(0, 60))
            _provider.SetDetails($"movie:{n}", () => n == 3 ? throw new TaskCanceledException("HttpClient.Timeout") : Item(n, complete: true, tagline: $"Tagline {n}", runtime: 100 + n));
        var enrichment = await factory.Sync.RunEnrichmentAsync(CancellationToken.None);

        Assert.Equal(CatalogSyncStatus.PartiallyFailed, enrichment!.Status);
        Assert.Equal(1, enrichment.Failures);
        Assert.True(enrichment.Updated > 0);
    }

    [Fact]
    public async Task Run_stops_after_consecutive_failures_and_on_fatal_provider_errors()
    {
        _provider.Pools.Add(new("movies", 10));
        for (var page = 1; page <= 10; page++) _provider.FailPage("movies", page, new HttpRequestException("down"));

        var down = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        Assert.Equal(CatalogSyncStatus.Failed, down!.Status);
        Assert.Equal(3, _provider.PageCalls.Count); // MaxConsecutiveFailures

        _provider.Reset();
        _provider.Pools.AddRange([new("movies", 2), new("tv", 2)]);
        _provider.FailPage("movies", 1, new CatalogProviderException("TMDB rejected the configured credentials (401).", isFatal: true));
        var fatal = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        Assert.Equal(CatalogSyncStatus.Failed, fatal!.Status);
        Assert.Single(_provider.PageCalls);
    }

    [Fact]
    public async Task Concurrent_runs_are_prevented_by_the_distributed_lock()
    {
        ScriptStandardCatalog();
        _provider.PageDelay = TimeSpan.FromMilliseconds(150);

        var results = await Task.WhenAll(
            factory.Sync.RunDiscoveryAsync(CancellationToken.None),
            factory.Sync.RunDiscoveryAsync(CancellationToken.None));

        Assert.Single(results, r => r is not null);
        Assert.Equal(80, await factory.WithDbAsync(db => db.Media.CountAsync()));
    }

    [Fact]
    public async Task Cancellation_is_recorded_and_the_next_run_resumes_idempotently()
    {
        ScriptStandardCatalog();
        _provider.PageDelay = TimeSpan.FromMilliseconds(200);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        var cancelled = await factory.Sync.RunDiscoveryAsync(cts.Token);
        Assert.Equal(CatalogSyncStatus.Cancelled, cancelled!.Status);

        _provider.PageDelay = TimeSpan.Zero;
        var resumed = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        Assert.Equal(CatalogSyncStatus.Succeeded, resumed!.Status);
        Assert.Equal(80, await factory.WithDbAsync(db => db.Media.CountAsync()));
    }

    [Fact]
    public async Task Details_from_another_provider_are_refreshed_by_the_active_one()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        foreach (var n in Enumerable.Range(0, 60))
            _provider.SetDetails($"movie:{n}", () => Item(n, complete: true, tagline: $"Tagline {n}", runtime: 100 + n));
        for (var i = 0; i < 5 && await factory.Sync.RunEnrichmentAsync(CancellationToken.None) is not null; i++) { }
        Assert.Null(await factory.Sync.RunEnrichmentAsync(CancellationToken.None)); // everything current

        // A title whose details came from the development catalog (fresh timestamp, other provider).
        var id = await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:7")).Select(m => m.Id).SingleAsync());
        await factory.WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE media SET details_provider = 'development', tagline = 'old' WHERE id = {id}"));
        _provider.DetailCalls.Clear();

        var run = await factory.Sync.RunEnrichmentAsync(CancellationToken.None);

        Assert.Equal(CatalogSyncStatus.Succeeded, run!.Status);
        Assert.Equal(["movie:7"], _provider.DetailCalls);
        var media = await factory.WithDbAsync(db => db.Media.SingleAsync(m => m.Id == id));
        Assert.Equal(("Tagline 7", FakeCatalogProvider.ProviderName), (media.Tagline, media.DetailsProvider));
    }

    [Fact]
    public async Task Enrichment_serves_requested_titles_first_and_discovery_never_erases_details()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        var credits = new[] { new ProviderCredit(new ProviderPerson("525", "Christopher Nolan", null), CreditRole.Director, null) };
        foreach (var n in Enumerable.Range(0, 60))
            _provider.SetDetails($"movie:{n}", () => Item(n, complete: true, tagline: $"Tagline {n}", runtime: 100 + n, credits: credits));
        _provider.SetDetails("movie:59", () => null); // gone from the provider

        // A low-popularity title explicitly requested (e.g. by a future Movie Detail page) goes first.
        var requestedId = await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:58")).Select(m => m.Id).SingleAsync());
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<ICatalogEnrichmentRequests>().RequestAsync(requestedId, CancellationToken.None));

        var enrichment = await factory.Sync.RunEnrichmentAsync(CancellationToken.None);
        var lastError = await factory.WithDbAsync(db => db.CatalogSyncRuns.Where(r => r.Kind == CatalogSyncKind.Enrichment).Select(r => r.LastError).SingleAsync());
        Assert.True(enrichment!.Status == CatalogSyncStatus.Succeeded, lastError);

        Assert.Equal("movie:58", _provider.DetailCalls.First());
        Assert.Equal(CatalogSyncStatus.Succeeded, enrichment!.Status);
        var requested = await factory.WithDbAsync(db => db.Media.Include(m => m.Credits).ThenInclude(c => c.Person).SingleAsync(m => m.Id == requestedId));
        Assert.Equal(("Tagline 58", 158), (requested.Tagline, requested.RuntimeMinutes));
        Assert.Null(requested.EnrichmentRequestedAtUtc);
        Assert.NotNull(requested.DetailsSyncedAtUtc);
        Assert.Equal("Christopher Nolan", Assert.Single(requested.Credits).Person.Name);

        // Rediscovery (partial data) keeps the enriched fields.
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        var after = await factory.WithDbAsync(db => db.Media.SingleAsync(m => m.Id == requestedId));
        Assert.Equal(("Tagline 58", 158), (after.Tagline, after.RuntimeMinutes));
        Assert.Equal(1, await factory.WithDbAsync(db => db.People.CountAsync())); // people reused across titles
    }

    [Fact]
    public async Task Enrichment_stores_what_people_also_liked_for_titles_in_the_catalog_and_follows_its_changes()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        var similar = new[] { "movie:5", "movie:99999", "movie:0", "movie:3" }; // unknown to the catalog, and the title itself
        _provider.SetDetails("movie:0", () => Item(0, complete: true, similar: similar));

        async Task<List<string>> StoredAsync()
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var id = await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:0")).Select(m => m.Id).SingleAsync());
                await scope.ServiceProvider.GetRequiredService<ICatalogEnrichmentRequests>().RequestAsync(id, CancellationToken.None);
            }
            await factory.Sync.RunEnrichmentAsync(CancellationToken.None);
            return await factory.WithDbAsync(db => (
                from s in db.MediaSimilars
                orderby s.Rank
                select s.Rank + ":" + db.Media.Where(m => m.Id == s.SimilarId).SelectMany(m => m.ExternalIds).Select(e => e.ExternalId).First()).ToListAsync());
        }

        Assert.Equal(["1:movie:5", "2:movie:3"], await StoredAsync());
        similar = ["movie:3", "movie:7"];
        Assert.Equal(["1:movie:3", "2:movie:7"], await StoredAsync());

        // Every title that was asked for is done: the backfill does not ask again for lists that came back empty or missing.
        for (var i = 0; i < 20 && await factory.Sync.RunEnrichmentAsync(CancellationToken.None) is not null; i++) { }
        Assert.Null(await factory.Sync.RunEnrichmentAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Cross_referenced_titles_merge_instead_of_duplicating()
    {
        // A title first imported by the development catalog, cross-referenced to TMDB.
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<CatalogBatchWriter>().WriteAsync("development",
                [Item(1, title: "Interstellar", complete: true, tagline: "Legacy tagline") with
                {
                    ExternalId = "interstellar",
                    CrossReferences = [new ExternalMediaRef("tmdb", "movie:1")],
                }],
                CancellationToken.None);

        _provider.Pools.Add(new("movies", 1));
        _provider.SetPage("movies", 1, 1, Item(1, title: "Interstellar"));
        var result = await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        Assert.Equal((0, 1), (result!.Inserted, result.Updated));
        var media = await factory.WithDbAsync(db => db.Media.Include(m => m.ExternalIds).SingleAsync());
        Assert.Equal(["development:interstellar", "tmdb:movie:1"], media.ExternalIds.Select(e => $"{e.Provider}:{e.ExternalId}").Order());
        Assert.Equal("Legacy tagline", media.Tagline);
    }

    [Fact]
    public async Task Home_onboarding_and_swipe_work_on_a_larger_synced_catalog()
    {
        _provider.Pools.AddRange([new("movies", 10), new("tv", 5)]);
        for (var page = 1; page <= 10; page++)
            _provider.SetPage("movies", page, 10, [.. Enumerable.Range((page - 1) * 20, 20).Select(n => Item(n))]);
        for (var page = 1; page <= 5; page++)
            _provider.SetPage("tv", page, 5, [.. Enumerable.Range(1000 + (page - 1) * 20, 20).Select(n => Item(n, MediaType.TvShow))]);
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        Assert.Equal(300, await factory.WithDbAsync(db => db.Media.CountAsync()));

        var client = factory.CreateApiClient();
        var (session, _) = await client.RegisterSessionAsync();
        var token = session.AccessToken;

        var catalog = await (await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/onboarding/catalog", token)).ReadAsync<List<MediaBody>>();
        Assert.Equal(36, catalog.Count);
        Assert.All(catalog, m => Assert.StartsWith("https://image.tmdb.org/t/p/w500/poster", m.PosterUrl));
        await client.SendAuthorizedAsync(HttpMethod.Post, "/api/v1/onboarding/complete", token,
            new { selections = catalog.Take(4).Select(m => new { mediaId = m.Id, preference = "Like" }) });

        var home = await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token);
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        using var homeJson = JsonDocument.Parse(await home.Content.ReadAsStringAsync());
        Assert.Equal(10, homeJson.RootElement.GetProperty("trending").GetArrayLength());
        Assert.Equal(10, homeJson.RootElement.GetProperty("recommendations").GetArrayLength());
        Assert.StartsWith("https://image.tmdb.org/t/p/w780/", homeJson.RootElement.GetProperty("collections")[0].GetProperty("imageUrl").GetString());

        var first = await (await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=20", token)).ReadAsync<SwipeBatchBody>();
        var second = await (await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/swipe?limit=20", token)).ReadAsync<SwipeBatchBody>();
        Assert.Equal(20, first.Items.Count);
        Assert.Equal(first.Items.Select(i => (i.Media.Id, i.MatchPercent)), second.Items.Select(i => (i.Media.Id, i.MatchPercent)));
        Assert.DoesNotContain(first.Items, i => catalog.Take(4).Any(c => c.Id == i.Media.Id));
        Assert.All(first.Items.GroupBy(i => i.Media.Genres[0]), g => Assert.True(g.Count() <= 3));
        Assert.Contains(first.Items, i => i.Reason.Kind == "Exploration");
    }

    [Fact]
    public async Task Health_endpoint_reports_catalog_sync_status()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);

        var response = await factory.CreateApiClient().GetAsync("/health");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var catalog = json.RootElement.GetProperty("checks").GetProperty("catalog");

        Assert.Equal("Healthy", catalog.GetProperty("status").GetString());
        var data = catalog.GetProperty("data");
        Assert.Equal("tmdb", data.GetProperty("provider").GetString());
        Assert.Equal(80, data.GetProperty("totalMedia").GetInt32());
        Assert.Equal(20, data.GetProperty("tvShows").GetInt32());
        Assert.Equal(80, data.GetProperty("pendingEnrichment").GetInt32());
        Assert.Equal("Succeeded", data.GetProperty("lastDiscovery").GetProperty("status").GetString());
        Assert.DoesNotContain("Bearer", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Opening_a_never_enriched_title_fetches_details_immediately()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        _provider.SetDetails("movie:3", () => Item(3, complete: true, tagline: "Fresh tagline", runtime: 123));
        var id = await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:3")).Select(m => m.Id).SingleAsync());

        var detail = await (await factory.CreateApiClient().GetAsync($"/api/v1/media/{id}")).ReadAsync<DetailBody>();

        Assert.True(detail.DetailsComplete);
        Assert.Equal(("Fresh tagline", 123), (detail.Tagline, detail.RuntimeMinutes));
        Assert.Null(await factory.WithDbAsync(db => db.Media.Where(m => m.Id == id).Select(m => m.EnrichmentRequestedAtUtc).SingleAsync()));
    }

    [Theory]
    [InlineData(false)] // provider throws
    [InlineData(true)] // provider slower than the immediate-enrichment budget
    public async Task Detail_still_renders_stored_data_when_the_provider_is_unavailable(bool slow)
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        if (slow) _provider.DetailDelay = TimeSpan.FromSeconds(10);
        else _provider.SetDetails("movie:4", () => throw new HttpRequestException("TMDB down"));
        var id = await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:4")).Select(m => m.Id).SingleAsync());

        var started = DateTime.UtcNow;
        var response = await factory.CreateApiClient().GetAsync($"/api/v1/media/{id}");
        var elapsed = DateTime.UtcNow - started;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(elapsed < TimeSpan.FromSeconds(6), $"took {elapsed}");
        var detail = await response.ReadAsync<DetailBody>();
        Assert.False(detail.DetailsComplete);
        Assert.Equal("Film 4", detail.Title);
        Assert.Equal("Overview 4", detail.Overview);
        Assert.NotNull(await factory.WithDbAsync(db => db.Media.Where(m => m.Id == id).Select(m => m.EnrichmentRequestedAtUtc).SingleAsync()));
    }

    [Fact]
    public async Task After_a_provider_failure_details_open_without_waiting_and_background_enrichment_completes_them()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("Catalog:Sync:ImmediateEnrichmentCooldown", "00:01:00"));
        var client = host.CreateClient();
        async Task<Guid> IdOf(string externalId) =>
            await factory.WithDbAsync(db => db.Media.Where(m => m.ExternalIds.Any(e => e.ExternalId == externalId)).Select(m => m.Id).SingleAsync());
        foreach (var n in new[] { 4, 5, 6 }) _provider.SetDetails($"movie:{n}", () => throw new HttpRequestException("TMDB down"));
        _provider.DetailCalls.Clear();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/media/{await IdOf("movie:4")}")).StatusCode);
        Assert.Single(_provider.DetailCalls); // tried once and failed: on-demand fetches pause

        var started = Stopwatch.StartNew();
        var second = await client.GetAsync($"/api/v1/media/{await IdOf("movie:5")}");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(1), $"took {started.Elapsed}");
        Assert.Single(_provider.DetailCalls); // stored data served, provider not awaited
        Assert.False((await second.ReadAsync<DetailBody>()).DetailsComplete);

        // Provider back: background enrichment completes the flagged titles.
        foreach (var n in new[] { 4, 5 }) _provider.SetDetails($"movie:{n}", () => Item(n, complete: true, tagline: $"Tagline {n}", runtime: 100 + n));
        await host.Services.GetRequiredService<ICatalogSyncService>().RunEnrichmentAsync(CancellationToken.None);
        var completed = await factory.WithDbAsync(db => db.Media
            .Where(m => m.ExternalIds.Any(e => e.ExternalId == "movie:4" || e.ExternalId == "movie:5"))
            .Select(m => m.Tagline).ToListAsync());
        Assert.Equal(["Tagline 4", "Tagline 5"], completed.Order());

        // After the cooldown a detail request tries the provider again.
        _provider.DetailCalls.Clear();
        factory.Clock.Shift(TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1));
        try
        {
            await client.GetAsync($"/api/v1/media/{await IdOf("movie:6")}");
            Assert.Contains("movie:6", _provider.DetailCalls);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    private Task<List<(int Rank, string ExternalId, string Provider, double? Score)>> TrendListAsync(TrendWindow window, TrendScope scope) =>
        factory.WithDbAsync(async db => (await db.MediaTrends
                .Where(t => t.Window == window && t.Scope == scope)
                .OrderBy(t => t.Rank)
                .Select(t => new { t.Rank, ExternalId = t.Media.ExternalIds.Select(e => e.ExternalId).First(), t.Provider, t.ProviderScore })
                .ToListAsync())
            .Select(t => (t.Rank, t.ExternalId, t.Provider, t.ProviderScore)).ToList());

    [Fact]
    public async Task Trend_lists_are_imported_in_provider_order_and_new_titles_join_the_catalog()
    {
        _provider.Trends.Add(new TrendPool(TrendWindow.Day, TrendScope.All, new CatalogPool("trending-all-day", 3)));
        _provider.SetPage("trending-all-day", 1, 2, Item(3, popularity: 900), Item(5000, adult: true), Item(2000, popularity: 850), Item(3, popularity: 900));
        _provider.SetPage("trending-all-day", 2, 2, Item(1001, MediaType.TvShow, popularity: 700));
        Assert.True(await factory.Sync.IsTrendsDueAsync(CancellationToken.None));

        var result = await factory.Sync.RunTrendsAsync(CancellationToken.None);

        Assert.Equal(CatalogSyncStatus.Succeeded, result!.Status);
        Assert.Equal(3, result.Inserted); // trending titles the catalog did not hold yet
        Assert.DoesNotContain(("trending-all-day", 3), _provider.PageCalls); // stopped at the provider's last page
        Assert.Equal(
            [(1, "movie:3", "tmdb", 900d), (2, "movie:2000", "tmdb", 850d), (3, "tv:1001", "tmdb", 700d)],
            (await TrendListAsync(TrendWindow.Day, TrendScope.All)).Select(t => (t.Rank, t.ExternalId, t.Provider, t.Score!.Value)));
        Assert.Empty(await TrendListAsync(TrendWindow.Week, TrendScope.All));

        Assert.False(await factory.Sync.IsTrendsDueAsync(CancellationToken.None));
        factory.Clock.Shift(TimeSpan.FromHours(6) + TimeSpan.FromMinutes(1));
        try
        {
            Assert.True(await factory.Sync.IsTrendsDueAsync(CancellationToken.None));
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task A_partially_fetched_list_keeps_the_previous_snapshot_and_a_complete_one_replaces_it_whole()
    {
        _provider.Trends.Add(new TrendPool(TrendWindow.Week, TrendScope.Movie, new CatalogPool("trending-movie-week", 2)));
        _provider.SetPage("trending-movie-week", 1, 2, Item(1), Item(2));
        _provider.SetPage("trending-movie-week", 2, 2, Item(3), Item(4));
        await factory.Sync.RunTrendsAsync(CancellationToken.None);
        var first = await TrendListAsync(TrendWindow.Week, TrendScope.Movie);
        Assert.Equal(["movie:1", "movie:2", "movie:3", "movie:4"], first.Select(t => t.ExternalId));

        // Page 2 fails: showing a half list would put wrong ranks on screen, so the old list stays.
        _provider.SetPage("trending-movie-week", 1, 2, Item(4), Item(3));
        _provider.FailPage("trending-movie-week", 2, new HttpRequestException("TMDB down"));
        var failed = await factory.Sync.RunTrendsAsync(CancellationToken.None);
        Assert.Equal(CatalogSyncStatus.PartiallyFailed, failed!.Status);
        Assert.Equal(first, await TrendListAsync(TrendWindow.Week, TrendScope.Movie));

        // A complete, shorter list replaces the old one entirely (no leftover ranks).
        _provider.SetPage("trending-movie-week", 1, 1, Item(4), Item(3));
        await factory.Sync.RunTrendsAsync(CancellationToken.None);
        Assert.Equal([(1, "movie:4"), (2, "movie:3")], (await TrendListAsync(TrendWindow.Week, TrendScope.Movie)).Select(t => (t.Rank, t.ExternalId)));
    }

    [Fact]
    public async Task Home_trending_row_is_the_weekly_trend_list_with_popularity_only_as_a_fallback()
    {
        ScriptStandardCatalog();
        await factory.Sync.RunDiscoveryAsync(CancellationToken.None);
        var client = factory.CreateApiClient();
        Dictionary<Guid, string> byExternalId = []; // media id → provider id, refreshed per call (trends add titles)
        async Task<(List<(int Rank, string ExternalId)> Trending, JsonElement Recommendations)> HomeAsync(string? token = null)
        {
            var response = token is null ? await client.GetAsync("/api/v1/home") : await client.SendAuthorizedAsync(HttpMethod.Get, "/api/v1/home", token);
            var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            byExternalId = await factory.WithDbAsync(db => db.Media
                .SelectMany(m => m.ExternalIds.Select(e => new { e.ExternalId, m.Id })).ToDictionaryAsync(x => x.Id, x => x.ExternalId));
            var trending = json.GetProperty("trending").EnumerateArray()
                .Select(t => (t.GetProperty("rank").GetInt32(), byExternalId[t.GetProperty("media").GetProperty("id").GetGuid()])).ToList();
            return (trending, json.GetProperty("recommendations"));
        }

        // No trend list imported yet: the most popular titles stand in.
        var fallback = (await HomeAsync()).Trending;
        Assert.Equal(Enumerable.Range(0, 10).Select(n => (n + 1, $"movie:{n}")), fallback);

        // The weekly list (not the daily one, not popularity) with the provider's ranks — the Trends screen's source.
        _provider.Trends.Add(new TrendPool(TrendWindow.Day, TrendScope.All, new CatalogPool("trending-all-day", 1)));
        _provider.Trends.Add(new TrendPool(TrendWindow.Week, TrendScope.All, new CatalogPool("trending-all-week", 1)));
        _provider.SetPage("trending-all-day", 1, 1, Item(1), Item(2));
        _provider.SetPage("trending-all-week", 1, 1, Item(42), Item(1005, MediaType.TvShow), Item(7), Item(3000, popularity: 1));
        await factory.Sync.RunTrendsAsync(CancellationToken.None);
        var trendsPage = await (await client.GetAsync("/api/v1/trends?window=Week&type=All&pageSize=10")).ReadAsync<TrendPageBody>();

        var (guest, _) = await HomeAsync();
        Assert.Equal([(1, "movie:42"), (2, "tv:1005"), (3, "movie:7"), (4, "movie:3000")], guest);
        Assert.Equal(trendsPage.Items.Select(i => (i.Rank, byExternalId[i.Media.Id])), guest);

        // Members keep the personal match overlay on the recommendation row, which never repeats a trending title.
        var token = (await client.RegisterSessionAsync()).Body.AccessToken;
        var (member, recommendations) = await HomeAsync(token);
        Assert.Equal(guest, member);
        Assert.Equal(10, recommendations.GetArrayLength());
        Assert.All(recommendations.EnumerateArray(), r => Assert.InRange(r.GetProperty("matchPercent").GetInt32(), 1, 99));
        Assert.DoesNotContain(recommendations.EnumerateArray(), r => member.Any(t => t.ExternalId == byExternalId[r.GetProperty("media").GetProperty("id").GetGuid()]));
    }
}
