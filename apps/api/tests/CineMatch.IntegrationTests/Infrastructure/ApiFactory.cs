using CineMatch.Application.Abstractions.Email;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Application.Catalog;
using CineMatch.Application.Seo;
using CineMatch.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace CineMatch.IntegrationTests.Infrastructure;

/// <summary>Runs the real API against a disposable PostgreSQL container. No live TMDB access, ever.</summary>
public abstract class ApiFactoryBase : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public TestClock Clock { get; } = new();

    public CapturingEmailSender Emails { get; } = new();

    public FakeIndexHtml IndexHtml { get; } = new();

    public virtual async Task InitializeAsync()
    {
        await _database.StartAsync();
        _ = Services; // builds the host: migrations run, the background worker stays disabled
    }

    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(new byte[48]) + "integration-tests-only");
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("Catalog:Sync:Enabled", "false"); // tests drive sync explicitly
        builder.UseSetting("Catalog:AllowDevelopmentCatalog", "true");
        builder.UseSetting("Tmdb:ReadAccessToken", "");
        builder.UseSetting("Tmdb:ApiKey", "");
        builder.UseSetting("RateLimiting:CredentialsPermitLimit", "10000");
        builder.UseSetting("RateLimiting:RefreshPermitLimit", "10000");
        builder.UseSetting("RateLimiting:DecisionPermitLimit", "10000");
        // The sync service is shared by a whole collection: one test's provider failure must not pause on-demand
        // enrichment for the next test (the pause itself is tested on a dedicated host).
        builder.UseSetting("Catalog:Sync:ImmediateEnrichmentCooldown", "00:00:00");
        builder.UseSetting("Account:PublicWebUrl", "https://cinematch.example.com"); // public URLs (canonical, sitemap) are built from it
        builder.UseSetting("Seo:SitemapCache", "00:00:00"); // tests change the catalog and read the sitemap right after
        builder.UseSetting("Recommendations:Impressions:FlushInterval", "00:00:00.050"); // tests wait for rows, not for the production batching delay
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IIndexHtmlTemplate>();
            services.AddSingleton<IIndexHtmlTemplate>(IndexHtml);
            ConfigureTestServices(services);
        });
    }

    /// <summary>Cookies are handled manually so tests can replay old refresh tokens.</summary>
    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, BaseAddress = new Uri("https://localhost") });

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public ICatalogSyncService Sync => Services.GetRequiredService<ICatalogSyncService>();

    public string DatabaseConnectionString => _database.GetConnectionString();

    /// <summary>Freezes the test database (a hung server: connections open, nothing answers).</summary>
    public Task PauseDatabaseAsync() => _database.PauseAsync();
    public Task UnpauseDatabaseAsync() => _database.UnpauseAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

/// <summary>Development catalog (30 titles), seeded once through the regular sync pipeline.</summary>
public sealed class ApiFactory : ApiFactoryBase
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await Sync.RunDiscoveryAsync(CancellationToken.None);
        await Sync.RunTrendsAsync(CancellationToken.None);
    }
}

/// <summary>Development catalog with V2 shadow switched on (its own database): the snapshot lifecycle and comparisons run for real.</summary>
public sealed class ShadowApiFactory : ApiFactoryBase
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Recommendations:Shadow:Enabled", "true");
        builder.UseSetting("Recommendations:Shadow:SampleRate", "1");
        builder.UseSetting("Recommendations:Snapshot:CheckInterval", "00:00:30");
        builder.UseSetting("Recommendations:Snapshot:RetryDelay", "00:00:01");
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync(); // the host starts on an empty catalog: the first snapshot is empty
        await Sync.RunDiscoveryAsync(CancellationToken.None);
        await Sync.RunTrendsAsync(CancellationToken.None);
        Services.GetRequiredService<CineMatch.Infrastructure.Recommendations.IV2SnapshotProvider>().RequestRefresh(); // what the sync worker does after a cycle
    }
}

/// <summary>Scripted provider standing in for TMDB (separate database).</summary>
public sealed class CatalogApiFactory : ApiFactoryBase
{
    public FakeCatalogProvider Provider { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IMovieMetadataProvider>();
        services.AddSingleton<IMovieMetadataProvider>(Provider);
    }
}

/// <summary>Stands in for TMDB watch/providers: scripted answers, records what it was asked.</summary>
public sealed class FakeStreamingProvider : IStreamingProvider
{
    public Func<IReadOnlyCollection<ExternalMediaRef>, string, StreamingAvailability> Respond { get; set; } = (_, _) => new StreamingAvailability([], null);
    public List<(IReadOnlyCollection<ExternalMediaRef> References, string Country)> Calls { get; } = [];

    public Task<StreamingAvailability> GetAvailabilityAsync(IReadOnlyCollection<ExternalMediaRef> references, string countryCode, CancellationToken cancellationToken)
    {
        lock (Calls) Calls.Add((references, countryCode));
        return Task.FromResult(Respond(references, countryCode));
    }
}

/// <summary>Development catalog with a streaming source registered (separate database).</summary>
public sealed class StreamingApiFactory : ApiFactoryBase
{
    public FakeStreamingProvider Streaming { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services) => services.AddSingleton<IStreamingProvider>(Streaming);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await Sync.RunDiscoveryAsync(CancellationToken.None);
    }
}

[CollectionDefinition(Name)]
public sealed class StreamingCollection : ICollectionFixture<StreamingApiFactory>
{
    public const string Name = "streaming";
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

[CollectionDefinition(Name)]
public sealed class ShadowCollection : ICollectionFixture<ShadowApiFactory>
{
    public const string Name = "shadow";
}

[CollectionDefinition(Name)]
public sealed class CatalogCollection : ICollectionFixture<CatalogApiFactory>
{
    public const string Name = "catalog";
}

public sealed class TestClock : TimeProvider
{
    private TimeSpan _offset;

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + _offset;

    public void Shift(TimeSpan offset) => _offset = offset;

    public void Reset() => _offset = TimeSpan.Zero;
}
