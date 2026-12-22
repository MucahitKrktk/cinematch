using CineMatch.Domain.Social;
using CineMatch.Domain.Lists;
using CineMatch.Application.Abstractions.Persistence;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Common;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;
using CineMatch.Domain.Reviews;
using CineMatch.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Media> Media => Set<Media>();

    public void DiscardChanges() => ChangeTracker.Clear();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<Person> People => Set<Person>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LoginThrottle> LoginThrottles => Set<LoginThrottle>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<UserMediaInteraction> UserMediaInteractions => Set<UserMediaInteraction>();
    public DbSet<InteractionEvent> InteractionEvents => Set<InteractionEvent>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<ReviewReport> ReviewReports => Set<ReviewReport>();
    public DbSet<CatalogSyncRun> CatalogSyncRuns => Set<CatalogSyncRun>();
    public DbSet<MediaTrend> MediaTrends => Set<MediaTrend>();
    public DbSet<MediaSimilar> MediaSimilars => Set<MediaSimilar>();
    public DbSet<UserList> UserLists => Set<UserList>();
    public DbSet<UserListItem> UserListItems => Set<UserListItem>();
    public DbSet<UserFollow> UserFollows => Set<UserFollow>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<MemberReport> MemberReports => Set<MemberReport>();
    public DbSet<RecommendationImpression> RecommendationImpressions => Set<RecommendationImpression>();
    public DbSet<ShadowComparison> ShadowComparisons => Set<ShadowComparison>();
    public DbSet<ShadowRecommendation> ShadowRecommendations => Set<ShadowRecommendation>();
    public DbSet<RecommendationHealthSample> RecommendationHealthSamples => Set<RecommendationHealthSample>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Ids are generated client-side (Entity). Declaring that explicitly makes EF insert new children
        // attached to already-tracked aggregates (e.g. credits added during enrichment) instead of assuming
        // "key set ⇒ existing row" and issuing an UPDATE.
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => typeof(Entity).IsAssignableFrom(e.ClrType)))
            modelBuilder.Entity(entity.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enums are stored as readable strings; values are stable identifiers, not display text.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
    }
}
