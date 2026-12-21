using CineMatch.Application.Account;
using CineMatch.Application.Auth;
using CineMatch.Application.Browse;
using CineMatch.Application.Catalog;
using CineMatch.Application.Details;
using CineMatch.Application.Home;
using CineMatch.Application.Interactions;
using CineMatch.Application.Library;
using CineMatch.Application.Lists;
using CineMatch.Application.Profile;
using CineMatch.Application.Onboarding;
using CineMatch.Application.Recommendations;
using CineMatch.Application.Reviews;
using CineMatch.Application.Seo;
using CineMatch.Application.Social;
using CineMatch.Application.Swipe;
using CineMatch.Application.Tonight;
using CineMatch.Application.Taste;
using CineMatch.Application.Trends;
using FluentValidation;
using CineMatch.Application.Recommendations.Observation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CineMatch.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // API error messages stay culture-invariant (English); clients localize for display.
        ValidatorOptions.Global.LanguageManager.Enabled = false;
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddSingleton<IRecommendationEngine, HeuristicRecommendationEngine>();
        // Measurement hook (impressions, shadow); Infrastructure replaces the no-op.
        services.TryAddSingleton<IRecommendationObserver, NullRecommendationObserver>();
        services.AddScoped<ITasteSignalReader, TasteSignalReader>();
        services.AddScoped<ITasteProfileService, TasteProfileService>();
        services.AddScoped<IHomeFeedService, HomeFeedService>();
        services.AddOptions<CatalogSyncOptions>(); // bound to configuration by Infrastructure
        // Singleton orchestrator: every batch runs in its own scope (fresh DbContext, small transaction).
        services.AddSingleton<ICatalogSyncService, CatalogSyncService>();
        services.AddScoped<CatalogBatchWriter>();
        services.AddScoped<ICatalogEnrichmentRequests, CatalogEnrichmentRequests>();
        services.AddScoped<ICatalogStatusService, CatalogStatusService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddOptions<AccountOptions>(); // bound to configuration by Infrastructure
        services.AddScoped<IOnboardingService, OnboardingService>();
        services.AddScoped<IInteractionService, InteractionService>();
        services.AddScoped<ISwipeService, SwipeService>();
        services.AddScoped<IMediaDetailService, MediaDetailService>();
        services.AddScoped<ITrailerService, TrailerService>();
        services.AddScoped<People.IPersonService, People.PersonService>();
        services.AddOptions<SeoOptions>(); // bound to configuration by Infrastructure
        services.AddSingleton<SeoUrls>();
        services.AddSingleton<SeoDocumentCache>();
        services.AddSingleton(sp => new SeoEligibility(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SeoOptions>>().Value.MinOverviewLength));
        services.AddScoped<IMediaPageService, MediaPageService>();
        services.AddScoped<ISitemapService, SitemapService>();
        services.AddScoped<ICatalogBrowseService, CatalogBrowseService>();
        services.AddScoped<ILibraryService, LibraryService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ITonightService, TonightService>();
        services.AddScoped<ITrendsService, TrendsService>();
        services.AddScoped<IUserListService, UserListService>();
        services.AddScoped<ISocialService, SocialService>();
        services.AddScoped<IActivityService, ActivityService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<Moderation.IModerationService, Moderation.ModerationService>();
        services.AddScoped<Moderation.IModeratorAlerts, Moderation.ModeratorAlerts>();

        return services;
    }
}
