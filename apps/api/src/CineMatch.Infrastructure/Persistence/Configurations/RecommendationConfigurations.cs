using CineMatch.Domain.Catalog;
using CineMatch.Domain.Recommendations;
using CineMatch.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineMatch.Infrastructure.Persistence.Configurations;

internal sealed class RecommendationImpressionConfiguration : IEntityTypeConfiguration<RecommendationImpression>
{
    public void Configure(EntityTypeBuilder<RecommendationImpression> builder)
    {
        builder.ToTable("recommendation_impressions");
        builder.Property(e => e.EngineVersion).HasMaxLength(RecommendationImpression.MaxEngineVersionLength).IsRequired();
        // Impressions leave with the user (privacy) and with the title.
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Media>().WithMany().HasForeignKey(e => e.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => e.ShownAtUtc); // retention sweeps
        builder.HasIndex(e => new { e.UserId, e.MediaId, e.ShownAtUtc }); // "how often was this shown to this user lately" (repetition penalty, later)
    }
}

internal sealed class ShadowComparisonConfiguration : IEntityTypeConfiguration<ShadowComparison>
{
    public void Configure(EntityTypeBuilder<ShadowComparison> builder)
    {
        builder.ToTable("shadow_comparisons");
        builder.Property(e => e.ServedVersion).HasMaxLength(RecommendationImpression.MaxEngineVersionLength).IsRequired();
        builder.Property(e => e.ShadowVersion).HasMaxLength(RecommendationImpression.MaxEngineVersionLength).IsRequired();
        builder.Property(e => e.SnapshotVersion).HasMaxLength(64).IsRequired();
        builder.HasIndex(e => e.CreatedAtUtc);
        builder.HasIndex(e => new { e.Surface, e.CreatedAtUtc });
    }
}

internal sealed class ShadowRecommendationConfiguration : IEntityTypeConfiguration<ShadowRecommendation>
{
    public void Configure(EntityTypeBuilder<ShadowRecommendation> builder)
    {
        builder.ToTable("shadow_recommendations");
        builder.Property(e => e.EngineVersion).HasMaxLength(RecommendationImpression.MaxEngineVersionLength).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Media>().WithMany().HasForeignKey(e => e.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => e.ShownAtUtc); // retention sweeps
        builder.HasIndex(e => new { e.UserId, e.ShownAtUtc }); // attribution: a user's moments
    }
}

internal sealed class RecommendationHealthSampleConfiguration : IEntityTypeConfiguration<RecommendationHealthSample>
{
    public void Configure(EntityTypeBuilder<RecommendationHealthSample> builder)
    {
        builder.ToTable("recommendation_health_samples");
        builder.HasIndex(e => e.SampledAtUtc);
    }
}
