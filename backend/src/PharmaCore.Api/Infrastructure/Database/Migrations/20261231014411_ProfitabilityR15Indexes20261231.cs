using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ProfitabilityR15Indexes20261231 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_inventory_cost_movements_kind_effective",
                table: "inventory_cost_movements",
                columns: new[] { "kind", "effective_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_inventory_cost_layers_source_document",
                table: "inventory_cost_layers",
                column: "source_document_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_inventory_cost_movements_kind_effective",
                table: "inventory_cost_movements");

            migrationBuilder.DropIndex(
                name: "ix_inventory_cost_layers_source_document",
                table: "inventory_cost_layers");
        }
    }
}
