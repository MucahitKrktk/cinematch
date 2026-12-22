using CineMatch.Domain.Social;
using CineMatch.Domain.Lists;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Recommendations;
using CineMatch.Domain.Reviews;
using CineMatch.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CineMatch.Application.Abstractions.Persistence;

public interface IAppDbContext
{
    DbSet<Domain.Catalog.Media> Media { get; }
    DbSet<Genre> Genres { get; }
    DbSet<Person> People { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<LoginThrottle> LoginThrottles { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<UserMediaInteraction> UserMediaInteractions { get; }
    DbSet<InteractionEvent> InteractionEvents { get; }
    DbSet<Review> Reviews { get; }
    DbSet<ReviewReport> ReviewReports { get; }
    DbSet<CatalogSyncRun> CatalogSyncRuns { get; }
    DbSet<MediaTrend> MediaTrends { get; }
    DbSet<MediaSimilar> MediaSimilars { get; }
    DbSet<UserList> UserLists { get; }
    DbSet<UserListItem> UserListItems { get; }
    DbSet<UserFollow> UserFollows { get; }
    DbSet<UserBlock> UserBlocks { get; }
    DbSet<MemberReport> MemberReports { get; }
    DbSet<RecommendationImpression> RecommendationImpressions { get; }
    DbSet<ShadowRecommendation> ShadowRecommendations { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Forgets every tracked change (used before retrying a unit of work that lost a concurrency race).</summary>
    void DiscardChanges();
}
