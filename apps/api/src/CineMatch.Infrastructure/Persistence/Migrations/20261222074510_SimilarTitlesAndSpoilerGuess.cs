using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SimilarTitlesAndSpoilerGuess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "auto_spoiler",
                table: "reviews",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "similar_synced_at_utc",
                table: "media",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "media_similar",
                columns: table => new
                {
                    media_id = table.Column<Guid>(type: "uuid", nullable: false),
                    similar_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rank = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_similar", x => new { x.media_id, x.similar_id });
                    table.CheckConstraint("ck_media_similar_rank", "rank >= 1");
                    table.ForeignKey(
                        name: "fk_media_similar_media_media_id",
                        column: x => x.media_id,
                        principalTable: "media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_media_similar_media_similar_id",
                        column: x => x.similar_id,
                        principalTable: "media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_media_similar_similar_id",
                table: "media_similar",
                column: "similar_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "media_similar");

            migrationBuilder.DropColumn(
                name: "auto_spoiler",
                table: "reviews");

            migrationBuilder.DropColumn(
                name: "similar_synced_at_utc",
                table: "media");
        }
    }
}
