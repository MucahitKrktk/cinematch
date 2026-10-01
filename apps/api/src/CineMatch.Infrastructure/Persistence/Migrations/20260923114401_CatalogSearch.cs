using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CineMatch.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.AddColumn<string>(
                name: "search_text",
                table: "people",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "search_text",
                table: "media",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_people_search_text",
                table: "people",
                column: "search_text")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_media_original_language",
                table: "media",
                column: "original_language");

            migrationBuilder.CreateIndex(
                name: "ix_media_release_date",
                table: "media",
                column: "release_date",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_media_search_text",
                table: "media",
                column: "search_text")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            // Backfill existing rows. Approximates SearchText.Normalize (Turkish/diacritic folding + lower case);
            // the next catalog sync rewrites every row with the exact C# normalization.
            const string fold = "regexp_replace(lower(translate({0}, 'İIıŞşĞğÜüÖöÇçÂâÎîÛûŌōÉéÈèÊêÁáÀàÄäÍíÓóÚúÑñ', 'iiissgguuooccaaiiuuooeeeeeeaaaaaaiioouunn')), '[^a-z0-9]+', ' ', 'g')";
            migrationBuilder.Sql($"UPDATE media SET search_text = trim({string.Format(fold, "concat_ws(' ', title, original_title, localized_title)")});");
            migrationBuilder.Sql($"UPDATE people SET search_text = trim({string.Format(fold, "name")});");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_people_search_text",
                table: "people");

            migrationBuilder.DropIndex(
                name: "ix_media_original_language",
                table: "media");

            migrationBuilder.DropIndex(
                name: "ix_media_release_date",
                table: "media");

            migrationBuilder.DropIndex(
                name: "ix_media_search_text",
                table: "media");

            migrationBuilder.DropColumn(
                name: "search_text",
                table: "people");

            migrationBuilder.DropColumn(
                name: "search_text",
                table: "media");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
