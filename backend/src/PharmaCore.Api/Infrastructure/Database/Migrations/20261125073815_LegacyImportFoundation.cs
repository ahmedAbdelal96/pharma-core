using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyImportFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "legacy_import_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    backup_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    source_lineage_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_database_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    backup_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    mapping_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ProductRowCount = table.Column<int>(type: "integer", nullable: false),
                    InventoryRowCount = table.Column<int>(type: "integer", nullable: false),
                    NewCount = table.Column<int>(type: "integer", nullable: false),
                    ChangedCount = table.Column<int>(type: "integer", nullable: false),
                    UnchangedCount = table.Column<int>(type: "integer", nullable: false),
                    ReviewCount = table.Column<int>(type: "integer", nullable: false),
                    MissingCount = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_import_runs", x => x.id);
                    table.CheckConstraint("ck_legacy_import_runs_backup_fingerprint_non_empty", "btrim(backup_fingerprint) <> ''");
                    table.CheckConstraint("ck_legacy_import_runs_mapping_version_non_empty", "btrim(mapping_version) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "legacy_product_mappings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_lineage_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    target_product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    current_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    last_observed_snapshot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_product_mappings", x => x.id);
                    table.CheckConstraint("ck_legacy_product_mappings_source_non_empty", "btrim(source_lineage_id) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "legacy_import_changes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    domain = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    change_kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    previous_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    current_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    review_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_import_changes", x => x.id);
                    table.CheckConstraint("ck_legacy_import_changes_source_non_empty", "btrim(domain) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_import_changes_legacy_import_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "legacy_import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "legacy_import_source_snapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_lineage_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_database_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    backup_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    backup_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    analysis_database_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    schema_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_read_only_verified = table.Column<bool>(type: "boolean", nullable: false),
                    backup_started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    captured_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_import_source_snapshots", x => x.id);
                    table.CheckConstraint("ck_legacy_import_source_snapshots_lineage_non_empty", "btrim(source_lineage_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_import_source_snapshots_legacy_import_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "legacy_import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "legacy_inventory_observations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    canonical_source_key_json = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    row_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LegacyStoreId = table.Column<long>(type: "bigint", nullable: true),
                    LegacyProductId = table.Column<long>(type: "bigint", nullable: true),
                    LegacyCounterId = table.Column<long>(type: "bigint", nullable: true),
                    LegacyVendorId = table.Column<long>(type: "bigint", nullable: true),
                    raw_quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    raw_buy_price_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    raw_sell_price_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    raw_tax_price_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    raw_expiry_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    raw_insert_date_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    raw_update_date_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    review_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    change_kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_inventory_observations", x => x.id);
                    table.CheckConstraint("ck_legacy_inventory_observations_source_non_empty", "btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_inventory_observations_legacy_import_source_snapshot~",
                        column: x => x.source_snapshot_id,
                        principalTable: "legacy_import_source_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "legacy_product_observations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    canonical_source_key_json = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    row_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    scientific_name = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    product_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    fast_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    internal_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    barcode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CompanyId = table.Column<long>(type: "bigint", nullable: true),
                    GroupId = table.Column<long>(type: "bigint", nullable: true),
                    DescriptionId = table.Column<long>(type: "bigint", nullable: true),
                    SiteId = table.Column<long>(type: "bigint", nullable: true),
                    unit1_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit2_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit3_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit1_part2_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit1_part3_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sale_unit_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sell_price_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    buy_price_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    tax_price_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    active_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    deleted_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    has_expiry_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    review_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    change_kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_product_observations", x => x.id);
                    table.CheckConstraint("ck_legacy_product_observations_source_non_empty", "btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_product_observations_legacy_import_source_snapshots_~",
                        column: x => x.source_snapshot_id,
                        principalTable: "legacy_import_source_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_changes_run_id_change_kind",
                table: "legacy_import_changes",
                columns: new[] { "run_id", "change_kind" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_changes_run_id_domain_source_table_source_rec~",
                table: "legacy_import_changes",
                columns: new[] { "run_id", "domain", "source_table", "source_record_id", "change_kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_runs_source_lineage_id_backup_fingerprint",
                table: "legacy_import_runs",
                columns: new[] { "source_lineage_id", "backup_fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_source_snapshots_run_id",
                table: "legacy_import_source_snapshots",
                column: "run_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_import_source_snapshots_source_lineage_id_backup_fin~",
                table: "legacy_import_source_snapshots",
                columns: new[] { "source_lineage_id", "backup_fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_inventory_observations_LegacyStoreId_LegacyProductId",
                table: "legacy_inventory_observations",
                columns: new[] { "LegacyStoreId", "LegacyProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_inventory_observations_source_snapshot_id_source_tab~",
                table: "legacy_inventory_observations",
                columns: new[] { "source_snapshot_id", "source_table", "source_record_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_product_mappings_source_lineage_id_source_table_sour~",
                table: "legacy_product_mappings",
                columns: new[] { "source_lineage_id", "source_table", "source_record_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_product_observations_barcode",
                table: "legacy_product_observations",
                column: "barcode");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_product_observations_source_snapshot_id_source_table~",
                table: "legacy_product_observations",
                columns: new[] { "source_snapshot_id", "source_table", "source_record_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_import_changes");

            migrationBuilder.DropTable(
                name: "legacy_inventory_observations");

            migrationBuilder.DropTable(
                name: "legacy_product_mappings");

            migrationBuilder.DropTable(
                name: "legacy_product_observations");

            migrationBuilder.DropTable(
                name: "legacy_import_source_snapshots");

            migrationBuilder.DropTable(
                name: "legacy_import_runs");
        }
    }
}
