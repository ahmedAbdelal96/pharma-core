using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R2PaymentFeeSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_sale_payment_allocations_sale_document_id",
                table: "sale_payment_allocations");

            migrationBuilder.AddColumn<int>(
                name: "allocation_index",
                table: "sale_payment_allocations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "customer_fee_amount",
                table: "sale_payment_allocations",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "customer_fee_amount_text",
                table: "sale_payment_allocations",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "0");

            migrationBuilder.AddColumn<decimal>(
                name: "fee_amount",
                table: "sale_payment_allocations",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "fee_amount_text",
                table: "sale_payment_allocations",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "0");

            migrationBuilder.AddColumn<string>(
                name: "fee_override_reason",
                table: "sale_payment_allocations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fee_policy_snapshot",
                table: "sale_payment_allocations",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<decimal>(
                name: "pharmacy_fee_amount",
                table: "sale_payment_allocations",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "pharmacy_fee_amount_text",
                table: "sale_payment_allocations",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "0");

            migrationBuilder.AddColumn<bool>(
                name: "allow_customer_fee",
                table: "financial_accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "payment_fee_bearer",
                table: "financial_accounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pharmacy");

            migrationBuilder.AddColumn<decimal>(
                name: "payment_fee_maximum",
                table: "financial_accounts",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "payment_fee_minimum",
                table: "financial_accounts",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_fee_mode",
                table: "financial_accounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<decimal>(
                name: "payment_fee_value",
                table: "financial_accounts",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql("""
                WITH ranked AS (
                    SELECT id, row_number() OVER (PARTITION BY sale_document_id ORDER BY id) - 1 AS allocation_index
                    FROM sale_payment_allocations
                )
                UPDATE sale_payment_allocations AS allocation
                SET allocation_index = ranked.allocation_index::integer
                FROM ranked
                WHERE allocation.id = ranked.id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_sale_payment_allocations_sale_document_id_allocation_index",
                table: "sale_payment_allocations",
                columns: new[] { "sale_document_id", "allocation_index" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_sale_payment_allocations_sale_document_id_allocation_index",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "allocation_index",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "customer_fee_amount",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "customer_fee_amount_text",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "fee_amount",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "fee_amount_text",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "fee_override_reason",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "fee_policy_snapshot",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "pharmacy_fee_amount",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "pharmacy_fee_amount_text",
                table: "sale_payment_allocations");

            migrationBuilder.DropColumn(
                name: "allow_customer_fee",
                table: "financial_accounts");

            migrationBuilder.DropColumn(
                name: "payment_fee_bearer",
                table: "financial_accounts");

            migrationBuilder.DropColumn(
                name: "payment_fee_maximum",
                table: "financial_accounts");

            migrationBuilder.DropColumn(
                name: "payment_fee_minimum",
                table: "financial_accounts");

            migrationBuilder.DropColumn(
                name: "payment_fee_mode",
                table: "financial_accounts");

            migrationBuilder.DropColumn(
                name: "payment_fee_value",
                table: "financial_accounts");

            migrationBuilder.CreateIndex(
                name: "IX_sale_payment_allocations_sale_document_id",
                table: "sale_payment_allocations",
                column: "sale_document_id");
        }
    }
}
