using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyImportRefreshSafety : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "backup_set_position",
                table: "legacy_import_source_snapshots",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_current_baseline",
                table: "legacy_import_source_snapshots",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_is_current~",
                table: "legacy_import_source_snapshots",
                columns: new[] { "source_lineage_id", "is_current_baseline" },
                unique: true,
                filter: "is_current_baseline = TRUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_is_current~",
                table: "legacy_import_source_snapshots");

            migrationBuilder.DropColumn(
                name: "backup_set_position",
                table: "legacy_import_source_snapshots");

            migrationBuilder.DropColumn(
                name: "is_current_baseline",
                table: "legacy_import_source_snapshots");
        }
    }
}
