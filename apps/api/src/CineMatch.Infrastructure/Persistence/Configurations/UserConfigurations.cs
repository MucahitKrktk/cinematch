using CineMatch.Domain.Social;
using CineMatch.Domain.Catalog;
using CineMatch.Domain.Interactions;
using CineMatch.Domain.Reviews;
using CineMatch.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineMatch.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.Property(u => u.Email).HasMaxLength(254).IsRequired();
        builder.Property(u => u.DisplayName).HasMaxLength(50).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(512).IsRequired();
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.SearchText).HasMaxLength(100).IsRequired();
        builder.HasIndex(u => u.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.Ignore(u => u.HasCompletedOnboarding);
        builder.Property(u => u.IsModerator).HasDefaultValue(false);

        // Optimistic concurrency on PostgreSQL's xmin: concurrent onboarding submissions cannot both win.
        builder.Property<uint>("Version").IsRowVersion();
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => new { t.UserId, t.ExpiresAtUtc });
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("password_reset_tokens");
        builder.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => new { t.UserId, t.CreatedAtUtc });
        // Optimistic concurrency on xmin: a link can be consumed exactly once even when two requests race.
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LoginThrottleConfiguration : IEntityTypeConfiguration<LoginThrottle>
{
    public void Configure(EntityTypeBuilder<LoginThrottle> builder)
    {
        builder.ToTable("login_throttles");
        builder.HasKey(t => t.KeyHash);
        builder.Property(t => t.KeyHash).HasMaxLength(64);
        builder.HasIndex(t => t.WindowStartedAtUtc); // expired-row purge
    }
}

internal sealed class UserMediaInteractionConfiguration : IEntityTypeConfiguration<UserMediaInteraction>
{
    public void Configure(EntityTypeBuilder<UserMediaInteraction> builder)
    {
        builder.ToTable("user_media_interactions", t => t.HasCheckConstraint(
            "ck_user_media_interactions_rating",
            $"rating IS NULL OR rating BETWEEN {UserMediaInteraction.MinRating} AND {UserMediaInteraction.MaxRating}"));

        builder.HasKey(i => new { i.UserId, i.MediaId });
        builder.Ignore(i => i.PendingEvents);
        // Optimistic concurrency on xmin: two requests changing the same user/title cannot both write a state computed
        // from the same stale read (which would bypass rules such as "watched removes from watchlist").
        builder.Property<uint>("Version").IsRowVersion();

        builder.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Media>().WithMany().HasForeignKey(i => i.MediaId).OnDelete(DeleteBehavior.Cascade);

        // Library views: "my watchlist / favorites / watched", newest first.
        builder.HasIndex(i => new { i.UserId, i.WatchlistedAtUtc }).HasFilter("in_watchlist").IsDescending(false, true);
        builder.HasIndex(i => new { i.UserId, i.FavoritedAtUtc }).HasFilter("is_favorite").IsDescending(false, true);
        builder.HasIndex(i => new { i.UserId, i.WatchedAtUtc }).HasFilter("is_watched").IsDescending(false, true);
        builder.HasIndex(i => new { i.UserId, i.ReactedAtUtc }).HasFilter("reaction = 'Like'").IsDescending(false, true);
        builder.HasIndex(i => i.MediaId);
    }
}

internal sealed class InteractionEventConfiguration : IEntityTypeConfiguration<InteractionEvent>
{
    public void Configure(EntityTypeBuilder<InteractionEvent> builder)
    {
        builder.ToTable("interaction_events");
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Media>().WithMany().HasForeignKey(e => e.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.UserId, e.OccurredAtUtc });
        builder.HasIndex(e => new { e.MediaId, e.Type });
    }
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("reviews");
        builder.Property(r => r.Body).HasMaxLength(Review.MaxBodyLength).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Media>().WithMany().HasForeignKey(r => r.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.UserId, r.MediaId }).IsUnique();
        builder.HasIndex(r => new { r.MediaId, r.CreatedAtUtc });
    }
}

internal sealed class ReviewReportConfiguration : IEntityTypeConfiguration<ReviewReport>
{
    public void Configure(EntityTypeBuilder<ReviewReport> builder)
    {
        builder.ToTable("review_reports");
        builder.Property(r => r.Note).HasMaxLength(ReviewReport.MaxNoteLength);
        builder.HasOne<Review>().WithMany().HasForeignKey(r => r.ReviewId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Cascade);
        // One report per reporter and review: a double tap or a second tab cannot pile up duplicates.
        builder.HasIndex(r => new { r.ReviewId, r.ReporterId }).IsUnique();
        builder.HasIndex(r => r.ReporterId);
        builder.HasIndex(r => r.CreatedAtUtc).HasFilter("resolved_at_utc IS NULL"); // moderation queue
    }
}

internal sealed class UserFollowConfiguration : IEntityTypeConfiguration<UserFollow>
{
    public void Configure(EntityTypeBuilder<UserFollow> builder)
    {
        builder.ToTable("user_follows", t => t.HasCheckConstraint("ck_user_follows_not_self", "follower_id <> followee_id"));
        // One row per pair: a double tap or two tabs can never create a second follow.
        builder.HasKey(f => new { f.FollowerId, f.FolloweeId });
        builder.HasOne<User>().WithMany().HasForeignKey(f => f.FollowerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(f => f.FolloweeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(f => f.FolloweeId); // follower counts
    }
}

internal sealed class UserBlockConfiguration : IEntityTypeConfiguration<UserBlock>
{
    public void Configure(EntityTypeBuilder<UserBlock> builder)
    {
        builder.ToTable("user_blocks", t => t.HasCheckConstraint("ck_user_blocks_not_self", "blocker_id <> blocked_id"));
        builder.HasKey(b => new { b.BlockerId, b.BlockedId });
        builder.HasOne<User>().WithMany().HasForeignKey(b => b.BlockerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(b => b.BlockedId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(b => b.BlockedId); // the block hides content in both directions
    }
}

internal sealed class MemberReportConfiguration : IEntityTypeConfiguration<MemberReport>
{
    public void Configure(EntityTypeBuilder<MemberReport> builder)
    {
        builder.ToTable("member_reports");
        builder.Property(r => r.Note).HasMaxLength(ReviewReport.MaxNoteLength);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ReportedUserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Domain.Lists.UserList>().WithMany().HasForeignKey(r => r.ListId).OnDelete(DeleteBehavior.SetNull);
        // One open report per pair; once it is dealt with, new behaviour can be reported again.
        builder.HasIndex(r => new { r.ReportedUserId, r.ReporterId }).IsUnique().HasFilter("resolved_at_utc IS NULL");
        builder.HasIndex(r => r.ReporterId);
        builder.HasIndex(r => r.ListId);
        builder.HasIndex(r => r.CreatedAtUtc).HasFilter("resolved_at_utc IS NULL"); // moderation queue
    }
}
