using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class OwnerFoundation20261230 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_movements_catalog_product_id",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cashier_shifts_status",
                table: "cashier_shifts");

            migrationBuilder.AddColumn<decimal>(
                name: "max_sales_discount_amount",
                table: "user_accounts",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "max_sales_discount_percent",
                table: "user_accounts",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxPayableLimit",
                table: "suppliers",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LastDiscountPercent",
                table: "supplier_product_associations",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LastPublicPrice",
                table: "supplier_product_associations",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastPurchaseLineId",
                table: "supplier_product_associations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastTermsAtUtc",
                table: "supplier_product_associations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "balance_after_exact_denominator",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "balance_after_exact_numerator",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "balance_before_exact_denominator",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "balance_before_exact_numerator",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "stock_count_item_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at_utc",
                table: "stock_count_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "completed_by_user_id",
                table: "stock_count_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "stock_count_sessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Random");

            migrationBuilder.AlterColumn<Guid>(
                name: "original_sale_id",
                table: "sale_returns",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "customer_id",
                table: "sale_returns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "refund_method",
                table: "sale_returns",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "store_location_id",
                table: "sale_returns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "total_refund_amount",
                table: "sale_returns",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AlterColumn<Guid>(
                name: "original_sale_line_id",
                table: "sale_return_lines",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "catalog_product_id",
                table: "sale_return_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "refund_unit_price",
                table: "sale_return_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "stock_identity_id",
                table: "sale_return_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "unit_definition_id",
                table: "sale_return_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "additional_charge_total",
                table: "sale_documents",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "additional_charge_total_text",
                table: "sale_documents",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "0");

            migrationBuilder.AddColumn<string>(
                name: "additional_charges_json",
                table: "sale_documents",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "print_sales_invoices",
                table: "receipt_print_configs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercent",
                table: "purchase_lines",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PublicPrice",
                table: "purchase_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HeldAtUtc",
                table: "purchase_documents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "HeldByUserId",
                table: "purchase_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PaidAmount",
                table: "purchase_documents",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMode",
                table: "purchase_documents",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Credit");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PostedAtUtc",
                table: "purchase_documents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PostedByUserId",
                table: "purchase_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceNumber",
                table: "purchase_documents",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedByUserId",
                table: "purchase_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "base_unit_definition_id",
                table: "product_sale_prices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "price_kind",
                table: "product_sale_prices",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "ManualFixed");

            migrationBuilder.AddColumn<bool>(
                name: "is_expiry_tracked",
                table: "catalog_products",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "closed_without_count",
                table: "cashier_shifts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "customer_credit_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    remaining_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    original_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    remaining_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source_module = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    account_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_credit_entries", x => x.id);
                    table.CheckConstraint("ck_customer_credit_entries_amounts", "original_amount > 0 AND remaining_amount >= 0 AND remaining_amount <= original_amount");
                    table.ForeignKey(
                        name: "FK_customer_credit_entries_account_movements_account_movement_~",
                        column: x => x.account_movement_id,
                        principalTable: "account_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_credit_entries_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "held_sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Held"),
                    payment_method = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: "CashDrawer"),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    invoice_discount_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    invoice_discount_value_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    invoice_discount_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    additional_charges_json = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    completed_sale_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_held_sales", x => x.id);
                    table.ForeignKey(
                        name: "FK_held_sales_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_held_sales_sale_documents_completed_sale_document_id",
                        column: x => x.completed_sale_document_id,
                        principalTable: "sale_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_held_sales_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sale_line_stock_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inventory_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    exact_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    exact_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    expiry_date_text = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    batch_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    cost_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_line_stock_allocations", x => x.id);
                    table.ForeignKey(
                        name: "FK_sale_line_stock_allocations_sale_lines_sale_line_id",
                        column: x => x.sale_line_id,
                        principalTable: "sale_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_sale_line_stock_allocations_stock_identities_stock_identity~",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sale_line_stock_allocations_stock_movements_inventory_movem~",
                        column: x => x.inventory_movement_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Posted"),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    expected_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    before_exact_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    before_exact_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    after_exact_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    after_exact_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    packaging_snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                    counted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    counted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_stock_count_items_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_count_items_stock_count_sessions_stock_count_session_~",
                        column: x => x.stock_count_session_id,
                        principalTable: "stock_count_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_scope_products",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_scope_products", x => x.id);
                    table.ForeignKey(
                        name: "FK_stock_count_scope_products_catalog_products_catalog_product~",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_count_scope_products_stock_count_sessions_stock_count~",
                        column: x => x.stock_count_session_id,
                        principalTable: "stock_count_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "customer_credit_consumptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_credit_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source_module = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_credit_consumptions", x => x.id);
                    table.CheckConstraint("ck_customer_credit_consumptions_amount", "amount > 0");
                    table.ForeignKey(
                        name: "FK_customer_credit_consumptions_customer_credit_entries_custom~",
                        column: x => x.customer_credit_entry_id,
                        principalTable: "customer_credit_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "held_sale_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    held_sale_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_number = table.Column<int>(type: "integer", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_id = table.Column<Guid>(type: "uuid", nullable: true),
                    product_name_ar_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    unit_name_ar_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    unit_price_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    discount_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    discount_value_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    discount_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    price_override_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_held_sale_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_held_sale_lines_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_held_sale_lines_held_sales_held_sale_id",
                        column: x => x.held_sale_id,
                        principalTable: "held_sales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_held_sale_lines_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_held_sale_lines_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_item_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_stock_identity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_stock_identity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    before_expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    after_expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    batch_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    before_exact_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    before_exact_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    after_exact_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    after_exact_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    components_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_item_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_stock_count_item_lines_stock_count_items_stock_count_item_id",
                        column: x => x.stock_count_item_id,
                        principalTable: "stock_count_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_stock_count_item_lines_stock_identities_source_stock_identi~",
                        column: x => x.source_stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_count_item_lines_stock_identities_target_stock_identi~",
                        column: x => x.target_stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_catalog_product_id_effective_at_utc_id",
                table: "stock_movements",
                columns: new[] { "catalog_product_id", "effective_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_stock_count_item_id",
                table: "stock_movements",
                column: "stock_count_item_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_returns_customer_id",
                table: "sale_returns",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_returns_store_location_id",
                table: "sale_returns",
                column: "store_location_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_catalog_product_id",
                table: "sale_return_lines",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_stock_identity_id",
                table: "sale_return_lines",
                column: "stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_unit_definition_id",
                table: "sale_return_lines",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_sale_prices_base_unit_definition_id",
                table: "product_sale_prices",
                column: "base_unit_definition_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cashier_shifts_status",
                table: "cashier_shifts",
                sql: "status IN ('Open','Closed','NeedsReview','Reviewed','ClosedWithoutCount')");

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_consumptions_customer_credit_entry_id",
                table: "customer_credit_consumptions",
                column: "customer_credit_entry_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_consumptions_idempotency_key",
                table: "customer_credit_consumptions",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_consumptions_source_module_source_document_~",
                table: "customer_credit_consumptions",
                columns: new[] { "source_module", "source_document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_entries_account_movement_id",
                table: "customer_credit_entries",
                column: "account_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_entries_customer_id_remaining_amount_create~",
                table: "customer_credit_entries",
                columns: new[] { "customer_id", "remaining_amount", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_entries_idempotency_key",
                table: "customer_credit_entries",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_held_sale_lines_catalog_product_id",
                table: "held_sale_lines",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_held_sale_lines_held_sale_id_line_number",
                table: "held_sale_lines",
                columns: new[] { "held_sale_id", "line_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_held_sale_lines_stock_identity_id",
                table: "held_sale_lines",
                column: "stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_held_sale_lines_unit_definition_id",
                table: "held_sale_lines",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_held_sales_completed_sale_document_id",
                table: "held_sales",
                column: "completed_sale_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_held_sales_customer_id_status",
                table: "held_sales",
                columns: new[] { "customer_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_held_sales_idempotency_key",
                table: "held_sales",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_held_sales_status_updated_at_utc",
                table: "held_sales",
                columns: new[] { "status", "updated_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_held_sales_store_location_id",
                table: "held_sales",
                column: "store_location_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_line_stock_allocations_inventory_movement_id",
                table: "sale_line_stock_allocations",
                column: "inventory_movement_id",
                unique: true,
                filter: "inventory_movement_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_sale_line_stock_allocations_sale_line_id_stock_identity_id",
                table: "sale_line_stock_allocations",
                columns: new[] { "sale_line_id", "stock_identity_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_line_stock_allocations_stock_identity_id",
                table: "sale_line_stock_allocations",
                column: "stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_item_lines_source_stock_identity_id",
                table: "stock_count_item_lines",
                column: "source_stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_item_lines_stock_count_item_id",
                table: "stock_count_item_lines",
                column: "stock_count_item_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_item_lines_target_stock_identity_id",
                table: "stock_count_item_lines",
                column: "target_stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_catalog_product_id",
                table: "stock_count_items",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_idempotency_key",
                table: "stock_count_items",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_stock_count_session_id_catalog_product_id~",
                table: "stock_count_items",
                columns: new[] { "stock_count_session_id", "catalog_product_id", "counted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_scope_products_catalog_product_id",
                table: "stock_count_scope_products",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_scope_products_stock_count_session_id_catalog_p~",
                table: "stock_count_scope_products",
                columns: new[] { "stock_count_session_id", "catalog_product_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_product_sale_prices_unit_definitions_base_unit_definition_id",
                table: "product_sale_prices",
                column: "base_unit_definition_id",
                principalTable: "unit_definitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sale_return_lines_catalog_products_catalog_product_id",
                table: "sale_return_lines",
                column: "catalog_product_id",
                principalTable: "catalog_products",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sale_return_lines_stock_identities_stock_identity_id",
                table: "sale_return_lines",
                column: "stock_identity_id",
                principalTable: "stock_identities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sale_return_lines_unit_definitions_unit_definition_id",
                table: "sale_return_lines",
                column: "unit_definition_id",
                principalTable: "unit_definitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sale_returns_customers_customer_id",
                table: "sale_returns",
                column: "customer_id",
                principalTable: "customers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sale_returns_store_locations_store_location_id",
                table: "sale_returns",
                column: "store_location_id",
                principalTable: "store_locations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_stock_movements_stock_count_items_stock_count_item_id",
                table: "stock_movements",
                column: "stock_count_item_id",
                principalTable: "stock_count_items",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Preserve e-stock evidence while making the operational checkbox usable:
            // only an explicit legacy 0/false turns expiry tracking off. Unknown
            // values stay tracked (the safer pharmacy default) and raw evidence is kept.
            migrationBuilder.Sql("UPDATE catalog_products SET is_expiry_tracked = false WHERE lower(btrim(coalesce(legacy_product_has_expire_raw, ''))) IN ('0', 'false', 'no');");
            migrationBuilder.Sql("UPDATE purchase_documents SET \"SupplierInvoiceNumber\" = \"InvoiceNumber\" WHERE \"SupplierInvoiceNumber\" IS NULL;");
            migrationBuilder.Sql("UPDATE sale_return_lines SET catalog_product_id = sl.catalog_product_id, unit_definition_id = sl.unit_definition_id, stock_identity_id = sl.stock_identity_id FROM sale_lines sl WHERE sale_return_lines.original_sale_line_id = sl.id AND sale_return_lines.catalog_product_id IS NULL;");
            migrationBuilder.Sql("UPDATE sale_returns SET store_location_id = sd.store_location_id, customer_id = sd.customer_id FROM sale_documents sd WHERE sale_returns.original_sale_id = sd.id AND sale_returns.store_location_id IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_product_sale_prices_unit_definitions_base_unit_definition_id",
                table: "product_sale_prices");

            migrationBuilder.DropForeignKey(
                name: "FK_sale_return_lines_catalog_products_catalog_product_id",
                table: "sale_return_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_sale_return_lines_stock_identities_stock_identity_id",
                table: "sale_return_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_sale_return_lines_unit_definitions_unit_definition_id",
                table: "sale_return_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_sale_returns_customers_customer_id",
                table: "sale_returns");

            migrationBuilder.DropForeignKey(
                name: "FK_sale_returns_store_locations_store_location_id",
                table: "sale_returns");

            migrationBuilder.DropForeignKey(
                name: "FK_stock_movements_stock_count_items_stock_count_item_id",
                table: "stock_movements");

            migrationBuilder.DropTable(
                name: "customer_credit_consumptions");

            migrationBuilder.DropTable(
                name: "held_sale_lines");

            migrationBuilder.DropTable(
                name: "sale_line_stock_allocations");

            migrationBuilder.DropTable(
                name: "stock_count_item_lines");

            migrationBuilder.DropTable(
                name: "stock_count_scope_products");

            migrationBuilder.DropTable(
                name: "customer_credit_entries");

            migrationBuilder.DropTable(
                name: "held_sales");

            migrationBuilder.DropTable(
                name: "stock_count_items");

            migrationBuilder.DropIndex(
                name: "IX_stock_movements_catalog_product_id_effective_at_utc_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_stock_movements_stock_count_item_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_sale_returns_customer_id",
                table: "sale_returns");

            migrationBuilder.DropIndex(
                name: "IX_sale_returns_store_location_id",
                table: "sale_returns");

            migrationBuilder.DropIndex(
                name: "IX_sale_return_lines_catalog_product_id",
                table: "sale_return_lines");

            migrationBuilder.DropIndex(
                name: "IX_sale_return_lines_stock_identity_id",
                table: "sale_return_lines");

            migrationBuilder.DropIndex(
                name: "IX_sale_return_lines_unit_definition_id",
                table: "sale_return_lines");

            migrationBuilder.DropIndex(
                name: "IX_product_sale_prices_base_unit_definition_id",
                table: "product_sale_prices");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cashier_shifts_status",
                table: "cashier_shifts");

            migrationBuilder.DropColumn(
                name: "max_sales_discount_amount",
                table: "user_accounts");

            migrationBuilder.DropColumn(
                name: "max_sales_discount_percent",
                table: "user_accounts");

            migrationBuilder.DropColumn(
                name: "MaxPayableLimit",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LastDiscountPercent",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LastPublicPrice",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LastPurchaseLineId",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LastTermsAtUtc",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "balance_after_exact_denominator",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "balance_after_exact_numerator",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "balance_before_exact_denominator",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "balance_before_exact_numerator",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "stock_count_item_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "completed_at_utc",
                table: "stock_count_sessions");

            migrationBuilder.DropColumn(
                name: "completed_by_user_id",
                table: "stock_count_sessions");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "stock_count_sessions");

            migrationBuilder.DropColumn(
                name: "customer_id",
                table: "sale_returns");

            migrationBuilder.DropColumn(
                name: "refund_method",
                table: "sale_returns");

            migrationBuilder.DropColumn(
                name: "store_location_id",
                table: "sale_returns");

            migrationBuilder.DropColumn(
                name: "total_refund_amount",
                table: "sale_returns");

            migrationBuilder.DropColumn(
                name: "catalog_product_id",
                table: "sale_return_lines");

            migrationBuilder.DropColumn(
                name: "refund_unit_price",
                table: "sale_return_lines");

            migrationBuilder.DropColumn(
                name: "stock_identity_id",
                table: "sale_return_lines");

            migrationBuilder.DropColumn(
                name: "unit_definition_id",
                table: "sale_return_lines");

            migrationBuilder.DropColumn(
                name: "additional_charge_total",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "additional_charge_total_text",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "additional_charges_json",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "print_sales_invoices",
                table: "receipt_print_configs");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                table: "purchase_lines");

            migrationBuilder.DropColumn(
                name: "PublicPrice",
                table: "purchase_lines");

            migrationBuilder.DropColumn(
                name: "HeldAtUtc",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "HeldByUserId",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "PaidAmount",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "PaymentMode",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "PostedAtUtc",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "PostedByUserId",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceNumber",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "UpdatedByUserId",
                table: "purchase_documents");

            migrationBuilder.DropColumn(
                name: "base_unit_definition_id",
                table: "product_sale_prices");

            migrationBuilder.DropColumn(
                name: "price_kind",
                table: "product_sale_prices");

            migrationBuilder.DropColumn(
                name: "is_expiry_tracked",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "closed_without_count",
                table: "cashier_shifts");

            migrationBuilder.AlterColumn<Guid>(
                name: "original_sale_id",
                table: "sale_returns",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "original_sale_line_id",
                table: "sale_return_lines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_catalog_product_id",
                table: "stock_movements",
                column: "catalog_product_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cashier_shifts_status",
                table: "cashier_shifts",
                sql: "status IN ('Open','Closed','NeedsReview','Reviewed')");
        }
    }
}
