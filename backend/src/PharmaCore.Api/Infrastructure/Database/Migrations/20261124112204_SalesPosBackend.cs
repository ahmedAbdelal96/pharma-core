using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SalesPosBackend : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<long>(
                name: "sales_document_number_seq",
                startValue: 1L);

            migrationBuilder.CreateSequence<long>(
                name: "sales_return_document_number_seq",
                startValue: 1L);

            migrationBuilder.CreateTable(
                name: "customers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    credit_eligible = table.Column<bool>(type: "boolean", nullable: false),
                    credit_limit = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customers", x => x.id);
                    table.CheckConstraint("ck_customers_name_non_empty", "btrim(name_ar) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "financial_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    external_reference_masked = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    assigned_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_accounts", x => x.id);
                    table.CheckConstraint("ck_financial_accounts_name_non_empty", "btrim(name) <> ''");
                    table.ForeignKey(
                        name: "FK_financial_accounts_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_sale_prices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    effective_from_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_sale_prices", x => x.id);
                    table.CheckConstraint("ck_product_sale_prices_currency", "currency = 'EGP'");
                    table.CheckConstraint("ck_product_sale_prices_price_positive", "price > 0");
                    table.ForeignKey(
                        name: "FK_product_sale_prices_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_sale_prices_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "customer_receivables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    original_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    outstanding_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    original_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    outstanding_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_receivables", x => x.id);
                    table.CheckConstraint("ck_customer_receivables_amounts_non_negative", "original_amount >= 0 AND outstanding_amount >= 0 AND outstanding_amount <= original_amount");
                    table.ForeignKey(
                        name: "FK_customer_receivables_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sale_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_number = table.Column<long>(type: "bigint", nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    total = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    total_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    posted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    receipt_snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_documents", x => x.id);
                    table.CheckConstraint("ck_sale_documents_idempotency_non_empty", "btrim(idempotency_key) <> ''");
                    table.CheckConstraint("ck_sale_documents_total_non_negative", "total >= 0");
                    table.ForeignKey(
                        name: "FK_sale_documents_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sale_documents_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "account_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    movement_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source_module = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_line_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    operator_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    external_reconciliation_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_movements", x => x.id);
                    table.CheckConstraint("ck_account_movements_amount_non_zero", "amount <> 0");
                    table.CheckConstraint("ck_account_movements_source_non_empty", "btrim(source_module) <> '' AND btrim(source_document_id) <> ''");
                    table.ForeignKey(
                        name: "FK_account_movements_financial_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "financial_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sale_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_number = table.Column<int>(type: "integer", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name_ar_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    unit_name_ar_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    exact_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    exact_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    unit_price_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    line_total = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    line_total_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    packaging_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    packaging_version_number = table.Column<int>(type: "integer", nullable: false),
                    inventory_movement_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_sale_lines_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sale_lines_sale_documents_sale_document_id",
                        column: x => x.sale_document_id,
                        principalTable: "sale_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_sale_lines_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sale_lines_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sale_payment_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operator_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_payment_allocations", x => x.id);
                    table.ForeignKey(
                        name: "FK_sale_payment_allocations_sale_documents_sale_document_id",
                        column: x => x.sale_document_id,
                        principalTable: "sale_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sale_print_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    client_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_print_attempts", x => x.id);
                    table.ForeignKey(
                        name: "FK_sale_print_attempts_sale_documents_sale_document_id",
                        column: x => x.sale_document_id,
                        principalTable: "sale_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sale_returns",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_number = table.Column<long>(type: "bigint", nullable: false),
                    original_sale_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_returns", x => x.id);
                    table.ForeignKey(
                        name: "FK_sale_returns_sale_documents_original_sale_id",
                        column: x => x.original_sale_id,
                        principalTable: "sale_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sale_return_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_return_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_sale_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity_text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    exact_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    exact_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    disposition = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    inventory_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    refund_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_return_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_sale_return_lines_sale_lines_original_sale_line_id",
                        column: x => x.original_sale_line_id,
                        principalTable: "sale_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sale_return_lines_sale_returns_sale_return_id",
                        column: x => x.sale_return_id,
                        principalTable: "sale_returns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_account_id",
                table: "account_movements",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_idempotency_key",
                table: "account_movements",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_source_module_source_document_id_source_l~",
                table: "account_movements",
                columns: new[] { "source_module", "source_document_id", "source_line_id" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_receivables_customer_id_outstanding_amount",
                table: "customer_receivables",
                columns: new[] { "customer_id", "outstanding_amount" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_receivables_idempotency_key",
                table: "customer_receivables",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customers_code",
                table: "customers",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customers_is_active_name_ar",
                table: "customers",
                columns: new[] { "is_active", "name_ar" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_accounts_store_location_id_type_is_active_is_defa~",
                table: "financial_accounts",
                columns: new[] { "store_location_id", "type", "is_active", "is_default" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_accounts_store_location_id_type_name",
                table: "financial_accounts",
                columns: new[] { "store_location_id", "type", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_sale_prices_catalog_product_id_unit_definition_id",
                table: "product_sale_prices",
                columns: new[] { "catalog_product_id", "unit_definition_id" },
                unique: true,
                filter: "status = 'Active' AND effective_to_utc IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_product_sale_prices_catalog_product_id_unit_definition_id_s~",
                table: "product_sale_prices",
                columns: new[] { "catalog_product_id", "unit_definition_id", "status", "effective_from_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_product_sale_prices_unit_definition_id",
                table: "product_sale_prices",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_documents_customer_id",
                table: "sale_documents",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_documents_document_number",
                table: "sale_documents",
                column: "document_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_documents_idempotency_key",
                table: "sale_documents",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_documents_store_location_id_created_at_utc_id",
                table: "sale_documents",
                columns: new[] { "store_location_id", "created_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_sale_lines_catalog_product_id",
                table: "sale_lines",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_lines_inventory_movement_id",
                table: "sale_lines",
                column: "inventory_movement_id",
                unique: true,
                filter: "inventory_movement_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_sale_lines_sale_document_id_line_number",
                table: "sale_lines",
                columns: new[] { "sale_document_id", "line_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_lines_stock_identity_id",
                table: "sale_lines",
                column: "stock_identity_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_lines_unit_definition_id",
                table: "sale_lines",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_payment_allocations_sale_document_id",
                table: "sale_payment_allocations",
                column: "sale_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_print_attempts_sale_document_id_created_at_utc",
                table: "sale_print_attempts",
                columns: new[] { "sale_document_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_inventory_movement_id",
                table: "sale_return_lines",
                column: "inventory_movement_id",
                unique: true,
                filter: "inventory_movement_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_original_sale_line_id",
                table: "sale_return_lines",
                column: "original_sale_line_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_sale_return_id",
                table: "sale_return_lines",
                column: "sale_return_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_returns_document_number",
                table: "sale_returns",
                column: "document_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_returns_idempotency_key",
                table: "sale_returns",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_returns_original_sale_id",
                table: "sale_returns",
                column: "original_sale_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_movements");

            migrationBuilder.DropTable(
                name: "customer_receivables");

            migrationBuilder.DropTable(
                name: "product_sale_prices");

            migrationBuilder.DropTable(
                name: "sale_payment_allocations");

            migrationBuilder.DropTable(
                name: "sale_print_attempts");

            migrationBuilder.DropTable(
                name: "sale_return_lines");

            migrationBuilder.DropTable(
                name: "financial_accounts");

            migrationBuilder.DropTable(
                name: "sale_lines");

            migrationBuilder.DropTable(
                name: "sale_returns");

            migrationBuilder.DropTable(
                name: "sale_documents");

            migrationBuilder.DropTable(
                name: "customers");

            migrationBuilder.DropSequence(name: "sales_document_number_seq");
            migrationBuilder.DropSequence(name: "sales_return_document_number_seq");
        }
    }
}
