using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ImportedOpeningCostLayerSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "stock_movement_id",
                table: "inventory_cost_movements",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "source_opening_baseline_id",
                table: "inventory_cost_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "source_stock_movement_id",
                table: "inventory_cost_layers",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "source_opening_baseline_id",
                table: "inventory_cost_layers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_source_opening_baseline_id",
                table: "inventory_cost_movements",
                column: "source_opening_baseline_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_cost_movement_source_identity",
                table: "inventory_cost_movements",
                sql: "(stock_movement_id IS NOT NULL) <> (source_opening_baseline_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layers_source_opening_baseline_id",
                table: "inventory_cost_layers",
                column: "source_opening_baseline_id",
                unique: true,
                filter: "parent_cost_layer_id IS NULL AND source_opening_baseline_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_cost_layer_source_identity",
                table: "inventory_cost_layers",
                sql: "(source_stock_movement_id IS NOT NULL) <> (source_opening_baseline_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_cost_layers_opening_stock_baselines_source_openin~",
                table: "inventory_cost_layers",
                column: "source_opening_baseline_id",
                principalTable: "opening_stock_baselines",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_cost_movements_opening_stock_baselines_source_ope~",
                table: "inventory_cost_movements",
                column: "source_opening_baseline_id",
                principalTable: "opening_stock_baselines",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                WITH eligible AS (
                    SELECT baseline.id AS baseline_id, baseline.stock_identity_id, baseline.unit_definition_id,
                           baseline.exact_quantity_numerator AS quantity_numerator,
                           baseline.exact_quantity_denominator AS quantity_denominator,
                           baseline.source_table, baseline.source_record_id,
                           coalesce(baseline.source_snapshot_at_utc, baseline.approved_at_utc, baseline.updated_at_utc) AS effective_at_utc,
                           baseline.created_at_utc
                    FROM opening_stock_baselines baseline
                    JOIN stock_identities identity ON identity.id = baseline.stock_identity_id
                    JOIN stock_balances balance ON balance.stock_identity_id = identity.id
                    WHERE baseline.status = 'Activated'
                      AND balance.status = 'Available'
                      AND baseline.unit_definition_id = identity.unit_definition_id
                      AND baseline.exact_quantity_numerator IS NOT NULL
                      AND baseline.exact_quantity_denominator IS NOT NULL
                      AND baseline.exact_quantity_denominator <> '0'
                      AND baseline.exact_quantity_numerator = balance.exact_quantity_numerator
                      AND baseline.exact_quantity_denominator = balance.exact_quantity_denominator
                      AND baseline.exact_quantity_numerator::numeric > 0
                      AND NOT EXISTS (SELECT 1 FROM stock_movements movement WHERE movement.stock_identity_id = identity.id)
                      AND NOT EXISTS (SELECT 1 FROM inventory_cost_layers existing WHERE existing.source_opening_baseline_id = baseline.id)
                ), inserted_layers AS (
                    INSERT INTO inventory_cost_layers
                        (id, stock_identity_id, source_stock_movement_id, source_opening_baseline_id, parent_cost_layer_id,
                         source_document_id, source_line_id, status, currency, source_amount, original_value, remaining_value,
                         unit_cost_scale12, original_quantity_numerator, original_quantity_denominator,
                         remaining_quantity_numerator, remaining_quantity_denominator, effective_at_utc, created_at_utc)
                    SELECT gen_random_uuid(), eligible.stock_identity_id, NULL, eligible.baseline_id, NULL,
                           'legacy-opening-baseline:' || eligible.baseline_id::text, eligible.source_record_id,
                           'Unknown', 'EGP', NULL, NULL, NULL, NULL,
                           eligible.quantity_numerator, eligible.quantity_denominator,
                           eligible.quantity_numerator, eligible.quantity_denominator,
                           eligible.effective_at_utc, CURRENT_TIMESTAMP
                    FROM eligible
                    RETURNING id, stock_identity_id, source_opening_baseline_id,
                              remaining_quantity_numerator, remaining_quantity_denominator, effective_at_utc
                ), inserted_events AS (
                    INSERT INTO inventory_cost_movements
                        (id, stock_movement_id, source_opening_baseline_id, stock_identity_id, cost_layer_id,
                         original_cost_movement_id, allocation_order, actor_user_id, kind, status,
                         quantity_numerator, quantity_denominator, amount, idempotency_key, reason,
                         source_evidence_reference, effective_at_utc, created_at_utc)
                    SELECT gen_random_uuid(), NULL, layer.source_opening_baseline_id, layer.stock_identity_id, layer.id,
                           NULL, 0, NULL, 'Opening', 'Unknown', layer.remaining_quantity_numerator,
                           layer.remaining_quantity_denominator, NULL,
                           'cost:legacy-opening-baseline:' || layer.source_opening_baseline_id::text,
                           'Unknown acquisition cost preserved for operator review',
                           'opening_stock_baselines:' || layer.source_opening_baseline_id::text,
                           layer.effective_at_utc, CURRENT_TIMESTAMP
                    FROM inserted_layers layer
                    RETURNING id, cost_layer_id, created_at_utc
                )
                INSERT INTO inventory_cost_layer_snapshots
                    (id, cost_layer_id, cost_movement_id, captured_at_utc, sequence, status,
                     remaining_quantity_numerator, remaining_quantity_denominator, remaining_value)
                SELECT gen_random_uuid(), layer.id, event.id, CURRENT_TIMESTAMP, 1, 'Unknown',
                       layer.remaining_quantity_numerator, layer.remaining_quantity_denominator, NULL
                FROM inserted_layers layer
                JOIN inserted_events event ON event.cost_layer_id = layer.id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_inventory_cost_layers_opening_stock_baselines_source_openin~",
                table: "inventory_cost_layers");

            migrationBuilder.DropForeignKey(
                name: "FK_inventory_cost_movements_opening_stock_baselines_source_ope~",
                table: "inventory_cost_movements");

            migrationBuilder.DropIndex(
                name: "IX_inventory_cost_movements_source_opening_baseline_id",
                table: "inventory_cost_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_cost_movement_source_identity",
                table: "inventory_cost_movements");

            migrationBuilder.DropIndex(
                name: "IX_inventory_cost_layers_source_opening_baseline_id",
                table: "inventory_cost_layers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_cost_layer_source_identity",
                table: "inventory_cost_layers");

            migrationBuilder.DropColumn(
                name: "source_opening_baseline_id",
                table: "inventory_cost_movements");

            migrationBuilder.DropColumn(
                name: "source_opening_baseline_id",
                table: "inventory_cost_layers");

            migrationBuilder.AlterColumn<Guid>(
                name: "stock_movement_id",
                table: "inventory_cost_movements",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "source_stock_movement_id",
                table: "inventory_cost_layers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
