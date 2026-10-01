using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecommendationMeasurement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "recommendation_impressions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: false),
                    surface = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    engine_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    candidate_sources = table.Column<int>(type: "integer", nullable: false),
                    match_percent = table.Column<short>(type: "smallint", nullable: true),
                    confidence = table.Column<float>(type: "real", nullable: true),
                    shown_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recommendation_impressions", x => x.id);
                    table.ForeignKey(
                        name: "fk_recommendation_impressions_media_media_id",
                        column: x => x.media_id,
                        principalTable: "media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_recommendation_impressions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shadow_comparisons",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    surface = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    served_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    shadow_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    k = table.Column<short>(type: "smallint", nullable: false),
                    overlap = table.Column<float>(type: "real", nullable: false),
                    shared_count = table.Column<short>(type: "smallint", nullable: false),
                    rank_correlation = table.Column<float>(type: "real", nullable: true),
                    served_latency_ms = table.Column<float>(type: "real", nullable: false),
                    shadow_latency_ms = table.Column<float>(type: "real", nullable: false),
                    evidence_bucket = table.Column<short>(type: "smallint", nullable: false),
                    source_popular = table.Column<short>(type: "smallint", nullable: false),
                    source_genre = table.Column<short>(type: "smallint", nullable: false),
                    source_director = table.Column<short>(type: "smallint", nullable: false),
                    source_cast = table.Column<short>(type: "smallint", nullable: false),
                    source_attributes = table.Column<short>(type: "smallint", nullable: false),
                    source_trend = table.Column<short>(type: "smallint", nullable: false),
                    source_neighbor = table.Column<short>(type: "smallint", nullable: false),
                    source_exploration = table.Column<short>(type: "smallint", nullable: false),
                    tail_count = table.Column<short>(type: "smallint", nullable: false),
                    shadow_confidence = table.Column<float>(type: "real", nullable: false),
                    label_none = table.Column<short>(type: "smallint", nullable: false),
                    label_early = table.Column<short>(type: "smallint", nullable: false),
                    label_personalized = table.Column<short>(type: "smallint", nullable: false),
                    label_strong = table.Column<short>(type: "smallint", nullable: false),
                    served_match_min = table.Column<short>(type: "smallint", nullable: true),
                    served_match_median = table.Column<short>(type: "smallint", nullable: true),
                    served_match_max = table.Column<short>(type: "smallint", nullable: true),
                    snapshot_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    snapshot_titles = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shadow_comparisons", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_recommendation_impressions_media_id",
                table: "recommendation_impressions",
                column: "media_id");

            migrationBuilder.CreateIndex(
                name: "ix_recommendation_impressions_shown_at_utc",
                table: "recommendation_impressions",
                column: "shown_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_recommendation_impressions_user_id_media_id_shown_at_utc",
                table: "recommendation_impressions",
                columns: new[] { "user_id", "media_id", "shown_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_shadow_comparisons_created_at_utc",
                table: "shadow_comparisons",
                column: "created_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_shadow_comparisons_surface_created_at_utc",
                table: "shadow_comparisons",
                columns: new[] { "surface", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recommendation_impressions");

            migrationBuilder.DropTable(
                name: "shadow_comparisons");
        }
    }
}
