using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryOpeningCostReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "actor_user_id",
                table: "inventory_cost_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "inventory_cost_movements",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_evidence_reference",
                table: "inventory_cost_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_cost_movements_actor_user_id",
                table: "inventory_cost_movements",
                column: "actor_user_id");

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_cost_movements_user_accounts_actor_user_id",
                table: "inventory_cost_movements",
                column: "actor_user_id",
                principalTable: "user_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_inventory_cost_movements_user_accounts_actor_user_id",
                table: "inventory_cost_movements");

            migrationBuilder.DropIndex(
                name: "IX_inventory_cost_movements_actor_user_id",
                table: "inventory_cost_movements");

            migrationBuilder.DropColumn(
                name: "actor_user_id",
                table: "inventory_cost_movements");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "inventory_cost_movements");

            migrationBuilder.DropColumn(
                name: "source_evidence_reference",
                table: "inventory_cost_movements");

        }
    }
}
