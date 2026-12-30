using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class OwnerPriorities20261230 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "alternative_data_status",
                table: "catalog_products",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Undocumented");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "alternative_data_verified_at_utc",
                table: "catalog_products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "alternative_data_verified_by_user_id",
                table: "catalog_products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "dosage_form_code",
                table: "catalog_products",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "duplicate_merges",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    loser_id = table.Column<Guid>(type: "uuid", nullable: false),
                    survivor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    before_json = table.Column<string>(type: "text", nullable: false),
                    repoint_counts_json = table.Column<string>(type: "text", nullable: false),
                    choices_json = table.Column<string>(type: "text", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_duplicate_merges", x => x.id);
                    table.CheckConstraint("ck_duplicate_merges_type", "entity_type IN ('Product','Customer','Supplier')");
                    table.ForeignKey(
                        name: "FK_duplicate_merges_user_accounts_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "field_acceptance_attestations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    result = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    attested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attested_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_field_acceptance_attestations", x => x.id);
                    table.CheckConstraint("ck_field_acceptance_result", "result IN ('Passed','Failed','Pending')");
                    table.ForeignKey(
                        name: "FK_field_acceptance_attestations_platform_installations_platfo~",
                        column: x => x.platform_installation_id,
                        principalTable: "platform_installations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_field_acceptance_attestations_user_accounts_attested_by_use~",
                        column: x => x.attested_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_active_ingredients",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ingredient_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ingredient_normalized = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    strength_value = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: true),
                    strength_unit_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    strength_text = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    match_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_active_ingredients", x => x.id);
                    table.ForeignKey(
                        name: "FK_product_active_ingredients_catalog_products_catalog_product~",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_label_print_queue_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_sale_price_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_text_snapshot = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    barcode_value_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    barcode_kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    expiry_date_snapshot = table.Column<DateOnly>(type: "date", nullable: true),
                    batch_reference_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    source_reference_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    printed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    printed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelled_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_label_print_queue_items", x => x.id);
                    table.CheckConstraint("ck_label_queue_quantity", "quantity BETWEEN 1 AND 1000");
                    table.CheckConstraint("ck_label_queue_source", "source IN ('BulkPrice','Purchase','SinglePrice','Manual')");
                    table.ForeignKey(
                        name: "FK_product_label_print_queue_items_catalog_products_catalog_pr~",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_label_print_queue_items_product_sale_prices_product~",
                        column: x => x.product_sale_price_id,
                        principalTable: "product_sale_prices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_label_print_queue_items_unit_definitions_unit_defin~",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_label_print_queue_items_user_accounts_created_by_us~",
                        column: x => x.created_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_price_bulk_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    changed_count = table.Column<int>(type: "integer", nullable: false),
                    unchanged_count = table.Column<int>(type: "integer", nullable: false),
                    result_json = table.Column<string>(type: "text", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_price_bulk_batches", x => x.id);
                    table.ForeignKey(
                        name: "FK_product_price_bulk_batches_user_accounts_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "purchase_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    close_short_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sent_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_orders", x => x.id);
                    table.ForeignKey(
                        name: "FK_purchase_orders_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_orders_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_orders_user_accounts_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "purchase_order_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_number = table.Column<int>(type: "integer", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordered_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ordered_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    expected_public_price = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    expected_discount_percent = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    supplier_product_code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    source_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    inventory_shortage_id = table.Column<Guid>(type: "uuid", nullable: true),
                    product_store_minimum_stock_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_unit_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    source_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_order_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_purchase_order_lines_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_lines_inventory_shortages_inventory_shortage~",
                        column: x => x.inventory_shortage_id,
                        principalTable: "inventory_shortages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_lines_product_store_minimum_stocks_product_s~",
                        column: x => x.product_store_minimum_stock_id,
                        principalTable: "product_store_minimum_stocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_lines_purchase_orders_purchase_order_id",
                        column: x => x.purchase_order_id,
                        principalTable: "purchase_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_lines_unit_definitions_source_unit_definitio~",
                        column: x => x.source_unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_lines_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "purchase_order_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_order_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    bonus_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    bonus_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_order_allocations", x => x.id);
                    table.ForeignKey(
                        name: "FK_purchase_order_allocations_purchase_documents_purchase_docu~",
                        column: x => x.purchase_document_id,
                        principalTable: "purchase_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_allocations_purchase_order_lines_purchase_or~",
                        column: x => x.purchase_order_line_id,
                        principalTable: "purchase_order_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_order_allocations_user_accounts_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_catalog_products_alternative_data_status_dosage_form_code",
                table: "catalog_products",
                columns: new[] { "alternative_data_status", "dosage_form_code" });

            migrationBuilder.CreateIndex(
                name: "IX_duplicate_merges_created_by_user_id",
                table: "duplicate_merges",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_duplicate_merges_entity_type_loser_id",
                table: "duplicate_merges",
                columns: new[] { "entity_type", "loser_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_duplicate_merges_entity_type_survivor_id",
                table: "duplicate_merges",
                columns: new[] { "entity_type", "survivor_id" });

            migrationBuilder.CreateIndex(
                name: "IX_duplicate_merges_idempotency_key",
                table: "duplicate_merges",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_field_acceptance_attestations_attested_by_user_id",
                table: "field_acceptance_attestations",
                column: "attested_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_field_acceptance_attestations_platform_installation_id_item~",
                table: "field_acceptance_attestations",
                columns: new[] { "platform_installation_id", "item_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_active_ingredients_catalog_product_id_match_key",
                table: "product_active_ingredients",
                columns: new[] { "catalog_product_id", "match_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_active_ingredients_match_key",
                table: "product_active_ingredients",
                column: "match_key");

            migrationBuilder.CreateIndex(
                name: "IX_product_label_print_queue_items_catalog_product_id_product_~",
                table: "product_label_print_queue_items",
                columns: new[] { "catalog_product_id", "product_sale_price_id", "source", "source_reference_id" },
                unique: true,
                filter: "status = 'Pending' AND product_sale_price_id IS NOT NULL AND source_reference_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_product_label_print_queue_items_created_by_user_id",
                table: "product_label_print_queue_items",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_label_print_queue_items_product_sale_price_id",
                table: "product_label_print_queue_items",
                column: "product_sale_price_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_label_print_queue_items_status_created_at_utc",
                table: "product_label_print_queue_items",
                columns: new[] { "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_product_label_print_queue_items_unit_definition_id",
                table: "product_label_print_queue_items",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_price_bulk_batches_created_by_user_id",
                table: "product_price_bulk_batches",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_price_bulk_batches_idempotency_key",
                table: "product_price_bulk_batches",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_allocations_created_by_user_id",
                table: "purchase_order_allocations",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_allocations_purchase_document_id",
                table: "purchase_order_allocations",
                column: "purchase_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_allocations_purchase_order_line_id_purchase_~",
                table: "purchase_order_allocations",
                columns: new[] { "purchase_order_line_id", "purchase_document_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_lines_catalog_product_id",
                table: "purchase_order_lines",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_lines_inventory_shortage_id",
                table: "purchase_order_lines",
                column: "inventory_shortage_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_lines_product_store_minimum_stock_id",
                table: "purchase_order_lines",
                column: "product_store_minimum_stock_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_lines_purchase_order_id_line_number",
                table: "purchase_order_lines",
                columns: new[] { "purchase_order_id", "line_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_lines_source_unit_definition_id",
                table: "purchase_order_lines",
                column: "source_unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_order_lines_unit_definition_id",
                table: "purchase_order_lines",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_created_by_user_id",
                table: "purchase_orders",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_idempotency_key",
                table: "purchase_orders",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_order_number",
                table: "purchase_orders",
                column: "order_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_status_created_at_utc",
                table: "purchase_orders",
                columns: new[] { "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_store_location_id",
                table: "purchase_orders",
                column: "store_location_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_orders_supplier_id_status",
                table: "purchase_orders",
                columns: new[] { "supplier_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "duplicate_merges");

            migrationBuilder.DropTable(
                name: "field_acceptance_attestations");

            migrationBuilder.DropTable(
                name: "product_active_ingredients");

            migrationBuilder.DropTable(
                name: "product_label_print_queue_items");

            migrationBuilder.DropTable(
                name: "product_price_bulk_batches");

            migrationBuilder.DropTable(
                name: "purchase_order_allocations");

            migrationBuilder.DropTable(
                name: "purchase_order_lines");

            migrationBuilder.DropTable(
                name: "purchase_orders");

            migrationBuilder.DropIndex(
                name: "IX_catalog_products_alternative_data_status_dosage_form_code",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "alternative_data_status",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "alternative_data_verified_at_utc",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "alternative_data_verified_by_user_id",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "dosage_form_code",
                table: "catalog_products");
        }
    }
}
