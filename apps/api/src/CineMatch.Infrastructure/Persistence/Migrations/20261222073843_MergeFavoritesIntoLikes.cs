using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MergeFavoritesIntoLikes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A favorite was always a like, except in a few rows older than that rule. An explicit dislike stays one.
            migrationBuilder.Sql(
                """
                UPDATE user_media_interactions
                SET reaction = 'Like', reacted_at_utc = COALESCE(favorited_at_utc, updated_at_utc)
                WHERE is_favorite AND reaction = 'None';
                """);

            migrationBuilder.DropIndex(
                name: "ix_user_media_interactions_user_id_favorited_at_utc",
                table: "user_media_interactions");

            migrationBuilder.DropColumn(
                name: "favorited_at_utc",
                table: "user_media_interactions");

            migrationBuilder.DropColumn(
                name: "is_favorite",
                table: "user_media_interactions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "favorited_at_utc",
                table: "user_media_interactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_favorite",
                table: "user_media_interactions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_user_media_interactions_user_id_favorited_at_utc",
                table: "user_media_interactions",
                columns: new[] { "user_id", "favorited_at_utc" },
                descending: new[] { false, true },
                filter: "is_favorite");
        }
    }
}
