using CineMatch.Domain.Catalog;
using CineMatch.Domain.Lists;
using CineMatch.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineMatch.Infrastructure.Persistence.Configurations;

internal sealed class UserListConfiguration : IEntityTypeConfiguration<UserList>
{
    public void Configure(EntityTypeBuilder<UserList> builder)
    {
        builder.ToTable("user_lists");
        builder.Property(l => l.Name).HasMaxLength(UserList.MaxNameLength).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(UserList.MaxDescriptionLength);
        builder.HasOne<User>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(l => l.Items).WithOne().HasForeignKey(i => i.ListId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => new { l.UserId, l.UpdatedAtUtc }).IsDescending(false, true);
    }
}

internal sealed class UserListItemConfiguration : IEntityTypeConfiguration<UserListItem>
{
    public void Configure(EntityTypeBuilder<UserListItem> builder)
    {
        builder.ToTable("user_list_items");
        // One row per title per list: a duplicate add can never create a second entry, even under a race.
        builder.HasKey(i => new { i.ListId, i.MediaId });
        builder.Property(i => i.Position).UseIdentityAlwaysColumn();
        builder.HasOne(i => i.Media).WithMany().HasForeignKey(i => i.MediaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(i => new { i.ListId, i.Position });
        builder.HasIndex(i => i.MediaId);
    }
}
