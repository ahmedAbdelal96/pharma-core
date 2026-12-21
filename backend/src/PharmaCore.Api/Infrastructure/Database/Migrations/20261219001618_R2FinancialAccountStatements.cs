using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R2FinancialAccountStatements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_account_movements_account_id",
                table: "account_movements");

            migrationBuilder.AddColumn<DateOnly>(
                name: "business_date",
                table: "account_movements",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "classification_code",
                table: "account_movements",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_account_id_business_date_created_at_utc",
                table: "account_movements",
                columns: new[] { "account_id", "business_date", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_account_movements_account_id_business_date_created_at_utc",
                table: "account_movements");

            migrationBuilder.DropColumn(
                name: "business_date",
                table: "account_movements");

            migrationBuilder.DropColumn(
                name: "classification_code",
                table: "account_movements");

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_account_id",
                table: "account_movements",
                column: "account_id");
        }
    }
}
