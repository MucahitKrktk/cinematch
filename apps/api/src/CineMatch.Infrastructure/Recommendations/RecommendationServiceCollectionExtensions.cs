using CineMatch.Application.Recommendations.Observation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Recommendations;

public static class RecommendationServiceCollectionExtensions
{
    /// <summary>
    /// Impressions, V2 shadow, the catalog snapshot lifecycle and retention. Every piece is flag-controlled
    /// (<c>Recommendations:Impressions:Enabled</c>, <c>Recommendations:Shadow:Enabled</c>) and none of it changes what a user receives.
    /// </summary>
    public static IServiceCollection AddRecommendationMeasurement(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ImpressionOptions>().Bind(configuration.GetSection(ImpressionOptions.SectionName))
            .Validate(o => o.QueueCapacity > 0 && o.BatchSize > 0 && o.FlushInterval >= TimeSpan.Zero, "Recommendations:Impressions has non-positive sizes or a negative interval.")
            .ValidateOnStart();
        services.AddOptions<ShadowOptions>().Bind(configuration.GetSection(ShadowOptions.SectionName))
            .Validate(o => o.SampleRate is >= 0 and <= 1 && o.QueueCapacity > 0 && o.MaxJobAge > TimeSpan.Zero && !string.IsNullOrWhiteSpace(o.SamplingSalt),
                "Recommendations:Shadow: SampleRate must be 0–1, capacity and MaxJobAge positive, SamplingSalt not empty.")
            .ValidateOnStart();
        services.AddOptions<SnapshotOptions>().Bind(configuration.GetSection(SnapshotOptions.SectionName))
            .Validate(o => o.CheckInterval > TimeSpan.Zero && o.RetryDelay > TimeSpan.Zero && o.MaxRetryDelay >= o.RetryDelay, "Recommendations:Snapshot intervals must be positive and MaxRetryDelay >= RetryDelay.")
            .ValidateOnStart();
        services.AddOptions<HealthOptions>().Bind(configuration.GetSection(HealthOptions.SectionName))
            .Validate(o => o.Interval > TimeSpan.Zero, "Recommendations:Health:Interval must be positive.")
            .ValidateOnStart();
        services.AddOptions<RetentionOptions>().Bind(configuration.GetSection(RetentionOptions.SectionName))
            .Validate(o => o.Impressions > TimeSpan.Zero && o.ShadowComparisons > TimeSpan.Zero && o.ShadowRecommendations > TimeSpan.Zero && o.HealthSamples > TimeSpan.Zero && o.SweepInterval > TimeSpan.Zero && o.BatchSize > 0, "Recommendations:Retention values must be positive.")
            .ValidateOnStart();

        services.AddSingleton<RecommendationMetrics>();
        services.AddSingleton(sp => new WorkQueue<ServedRecommendations>(sp.GetRequiredService<IOptions<ImpressionOptions>>().Value.QueueCapacity));
        services.AddKeyedSingleton("shadow", (sp, _) => new WorkQueue<ServedRecommendations>(sp.GetRequiredService<IOptions<ShadowOptions>>().Value.QueueCapacity));

        services.AddSingleton<V2SnapshotService>();
        services.AddSingleton<IV2SnapshotProvider>(sp => sp.GetRequiredService<V2SnapshotService>());
        services.AddHostedService(sp => sp.GetRequiredService<V2SnapshotService>());

        services.AddSingleton<RecommendationObserver>(sp => new RecommendationObserver(
            sp.GetRequiredService<WorkQueue<ServedRecommendations>>(),
            sp.GetRequiredKeyedService<WorkQueue<ServedRecommendations>>("shadow"),
            sp.GetRequiredService<IV2SnapshotProvider>(),
            sp.GetRequiredService<RecommendationMetrics>(),
            sp.GetRequiredService<IOptionsMonitor<ImpressionOptions>>(),
            sp.GetRequiredService<IOptionsMonitor<ShadowOptions>>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RecommendationObserver>>()));
        services.Replace(ServiceDescriptor.Singleton<IRecommendationObserver>(sp => sp.GetRequiredService<RecommendationObserver>()));

        services.AddSingleton<ImpressionWriterService>(sp => new ImpressionWriterService(
            sp.GetRequiredService<WorkQueue<ServedRecommendations>>(), sp.GetRequiredService<IServiceScopeFactory>(), sp.GetRequiredService<RecommendationMetrics>(),
            sp.GetRequiredService<IOptionsMonitor<ImpressionOptions>>(), sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ImpressionWriterService>>()));
        services.AddHostedService(sp => sp.GetRequiredService<ImpressionWriterService>());

        services.AddSingleton<ShadowRunnerService>(sp => new ShadowRunnerService(
            sp.GetRequiredKeyedService<WorkQueue<ServedRecommendations>>("shadow"), sp.GetRequiredService<IV2SnapshotProvider>(), sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<RecommendationMetrics>(), sp.GetRequiredService<IOptionsMonitor<ShadowOptions>>(), sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ShadowRunnerService>>()));
        services.AddHostedService(sp => sp.GetRequiredService<ShadowRunnerService>());

        services.AddSingleton<RecommendationHealthService>();
        services.AddHostedService(sp => sp.GetRequiredService<RecommendationHealthService>());

        services.AddSingleton<RecommendationRetentionService>();
        services.AddHostedService(sp => sp.GetRequiredService<RecommendationRetentionService>());
        return services;
    }
}
