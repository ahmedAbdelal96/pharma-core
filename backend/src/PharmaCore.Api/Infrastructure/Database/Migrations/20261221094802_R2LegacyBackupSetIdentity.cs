using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R2LegacyBackupSetIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots");

            migrationBuilder.DropIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint_map~",
                table: "legacy_import_runs");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots",
                columns: new[] { "source_lineage_id", "backup_fingerprint", "backup_set_position", "mapping_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint_map~",
                table: "legacy_import_runs",
                columns: new[] { "source_lineage_id", "backup_fingerprint", "mapping_version" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots");

            migrationBuilder.DropIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint_map~",
                table: "legacy_import_runs");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots",
                columns: new[] { "source_lineage_id", "backup_fingerprint", "mapping_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint_map~",
                table: "legacy_import_runs",
                columns: new[] { "source_lineage_id", "backup_fingerprint", "mapping_version" },
                unique: true);
        }
    }
}
