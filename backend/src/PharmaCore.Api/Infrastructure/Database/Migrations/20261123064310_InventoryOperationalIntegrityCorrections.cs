using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryOperationalIntegrityCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "paired_movement_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "requested_quantity_text",
                table: "stock_movements",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "return_disposition",
                table: "stock_movements",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "return_of_movement_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reversal_of_transfer_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "transfer_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_paired_movement_id",
                table: "stock_movements",
                column: "paired_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_return_of_movement_id",
                table: "stock_movements",
                column: "return_of_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_transfer_id",
                table: "stock_movements",
                column: "transfer_id");

            migrationBuilder.AddForeignKey(
                name: "FK_stock_movements_stock_movements_paired_movement_id",
                table: "stock_movements",
                column: "paired_movement_id",
                principalTable: "stock_movements",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_stock_movements_stock_movements_return_of_movement_id",
                table: "stock_movements",
                column: "return_of_movement_id",
                principalTable: "stock_movements",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_stock_movements_stock_movements_paired_movement_id",
                table: "stock_movements");

            migrationBuilder.DropForeignKey(
                name: "FK_stock_movements_stock_movements_return_of_movement_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_stock_movements_paired_movement_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_stock_movements_return_of_movement_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_stock_movements_transfer_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "paired_movement_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "requested_quantity_text",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "return_disposition",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "return_of_movement_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "reversal_of_transfer_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "transfer_id",
                table: "stock_movements");
        }
    }
}
