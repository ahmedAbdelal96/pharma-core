using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SalesPosRefund : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "financial_movement_id",
                table: "sale_return_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_return_lines_financial_movement_id",
                table: "sale_return_lines",
                column: "financial_movement_id",
                unique: true,
                filter: "financial_movement_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_sale_return_lines_financial_movement_id",
                table: "sale_return_lines");

            migrationBuilder.DropColumn(
                name: "financial_movement_id",
                table: "sale_return_lines");
        }
    }
}
