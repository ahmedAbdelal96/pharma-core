using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R5InventoryShortages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inventory_shortages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    requested_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    preferred_supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    resolution_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resolved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_shortages", x => x.id);
                    table.ForeignKey(
                        name: "FK_inventory_shortages_catalog_products_product_id",
                        column: x => x.product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortages_store_locations_store_id",
                        column: x => x.store_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortages_suppliers_preferred_supplier_id",
                        column: x => x.preferred_supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortages_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortages_user_accounts_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortages_user_accounts_resolved_by_user_id",
                        column: x => x.resolved_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_store_minimum_stocks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    store_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    minimum_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    minimum_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    target_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    target_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_store_minimum_stocks", x => x.id);
                    table.ForeignKey(
                        name: "FK_product_store_minimum_stocks_catalog_products_product_id",
                        column: x => x.product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_store_minimum_stocks_store_locations_store_id",
                        column: x => x.store_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_store_minimum_stocks_unit_definitions_unit_definiti~",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_store_minimum_stocks_user_accounts_updated_by_user_~",
                        column: x => x.updated_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventory_shortage_purchase_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shortage_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchase_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    prepared_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    prepared_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_shortage_purchase_links", x => x.id);
                    table.ForeignKey(
                        name: "FK_inventory_shortage_purchase_links_inventory_shortages_short~",
                        column: x => x.shortage_id,
                        principalTable: "inventory_shortages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortage_purchase_links_purchase_documents_purcha~",
                        column: x => x.purchase_document_id,
                        principalTable: "purchase_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_shortage_purchase_links_purchase_lines_purchase_l~",
                        column: x => x.purchase_line_id,
                        principalTable: "purchase_lines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortage_purchase_links_purchase_document_id",
                table: "inventory_shortage_purchase_links",
                column: "purchase_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortage_purchase_links_purchase_line_id",
                table: "inventory_shortage_purchase_links",
                column: "purchase_line_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortage_purchase_links_shortage_id_purchase_docu~",
                table: "inventory_shortage_purchase_links",
                columns: new[] { "shortage_id", "purchase_document_id", "purchase_line_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_created_by_user_id",
                table: "inventory_shortages",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_idempotency_key",
                table: "inventory_shortages",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_preferred_supplier_id",
                table: "inventory_shortages",
                column: "preferred_supplier_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_product_id_store_id_unit_definition_id",
                table: "inventory_shortages",
                columns: new[] { "product_id", "store_id", "unit_definition_id" },
                unique: true,
                filter: "status = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_resolved_by_user_id",
                table: "inventory_shortages",
                column: "resolved_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_status_created_at_utc",
                table: "inventory_shortages",
                columns: new[] { "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_store_id",
                table: "inventory_shortages",
                column: "store_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_shortages_unit_definition_id",
                table: "inventory_shortages",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_store_minimum_stocks_product_id_store_id",
                table: "product_store_minimum_stocks",
                columns: new[] { "product_id", "store_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_store_minimum_stocks_store_id",
                table: "product_store_minimum_stocks",
                column: "store_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_store_minimum_stocks_unit_definition_id",
                table: "product_store_minimum_stocks",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_store_minimum_stocks_updated_by_user_id",
                table: "product_store_minimum_stocks",
                column: "updated_by_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inventory_shortage_purchase_links");

            migrationBuilder.DropTable(
                name: "product_store_minimum_stocks");

            migrationBuilder.DropTable(
                name: "inventory_shortages");
        }
    }
}
