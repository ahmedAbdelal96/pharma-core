using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryCoreFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "store_locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    name_ar = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    name_en = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    lifecycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    legacy_source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_active_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_store_locations", x => x.id);
                    table.CheckConstraint("ck_store_locations_lifecycle_valid", "lifecycle IN ('Draft', 'Active', 'Inactive', 'Unknown')");
                    table.CheckConstraint("ck_store_locations_name_ar_non_empty", "btrim(name_ar) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "stock_count_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    scope_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    expected_as_of_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_sessions", x => x.id);
                    table.ForeignKey(
                        name: "FK_stock_count_sessions_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_identities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    batch_identity_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    batch_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    legacy_counter_id = table.Column<long>(type: "bigint", nullable: true),
                    stock_identity_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    provenance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    legacy_source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_identities", x => x.id);
                    table.CheckConstraint("ck_stock_identities_batch_status_valid", "batch_identity_status IN ('Verified', 'Absent', 'Unknown', 'NotSupplied')");
                    table.CheckConstraint("ck_stock_identities_key_non_empty", "btrim(stock_identity_key) <> ''");
                    table.ForeignKey(
                        name: "FK_stock_identities_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_identities_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_identities_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "legacy_stock_snapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    legacy_store_id = table.Column<long>(type: "bigint", nullable: true),
                    legacy_product_id = table.Column<long>(type: "bigint", nullable: true),
                    legacy_counter_id = table.Column<long>(type: "bigint", nullable: true),
                    raw_quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    raw_expiry_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    parsed_quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    parsed_expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    mapping_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    reconciliation_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reject_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    target_store_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_stock_identity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_observed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_stock_snapshots", x => x.id);
                    table.CheckConstraint("ck_legacy_stock_snapshots_source_non_empty", "btrim(source_system) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_stock_snapshots_stock_identities_target_stock_identi~",
                        column: x => x.target_stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_legacy_stock_snapshots_store_locations_target_store_locatio~",
                        column: x => x.target_store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "opening_stock_baselines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reconciliation_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    raw_quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    normalized_quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    source_snapshot_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    source_snapshot_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    mapping_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    decision_codes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reconciliation_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_opening_stock_baselines", x => x.id);
                    table.CheckConstraint("ck_opening_baselines_mapping_version_non_empty", "btrim(mapping_version) <> ''");
                    table.CheckConstraint("ck_opening_baselines_raw_quantity_non_empty", "btrim(raw_quantity_text) <> ''");
                    table.ForeignKey(
                        name: "FK_opening_stock_baselines_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_opening_stock_baselines_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_balances",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    evidence_source = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    as_of_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_balances", x => x.id);
                    table.CheckConstraint("ck_stock_balances_quantity_finite", "quantity = quantity");
                    table.ForeignKey(
                        name: "FK_stock_balances_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    counted_quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    counted_quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    expected_quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    variance_quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    review_state = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_stock_count_lines_stock_count_sessions_stock_count_session_~",
                        column: x => x.stock_count_session_id,
                        principalTable: "stock_count_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_stock_count_lines_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    packaging_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    packaging_version_number = table.Column<int>(type: "integer", nullable: true),
                    conversion_outcome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    movement_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source_module = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_line_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    posting_version = table.Column<int>(type: "integer", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversal_of_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    effective_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    posted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_movements", x => x.id);
                    table.CheckConstraint("ck_stock_movements_idempotency_non_empty", "btrim(idempotency_key) <> ''");
                    table.CheckConstraint("ck_stock_movements_posting_version_positive", "posting_version > 0");
                    table.CheckConstraint("ck_stock_movements_source_document_non_empty", "btrim(source_document_id) <> ''");
                    table.CheckConstraint("ck_stock_movements_source_module_non_empty", "btrim(source_module) <> ''");
                    table.ForeignKey(
                        name: "FK_stock_movements_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_movements_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_movements_stock_movements_reversal_of_movement_id",
                        column: x => x.reversal_of_movement_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_movements_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_movements_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_stock_snapshots_legacy_store_id_legacy_product_id",
                table: "legacy_stock_snapshots",
                columns: new[] { "legacy_store_id", "legacy_product_id" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_stock_snapshots_source_system_source_table_source_re~",
                table: "legacy_stock_snapshots",
                columns: new[] { "source_system", "source_table", "source_record_id", "mapping_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_stock_snapshots_target_stock_identity_id",
                table: "legacy_stock_snapshots",
                column: "target_stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_stock_snapshots_target_store_location_id_target_stoc~",
                table: "legacy_stock_snapshots",
                columns: new[] { "target_store_location_id", "target_stock_identity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_opening_stock_baselines_idempotency_key",
                table: "opening_stock_baselines",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_opening_stock_baselines_source_system_source_table_source_r~",
                table: "opening_stock_baselines",
                columns: new[] { "source_system", "source_table", "source_record_id", "mapping_version" },
                unique: true,
                filter: "source_system IS NOT NULL AND source_table IS NOT NULL AND source_record_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_opening_stock_baselines_stock_identity_id_status",
                table: "opening_stock_baselines",
                columns: new[] { "stock_identity_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_opening_stock_baselines_unit_definition_id",
                table: "opening_stock_baselines",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_balances_stock_identity_id",
                table: "stock_balances",
                column: "stock_identity_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_lines_stock_count_session_id_stock_identity_id",
                table: "stock_count_lines",
                columns: new[] { "stock_count_session_id", "stock_identity_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_lines_stock_identity_id",
                table: "stock_count_lines",
                column: "stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_sessions_store_location_id_status_created_at_utc",
                table: "stock_count_sessions",
                columns: new[] { "store_location_id", "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_catalog_product_id_store_location_id",
                table: "stock_identities",
                columns: new[] { "catalog_product_id", "store_location_id" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_legacy_source_system_legacy_source_table_l~",
                table: "stock_identities",
                columns: new[] { "legacy_source_system", "legacy_source_table", "legacy_source_id" },
                unique: true,
                filter: "legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_stock_identity_key",
                table: "stock_identities",
                column: "stock_identity_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_store_location_id_expiry_date",
                table: "stock_identities",
                columns: new[] { "store_location_id", "expiry_date" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_unit_definition_id",
                table: "stock_identities",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_catalog_product_id",
                table: "stock_movements",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_idempotency_key",
                table: "stock_movements",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_reversal_of_movement_id",
                table: "stock_movements",
                column: "reversal_of_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_stock_identity_id_effective_at_utc_id",
                table: "stock_movements",
                columns: new[] { "stock_identity_id", "effective_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_store_location_id_catalog_product_id_effect~",
                table: "stock_movements",
                columns: new[] { "store_location_id", "catalog_product_id", "effective_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_unit_definition_id",
                table: "stock_movements",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_store_locations_code",
                table: "store_locations",
                column: "code",
                unique: true,
                filter: "code IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_store_locations_legacy_source_system_legacy_source_table_le~",
                table: "store_locations",
                columns: new[] { "legacy_source_system", "legacy_source_table", "legacy_source_id" },
                unique: true,
                filter: "legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");

            migrationBuilder.Sql("""
                INSERT INTO permissions (id, code, name_en, name_ar, module, sensitivity, is_active, created_at_utc, updated_at_utc)
                VALUES
                    ('5e3c5fce-510c-867f-6b54-05875b4820a9', 'inventory.stores.view', 'inventory.stores.view', 'عرض المخازن', 'inventory', 'Low', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('1a71ecdf-91f8-467e-ea31-95cb5ae492fa', 'inventory.stores.manage', 'inventory.stores.manage', 'إدارة المخازن', 'inventory', 'Medium', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('e5277147-69db-8f86-4141-c721aab79343', 'inventory.opening.prepare', 'inventory.opening.prepare', 'تجهيز رصيد البداية', 'inventory', 'High', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('f5a8dda9-dd78-9338-296c-7113c27e31de', 'inventory.opening.approve', 'inventory.opening.approve', 'اعتماد رصيد البداية', 'inventory', 'Critical', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
                ON CONFLICT (code) DO NOTHING;

                INSERT INTO role_permissions (role_id, permission_id)
                SELECT roles.id, permissions.id
                FROM roles
                CROSS JOIN permissions
                WHERE roles.code IN ('OWNER', 'MANAGER', 'INVENTORY_CTRL')
                  AND permissions.code IN ('inventory.stores.view', 'inventory.stores.manage', 'inventory.opening.prepare')
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM role_permissions
                USING permissions
                WHERE role_permissions.permission_id = permissions.id
                  AND permissions.code IN ('inventory.stores.view', 'inventory.stores.manage', 'inventory.opening.prepare', 'inventory.opening.approve');
                DELETE FROM permissions
                WHERE code IN ('inventory.stores.view', 'inventory.stores.manage', 'inventory.opening.prepare', 'inventory.opening.approve');
                """);

            migrationBuilder.DropTable(
                name: "legacy_stock_snapshots");

            migrationBuilder.DropTable(
                name: "opening_stock_baselines");

            migrationBuilder.DropTable(
                name: "stock_balances");

            migrationBuilder.DropTable(
                name: "stock_count_lines");

            migrationBuilder.DropTable(
                name: "stock_movements");

            migrationBuilder.DropTable(
                name: "stock_count_sessions");

            migrationBuilder.DropTable(
                name: "stock_identities");

            migrationBuilder.DropTable(
                name: "store_locations");
        }
    }
}
