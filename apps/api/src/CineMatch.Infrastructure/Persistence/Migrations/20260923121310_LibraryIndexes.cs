using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LibraryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_user_media_interactions_user_id_reacted_at_utc",
                table: "user_media_interactions",
                columns: new[] { "user_id", "reacted_at_utc" },
                descending: new[] { false, true },
                filter: "reaction = 'Like'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_media_interactions_user_id_reacted_at_utc",
                table: "user_media_interactions");
        }
    }
}
