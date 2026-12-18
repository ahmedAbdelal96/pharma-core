using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryCostLayerSnapshotSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "sequence",
                table: "inventory_cost_layer_snapshots",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_layer_snapshots_cost_layer_id_sequence",
                table: "inventory_cost_layer_snapshots",
                columns: new[] { "cost_layer_id", "sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inventory_cost_layer_snapshots_cost_layer_id_sequence",
                table: "inventory_cost_layer_snapshots");

            migrationBuilder.DropColumn(
                name: "sequence",
                table: "inventory_cost_layer_snapshots");
        }
    }
}
