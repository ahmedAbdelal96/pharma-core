using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class PurchaseReceiptCashSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CashDrawerAccountId",
                table: "goods_receipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentAmountText",
                table: "goods_receipts",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_goods_receipts_CashDrawerAccountId",
                table: "goods_receipts",
                column: "CashDrawerAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_goods_receipts_financial_accounts_CashDrawerAccountId",
                table: "goods_receipts",
                column: "CashDrawerAccountId",
                principalTable: "financial_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_goods_receipts_financial_accounts_CashDrawerAccountId",
                table: "goods_receipts");

            migrationBuilder.DropIndex(
                name: "IX_goods_receipts_CashDrawerAccountId",
                table: "goods_receipts");

            migrationBuilder.DropColumn(
                name: "CashDrawerAccountId",
                table: "goods_receipts");

            migrationBuilder.DropColumn(
                name: "PaymentAmountText",
                table: "goods_receipts");
        }
    }
}
