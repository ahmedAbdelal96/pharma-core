using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryCostLayerHistorySnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inventory_cost_layer_snapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cost_layer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cost_movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    captured_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    remaining_quantity_numerator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    remaining_quantity_denominator = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    remaining_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_cost_layer_snapshots", x => x.id);
                    table.CheckConstraint("ck_inventory_cost_layer_snapshot_quantity_denominators", "remaining_quantity_denominator <> '0'");
                    table.CheckConstraint("ck_inventory_cost_layer_snapshot_value", "(status IN ('Verified', 'VerifiedZero') AND remaining_value IS NOT NULL) OR (status IN ('Partial', 'Unknown', 'Unavailable') AND remaining_value IS NULL)");
                    table.ForeignKey(
                        name: "FK_inventory_cost_layer_snapshots_inventory_cost_layers_cost_l~",
                        column: x => x.cost_layer_id,
                        principalTable: "inventory_cost_layers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_cost_layer_snapshots_inventory_cost_movements_cos~",
                        column: x => x.cost_movement_id,
                        principalTable: "inventory_cost_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layer_snapshots_cost_layer_id_captured_at_ut~",
                table: "inventory_cost_layer_snapshots",
                columns: new[] { "cost_layer_id", "captured_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layer_snapshots_cost_movement_id",
                table: "inventory_cost_layer_snapshots",
                column: "cost_movement_id",
                unique: true);

            migrationBuilder.CreateTable(
                name: "inventory_cost_snapshot_tracking",
                columns: table => new
                {
                    id = table.Column<bool>(type: "boolean", nullable: false),
                    tracking_started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_cost_snapshot_tracking", x => x.id);
                    table.CheckConstraint("ck_inventory_cost_snapshot_tracking_singleton", "id = true");
                });

            migrationBuilder.Sql("""
                INSERT INTO inventory_cost_snapshot_tracking (id, tracking_started_at_utc)
                VALUES (true, CURRENT_TIMESTAMP);

                INSERT INTO inventory_cost_layer_snapshots
                    (id, cost_layer_id, cost_movement_id, captured_at_utc, status,
                     remaining_quantity_numerator, remaining_quantity_denominator, remaining_value)
                SELECT gen_random_uuid(), layer.id, latest.id, tracking.tracking_started_at_utc, layer.status,
                       layer.remaining_quantity_numerator, layer.remaining_quantity_denominator, layer.remaining_value
                FROM inventory_cost_layers layer
                CROSS JOIN inventory_cost_snapshot_tracking tracking
                JOIN LATERAL (
                    SELECT movement.id
                    FROM inventory_cost_movements movement
                    WHERE movement.cost_layer_id = layer.id
                    ORDER BY movement.created_at_utc DESC, movement.id DESC
                    LIMIT 1
                ) latest ON true;

                CREATE FUNCTION reject_inventory_cost_snapshot_mutation() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'inventory cost layer snapshots are append-only';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_inventory_cost_layer_snapshots_append_only
                BEFORE UPDATE OR DELETE ON inventory_cost_layer_snapshots
                FOR EACH ROW EXECUTE FUNCTION reject_inventory_cost_snapshot_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_inventory_cost_layer_snapshots_append_only ON inventory_cost_layer_snapshots; DROP FUNCTION IF EXISTS reject_inventory_cost_snapshot_mutation();");
            migrationBuilder.DropTable(name: "inventory_cost_snapshot_tracking");
            migrationBuilder.DropTable(
                name: "inventory_cost_layer_snapshots");
        }
    }
}
