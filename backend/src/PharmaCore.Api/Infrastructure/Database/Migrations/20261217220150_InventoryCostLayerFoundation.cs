using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryCostLayerFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cost_amount",
                table: "stock_movements",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cost_status",
                table: "stock_movements",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<decimal>(
                name: "cost_amount",
                table: "sale_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cost_status",
                table: "sale_lines",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "BonusQuantityText",
                table: "goods_receipt_lines",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostAmount",
                table: "goods_receipt_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostSourceAmount",
                table: "goods_receipt_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CostStatus",
                table: "goods_receipt_lines",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.CreateTable(
                name: "inventory_cost_layers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_stock_movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_cost_layer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_document_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    source_line_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    source_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    original_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    remaining_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    unit_cost_scale12 = table.Column<decimal>(type: "numeric(38,12)", precision: 38, scale: 12, nullable: true),
                    original_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    original_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    remaining_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    remaining_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    effective_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_cost_layers", x => x.id);
                    table.CheckConstraint("ck_inventory_cost_layer_quantity_denominators", "original_quantity_denominator <> '0' AND remaining_quantity_denominator <> '0'");
                    table.CheckConstraint("ck_inventory_cost_layer_value", "(status IN ('Verified', 'VerifiedZero') AND source_amount IS NOT NULL AND original_value IS NOT NULL AND remaining_value IS NOT NULL) OR (status IN ('Partial', 'Unknown', 'Unavailable') AND source_amount IS NULL AND original_value IS NULL AND remaining_value IS NULL)");
                    table.ForeignKey(
                        name: "FK_inventory_cost_layers_inventory_cost_layers_parent_cost_lay~",
                        column: x => x.parent_cost_layer_id,
                        principalTable: "inventory_cost_layers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_cost_layers_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_cost_layers_stock_movements_source_stock_movement~",
                        column: x => x.source_stock_movement_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventory_cost_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_identity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cost_layer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_cost_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    effective_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_cost_movements", x => x.id);
                    table.CheckConstraint("ck_inventory_cost_movement_quantity_denominator", "quantity_denominator <> '0'");
                    table.CheckConstraint("ck_inventory_cost_movement_status_amount", "(status IN ('Verified', 'VerifiedZero') AND amount IS NOT NULL) OR (status IN ('Partial', 'Unknown', 'Unavailable') AND amount IS NULL)");
                    table.ForeignKey(
                        name: "FK_inventory_cost_movements_inventory_cost_layers_cost_layer_id",
                        column: x => x.cost_layer_id,
                        principalTable: "inventory_cost_layers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_cost_movements_inventory_cost_movements_original_~",
                        column: x => x.original_cost_movement_id,
                        principalTable: "inventory_cost_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_cost_movements_stock_identities_stock_identity_id",
                        column: x => x.stock_identity_id,
                        principalTable: "stock_identities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_cost_movements_stock_movements_stock_movement_id",
                        column: x => x.stock_movement_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layers_parent_cost_layer_id",
                table: "inventory_cost_layers",
                column: "parent_cost_layer_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layers_source_stock_movement_id",
                table: "inventory_cost_layers",
                column: "source_stock_movement_id",
                unique: true,
                filter: "parent_cost_layer_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layers_source_stock_movement_id_parent_cost_~",
                table: "inventory_cost_layers",
                columns: new[] { "source_stock_movement_id", "parent_cost_layer_id" },
                unique: true,
                filter: "parent_cost_layer_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layers_stock_identity_id_effective_at_utc_id",
                table: "inventory_cost_layers",
                columns: new[] { "stock_identity_id", "effective_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_cost_layer_id_effective_at_utc_id",
                table: "inventory_cost_movements",
                columns: new[] { "cost_layer_id", "effective_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_idempotency_key",
                table: "inventory_cost_movements",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_original_cost_movement_id",
                table: "inventory_cost_movements",
                column: "original_cost_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_stock_identity_id_effective_at_utc",
                table: "inventory_cost_movements",
                columns: new[] { "stock_identity_id", "effective_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_stock_movement_id",
                table: "inventory_cost_movements",
                column: "stock_movement_id");

            migrationBuilder.Sql("CREATE FUNCTION prevent_inventory_cost_movement_mutation() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'Inventory cost movements are immutable; append a compensating movement.'; END; $$; CREATE TRIGGER trg_inventory_cost_movements_immutable BEFORE UPDATE OR DELETE ON inventory_cost_movements FOR EACH ROW EXECUTE FUNCTION prevent_inventory_cost_movement_mutation();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_inventory_cost_movements_immutable ON inventory_cost_movements; DROP FUNCTION IF EXISTS prevent_inventory_cost_movement_mutation();");
            migrationBuilder.DropTable(
                name: "inventory_cost_movements");

            migrationBuilder.DropTable(
                name: "inventory_cost_layers");

            migrationBuilder.DropColumn(
                name: "cost_amount",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "cost_status",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "cost_amount",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "cost_status",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "BonusQuantityText",
                table: "goods_receipt_lines");

            migrationBuilder.DropColumn(
                name: "CostAmount",
                table: "goods_receipt_lines");

            migrationBuilder.DropColumn(
                name: "CostSourceAmount",
                table: "goods_receipt_lines");

            migrationBuilder.DropColumn(
                name: "CostStatus",
                table: "goods_receipt_lines");
        }
    }
}
