using CineMatch.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineMatch.Infrastructure.Persistence.Configurations;

internal sealed class MediaConfiguration : IEntityTypeConfiguration<Media>
{
    public void Configure(EntityTypeBuilder<Media> builder)
    {
        builder.ToTable("media", t =>
        {
            t.HasCheckConstraint("ck_media_runtime_minutes", "runtime_minutes IS NULL OR runtime_minutes >= 0");
            t.HasCheckConstraint("ck_media_popularity", "popularity >= 0");
        });

        builder.Property(m => m.Title).HasMaxLength(Media.MaxTitleLength).IsRequired();
        builder.Property(m => m.OriginalTitle).HasMaxLength(Media.MaxTitleLength);
        builder.Property(m => m.LocalizedTitle).HasMaxLength(Media.MaxTitleLength);
        builder.Property(m => m.Tagline).HasMaxLength(Media.MaxTaglineLength);
        builder.Property(m => m.Overview).HasMaxLength(Media.MaxOverviewLength);
        builder.Property(m => m.OriginalLanguage).HasMaxLength(16);
        builder.Property(m => m.Status).HasMaxLength(32);
        builder.Property(m => m.PosterPath).HasMaxLength(1024);
        builder.Property(m => m.BackdropPath).HasMaxLength(1024);

        builder.HasIndex(m => m.Popularity).IsDescending();
        builder.HasIndex(m => new { m.Type, m.ReleaseYear });
        // Background enrichment: requested titles first, then never/stale enriched.
        builder.HasIndex(m => m.EnrichmentRequestedAtUtc).HasFilter("enrichment_requested_at_utc IS NOT NULL");
        builder.HasIndex(m => m.DetailsSyncedAtUtc);
        builder.Property(m => m.DetailsProvider).HasMaxLength(32);
        builder.Property(m => m.SearchText).HasMaxLength(CineMatch.Domain.Common.SearchText.MaxLength).IsRequired();
        // Partial, accent/case-insensitive title search: LIKE '%term%' served by a trigram index.
        builder.HasIndex(m => m.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(m => m.ReleaseDate).IsDescending();
        builder.HasIndex(m => m.OriginalLanguage);

        builder.HasMany(m => m.Genres).WithOne().HasForeignKey(g => g.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(m => m.Credits).WithOne().HasForeignKey(c => c.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(m => m.Ratings).WithOne().HasForeignKey(r => r.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(m => m.ExternalIds).WithOne().HasForeignKey(e => e.MediaId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MediaExternalIdConfiguration : IEntityTypeConfiguration<MediaExternalId>
{
    public void Configure(EntityTypeBuilder<MediaExternalId> builder)
    {
        builder.ToTable("media_external_ids");
        builder.HasKey(e => new { e.Provider, e.ExternalId });
        builder.Property(e => e.Provider).HasMaxLength(32);
        builder.Property(e => e.ExternalId).HasMaxLength(128);
        builder.HasIndex(e => e.MediaId);
    }
}

internal sealed class MediaRatingConfiguration : IEntityTypeConfiguration<MediaRating>
{
    public void Configure(EntityTypeBuilder<MediaRating> builder)
    {
        builder.ToTable("media_ratings", t => t.HasCheckConstraint("ck_media_ratings_value", "value >= 0 AND value <= 10"));
        builder.HasKey(r => new { r.MediaId, r.Source });
        builder.Property(r => r.Source).HasMaxLength(32);
        builder.Property(r => r.Value).HasPrecision(4, 2);
    }
}

internal sealed class GenreConfiguration : IEntityTypeConfiguration<Genre>
{
    public void Configure(EntityTypeBuilder<Genre> builder)
    {
        builder.ToTable("genres");
        builder.Property(g => g.Slug).HasMaxLength(64).IsRequired();
        builder.Property(g => g.Name).HasMaxLength(100).IsRequired();
        builder.HasIndex(g => g.Slug).IsUnique();
    }
}

internal sealed class MediaGenreConfiguration : IEntityTypeConfiguration<MediaGenre>
{
    public void Configure(EntityTypeBuilder<MediaGenre> builder)
    {
        builder.ToTable("media_genres");
        builder.HasKey(mg => new { mg.MediaId, mg.GenreId });
        builder.HasOne(mg => mg.Genre).WithMany().HasForeignKey(mg => mg.GenreId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(mg => mg.GenreId);
    }
}

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.ToTable("people");
        builder.Property(p => p.Name).HasMaxLength(Person.MaxNameLength).IsRequired();
        builder.Property(p => p.ProfileImageUrl).HasMaxLength(1024);
        builder.Property(p => p.ExternalProvider).HasMaxLength(32).IsRequired();
        builder.Property(p => p.ExternalId).HasMaxLength(128).IsRequired();
        builder.HasIndex(p => new { p.ExternalProvider, p.ExternalId }).IsUnique();
        builder.HasIndex(p => p.Name);
        builder.Property(p => p.SearchText).HasMaxLength(CineMatch.Domain.Common.SearchText.MaxLength).IsRequired();
        builder.HasIndex(p => p.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}

internal sealed class MediaCreditConfiguration : IEntityTypeConfiguration<MediaCredit>
{
    public void Configure(EntityTypeBuilder<MediaCredit> builder)
    {
        builder.ToTable("media_credits");
        builder.Property(c => c.Character).HasMaxLength(MediaCredit.MaxCharacterLength);
        builder.HasOne(c => c.Person).WithMany().HasForeignKey(c => c.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.MediaId, c.Role, c.Order });
        builder.HasIndex(c => new { c.PersonId, c.Role });
    }
}

internal sealed class MediaTrendConfiguration : IEntityTypeConfiguration<MediaTrend>
{
    public void Configure(EntityTypeBuilder<MediaTrend> builder)
    {
        builder.ToTable("media_trends", t => t.HasCheckConstraint("ck_media_trends_rank", "rank >= 1"));
        builder.HasKey(t => new { t.Window, t.Scope, t.Rank });
        builder.Property(t => t.Provider).HasMaxLength(32).IsRequired();
        builder.HasOne(t => t.Media).WithMany().HasForeignKey(t => t.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(t => t.MediaId);
    }
}

internal sealed class MediaSimilarConfiguration : IEntityTypeConfiguration<MediaSimilar>
{
    public void Configure(EntityTypeBuilder<MediaSimilar> builder)
    {
        builder.ToTable("media_similar", t => t.HasCheckConstraint("ck_media_similar_rank", "rank >= 1"));
        builder.HasKey(s => new { s.MediaId, s.SimilarId });
        builder.HasOne<Media>().WithMany().HasForeignKey(s => s.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Media>().WithMany().HasForeignKey(s => s.SimilarId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CatalogSyncRunConfiguration : IEntityTypeConfiguration<CatalogSyncRun>
{
    public void Configure(EntityTypeBuilder<CatalogSyncRun> builder)
    {
        builder.ToTable("catalog_sync_runs");
        builder.Property(r => r.Provider).HasMaxLength(32).IsRequired();
        builder.Property(r => r.LastError).HasMaxLength(CatalogSyncRun.MaxErrorLength);
        builder.HasIndex(r => new { r.Kind, r.Provider, r.StartedAtUtc }).IsDescending(false, false, true);
    }
}
