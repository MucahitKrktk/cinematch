using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MediaDetailsProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "details_provider",
                table: "media",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            // Backfill: details of titles known only to one provider came from it. Titles linked to several providers
            // (e.g. development catalog merged into TMDB) stay NULL, so the active provider refreshes them once.
            migrationBuilder.Sql("""
                UPDATE media m SET details_provider = e.provider
                FROM media_external_ids e
                WHERE e.media_id = m.id AND m.details_synced_at_utc IS NOT NULL
                  AND (SELECT count(DISTINCT provider) FROM media_external_ids x WHERE x.media_id = m.id AND x.provider IN ('tmdb', 'development')) = 1
                  AND e.provider IN ('tmdb', 'development');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "details_provider",
                table: "media");
        }
    }
}
