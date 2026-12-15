using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyCatalogOperationalReadiness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_legacy_product_observations_barcode",
                table: "legacy_product_observations");

            migrationBuilder.DropIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots");

            migrationBuilder.DropIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "barcode",
                table: "legacy_product_observations");

            migrationBuilder.AddColumn<string>(
                name: "print_barcode_flag_raw",
                table: "legacy_product_observations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unit2_sell_price_text",
                table: "legacy_product_observations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unit3_sell_price_text",
                table: "legacy_product_observations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mapping_version",
                table: "legacy_import_source_snapshots",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "source_status_raw",
                table: "legacy_catalog_reference_candidates",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_operational_review_reason",
                table: "catalog_products",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_operational_status",
                table: "catalog_products",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "UNASSESSED");

            migrationBuilder.AddColumn<string>(
                name: "legacy_print_barcode_flag_raw",
                table: "catalog_products",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit2_sell_price_candidate",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit3_sell_price_candidate",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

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

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalog_products_legacy_operational_status_valid",
                table: "catalog_products",
                sql: "legacy_operational_status IN ('UNASSESSED', 'READY', 'REVIEW', 'INACTIVE', 'MANUAL')");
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

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalog_products_legacy_operational_status_valid",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "print_barcode_flag_raw",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "unit2_sell_price_text",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "unit3_sell_price_text",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "mapping_version",
                table: "legacy_import_source_snapshots");

            migrationBuilder.DropColumn(
                name: "source_status_raw",
                table: "legacy_catalog_reference_candidates");

            migrationBuilder.DropColumn(
                name: "legacy_operational_review_reason",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_operational_status",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_print_barcode_flag_raw",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit2_sell_price_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit3_sell_price_candidate",
                table: "catalog_products");

            migrationBuilder.AddColumn<string>(
                name: "barcode",
                table: "legacy_product_observations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_product_observations_barcode",
                table: "legacy_product_observations",
                column: "barcode");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots",
                columns: new[] { "source_lineage_id", "backup_fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint",
                table: "legacy_import_runs",
                columns: new[] { "source_lineage_id", "backup_fingerprint" },
                unique: true);
        }
    }
}
