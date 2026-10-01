using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductionCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "poster_url",
                table: "media",
                newName: "poster_path");

            migrationBuilder.RenameColumn(
                name: "backdrop_url",
                table: "media",
                newName: "backdrop_path");

            migrationBuilder.AddColumn<DateTime>(
                name: "details_synced_at_utc",
                table: "media",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "enrichment_requested_at_utc",
                table: "media",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_adult",
                table: "media",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string[]>(
                name: "origin_countries",
                table: "media",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string>(
                name: "original_language",
                table: "media",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "original_title",
                table: "media",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "release_date",
                table: "media",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "media",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "catalog_sync_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    started_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    pages_processed = table.Column<int>(type: "integer", nullable: false),
                    inserted = table.Column<int>(type: "integer", nullable: false),
                    updated = table.Column<int>(type: "integer", nullable: false),
                    skipped = table.Column<int>(type: "integer", nullable: false),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_catalog_sync_runs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_media_details_synced_at_utc",
                table: "media",
                column: "details_synced_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_media_enrichment_requested_at_utc",
                table: "media",
                column: "enrichment_requested_at_utc",
                filter: "enrichment_requested_at_utc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_catalog_sync_runs_kind_provider_started_at_utc",
                table: "catalog_sync_runs",
                columns: new[] { "kind", "provider", "started_at_utc" },
                descending: new[] { false, false, true });

            // Artwork is now stored as provider-relative paths; URLs are built by the artwork resolver (sizes configurable).
            migrationBuilder.Sql(@"
UPDATE media SET
    poster_path = regexp_replace(poster_path, '^https://image\.tmdb\.org/t/p/[^/]+', ''),
    backdrop_path = regexp_replace(backdrop_path, '^https://image\.tmdb\.org/t/p/[^/]+', '');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "catalog_sync_runs");

            migrationBuilder.DropIndex(
                name: "ix_media_details_synced_at_utc",
                table: "media");

            migrationBuilder.DropIndex(
                name: "ix_media_enrichment_requested_at_utc",
                table: "media");

            migrationBuilder.DropColumn(
                name: "details_synced_at_utc",
                table: "media");

            migrationBuilder.DropColumn(
                name: "enrichment_requested_at_utc",
                table: "media");

            migrationBuilder.DropColumn(
                name: "is_adult",
                table: "media");

            migrationBuilder.DropColumn(
                name: "origin_countries",
                table: "media");

            migrationBuilder.DropColumn(
                name: "original_language",
                table: "media");

            migrationBuilder.DropColumn(
                name: "original_title",
                table: "media");

            migrationBuilder.DropColumn(
                name: "release_date",
                table: "media");

            migrationBuilder.DropColumn(
                name: "status",
                table: "media");

            migrationBuilder.RenameColumn(
                name: "poster_path",
                table: "media",
                newName: "poster_url");

            migrationBuilder.RenameColumn(
                name: "backdrop_path",
                table: "media",
                newName: "backdrop_url");
        }
    }
}
