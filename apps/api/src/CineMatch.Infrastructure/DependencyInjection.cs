using System.Security.Cryptography;
using CineMatch.Application.Abstractions.Auth;
using CineMatch.Application.Abstractions.Email;
using CineMatch.Application.Account;
using CineMatch.Infrastructure.Email;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Application.Abstractions.Providers;
using CineMatch.Infrastructure.Auth;
using CineMatch.Infrastructure.Persistence;
using CineMatch.Infrastructure.Persistence.Interceptors;
using CineMatch.Application.Abstractions;
using CineMatch.Application.Catalog;
using CineMatch.Infrastructure.Artwork;
using CineMatch.Infrastructure.Catalog;
using CineMatch.Infrastructure.Seo;
using CineMatch.Application.Seo;
using CineMatch.Infrastructure.Providers.Development;
using CineMatch.Infrastructure.Recommendations;
using CineMatch.Infrastructure.Providers.Tmdb;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CineMatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<CineMatch.Application.Abstractions.IOperationalSignals, CineMatch.Infrastructure.Observability.OperationalSignals>();

        AddPersistence(services, configuration);
        AddAuth(services, configuration, environment);
        AddCatalog(services, configuration, environment);
        AddAccount(services, configuration, environment);
        services.AddRecommendationMeasurement(configuration);

        return services;
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' is not configured (ConnectionStrings__Default).");

        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddSingleton<AuditingInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) => options
            .UseNpgsql(connectionString, npgsql => npgsql
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
                .ExecutionStrategy(dependencies => new FailFastExecutionStrategy(dependencies)))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<AuditingInterceptor>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IListWriteGate, ListWriteGate>();
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString)); // advisory locks
    }

    private static void AddAuth(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .PostConfigure(options =>
            {
                // Local convenience only: an ephemeral key means tokens do not survive restarts.
                if (string.IsNullOrWhiteSpace(options.SigningKey) && environment.IsDevelopment())
                    options.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            })
            .ValidateDataAnnotations()
            .Validate(
                o => System.Text.Encoding.UTF8.GetByteCount(o.SigningKey) >= JwtOptions.MinSigningKeyBytes,
                $"Jwt:SigningKey must be at least {JwtOptions.MinSigningKeyBytes} bytes (set Jwt__SigningKey).")
            .ValidateOnStart();

        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddScoped<ILoginThrottleStore, LoginThrottleStore>();
    }

    private static void AddAccount(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<AccountOptions>().Bind(configuration.GetSection(AccountOptions.SectionName));
        var email = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));

        if (email.IsConfigured) services.AddScoped<IEmailSender, SmtpEmailSender>();
        else if (environment.IsDevelopment()) services.AddScoped<IEmailSender, ConsoleEmailSender>();
        else services.AddScoped<IEmailSender, DisabledEmailSender>();

        services.AddSingleton<ChannelEmailOutbox>();
        services.AddSingleton<IEmailOutbox>(sp => sp.GetRequiredService<ChannelEmailOutbox>());
        services.AddHostedService<EmailDispatcher>();
    }

    private static void AddCatalog(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<CatalogSyncOptions>().Bind(configuration.GetSection(CatalogSyncOptions.SectionName));
        services.AddOptions<SeoOptions>().Bind(configuration.GetSection(SeoOptions.SectionName));
        services.AddHttpClient(IndexHtmlTemplate.HttpClientName, http => http.Timeout = TimeSpan.FromSeconds(3));
        services.AddSingleton<IIndexHtmlTemplate, IndexHtmlTemplate>();
        services.AddOptions<ArtworkOptions>().Bind(configuration.GetSection(ArtworkOptions.SectionName));
        services.AddSingleton<IArtworkUrlResolver, ArtworkUrlResolver>();
        services.AddSingleton<IDistributedLock, PostgresDistributedLock>();

        var tmdb = configuration.GetSection(TmdbOptions.SectionName).Get<TmdbOptions>() ?? new TmdbOptions();
        var selection = CatalogProviderSelection.Select(
            tmdb.IsConfigured,
            configuration.GetValue("Catalog:AllowDevelopmentCatalog", environment.IsDevelopment()));
        services.AddSingleton(selection);

        switch (selection.Kind)
        {
            case CatalogProviderKind.Tmdb:
                AddTmdb(services, configuration);
                break;
            case CatalogProviderKind.Development:
                services.AddSingleton<IMovieMetadataProvider, DevelopmentCatalogProvider>();
                break;
        }

        // IRatingProvider / IReviewProvider adapters are registered here once implemented (IStreamingProvider: TMDB, in AddTmdb).
        services.AddHostedService<CatalogSyncWorker>();
    }

    private static void AddTmdb(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TmdbOptions>()
            .Bind(configuration.GetSection(TmdbOptions.SectionName))
            .Validate(
                o => o.EffectivePools.All(p => TmdbOptions.PoolEndpoints.ContainsKey(p.Name) && p.Pages > 0),
                $"Tmdb:Pools contains an unknown pool name or a non-positive page count. Known: {string.Join(", ", TmdbOptions.PoolEndpoints.Keys)}.")
            .Validate(o => o.RequestsPerSecond > 0 && o.MaxRetries >= 0, "Tmdb rate/retry settings are invalid.")
            .Validate(
                o => o.Discover.MovieMinVotes >= 0 && o.Discover.TvMinVotes >= 0 && o.Discover.MovieMinRuntimeMinutes >= 0
                    && o.Discover.MovieFirstYear is >= 1870 and <= 2200 && o.Discover.TvFirstYear is >= 1870 and <= 2200 && o.Discover.MaxPagesPerSlice > 0
                    && o.Discover.Languages.All(l => l.Code.Length == 2 && l.Code.All(char.IsAsciiLetter) && l.MovieMinVotes >= 0 && l.TvMinVotes >= 0 && l.MaxPages > 0),
                "Tmdb:Discover settings are invalid (years 1870-2200, non-negative vote/runtime bars, positive page caps, two-letter language codes).")
            .ValidateOnStart();

        services.AddSingleton<TmdbRateLimiter>();
        services.AddTransient<TmdbAuthenticationHandler>();
        services.AddTransient<TmdbResilienceHandler>(sp => new TmdbResilienceHandler(
            sp.GetRequiredService<TmdbRateLimiter>(),
            sp.GetRequiredService<IOptions<TmdbOptions>>(),
            sp.GetRequiredService<ILogger<TmdbResilienceHandler>>()));

        services.AddHttpClient(TmdbMetadataProvider.HttpClientName, (sp, http) =>
            {
                var options = sp.GetRequiredService<IOptions<TmdbOptions>>().Value;
                http.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
                http.Timeout = options.Timeout;
                http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            })
            .AddHttpMessageHandler<TmdbResilienceHandler>()
            .AddHttpMessageHandler<TmdbAuthenticationHandler>()
            // Request URIs may carry an api_key: never log them. Sync logs its own structured summary.
            .RemoveAllLoggers();

        services.AddSingleton<IMovieMetadataProvider, TmdbMetadataProvider>();
        // "Where to watch" uses the same credentials, request budget and retries.
        services.AddSingleton<IStreamingProvider, TmdbStreamingProvider>();
        services.AddSingleton<ITrailerProvider, TmdbTrailerProvider>();
        services.AddSingleton<IPersonProvider, TmdbPersonProvider>();
    }
}
