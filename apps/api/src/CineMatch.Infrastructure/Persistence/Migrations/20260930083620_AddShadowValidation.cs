using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddShadowValidation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "recommendation_health_samples",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sampled_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    window_seconds = table.Column<int>(type: "integer", nullable: false),
                    shadow_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    sample_rate = table.Column<float>(type: "real", nullable: false),
                    impression_lists_queued = table.Column<int>(type: "integer", nullable: false),
                    impression_lists_dropped = table.Column<int>(type: "integer", nullable: false),
                    impression_rows_written = table.Column<int>(type: "integer", nullable: false),
                    impression_write_failures = table.Column<int>(type: "integer", nullable: false),
                    shadow_queued = table.Column<int>(type: "integer", nullable: false),
                    shadow_dropped = table.Column<int>(type: "integer", nullable: false),
                    shadow_stale = table.Column<int>(type: "integer", nullable: false),
                    shadow_completed = table.Column<int>(type: "integer", nullable: false),
                    shadow_failures = table.Column<int>(type: "integer", nullable: false),
                    shadow_no_snapshot = table.Column<int>(type: "integer", nullable: false),
                    observer_failures = table.Column<int>(type: "integer", nullable: false),
                    impression_queue_max = table.Column<int>(type: "integer", nullable: false),
                    shadow_queue_max = table.Column<int>(type: "integer", nullable: false),
                    snapshot_titles = table.Column<int>(type: "integer", nullable: false),
                    snapshot_age_seconds = table.Column<int>(type: "integer", nullable: false),
                    snapshot_build_milliseconds = table.Column<int>(type: "integer", nullable: false),
                    snapshot_rebuilds = table.Column<int>(type: "integer", nullable: false),
                    snapshot_failures = table.Column<int>(type: "integer", nullable: false),
                    managed_memory_megabytes = table.Column<float>(type: "real", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recommendation_health_samples", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shadow_recommendations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: false),
                    surface = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    engine_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    candidate_sources = table.Column<int>(type: "integer", nullable: false),
                    affinity = table.Column<float>(type: "real", nullable: false),
                    confidence = table.Column<float>(type: "real", nullable: false),
                    evidence_state = table.Column<short>(type: "smallint", nullable: false),
                    shown_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shadow_recommendations", x => x.id);
                    table.ForeignKey(
                        name: "fk_shadow_recommendations_media_media_id",
                        column: x => x.media_id,
                        principalTable: "media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_shadow_recommendations_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_recommendation_health_samples_sampled_at_utc",
                table: "recommendation_health_samples",
                column: "sampled_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_shadow_recommendations_media_id",
                table: "shadow_recommendations",
                column: "media_id");

            migrationBuilder.CreateIndex(
                name: "ix_shadow_recommendations_shown_at_utc",
                table: "shadow_recommendations",
                column: "shown_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_shadow_recommendations_user_id_shown_at_utc",
                table: "shadow_recommendations",
                columns: new[] { "user_id", "shown_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recommendation_health_samples");

            migrationBuilder.DropTable(
                name: "shadow_recommendations");
        }
    }
}
