using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R2SalesDiscountSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "allocated_invoice_discount_amount",
                table: "sale_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "allocated_invoice_discount_amount_text",
                table: "sale_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "discount_reason",
                table: "sale_lines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "gross_amount",
                table: "sale_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "gross_amount_text",
                table: "sale_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_price_override",
                table: "sale_lines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "line_discount_amount",
                table: "sale_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "line_discount_amount_text",
                table: "sale_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "original_unit_price",
                table: "sale_lines",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "original_unit_price_text",
                table: "sale_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "price_override_reason",
                table: "sale_lines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "invoice_discount_amount",
                table: "sale_documents",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "invoice_discount_amount_text",
                table: "sale_documents",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "invoice_discount_reason",
                table: "sale_documents",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "line_discount_total",
                table: "sale_documents",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "line_discount_total_text",
                table: "sale_documents",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "subtotal",
                table: "sale_documents",
                type: "numeric(20,4)",
                precision: 20,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "subtotal_text",
                table: "sale_documents",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE sale_lines
                SET gross_amount = line_total,
                    gross_amount_text = line_total_text,
                    original_unit_price = unit_price,
                    original_unit_price_text = unit_price_text,
                    line_discount_amount_text = '0',
                    allocated_invoice_discount_amount_text = '0';

                UPDATE sale_documents
                SET subtotal = total,
                    subtotal_text = total_text,
                    line_discount_total_text = '0',
                    invoice_discount_amount_text = '0';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "allocated_invoice_discount_amount",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "allocated_invoice_discount_amount_text",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "discount_reason",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "gross_amount",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "gross_amount_text",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "is_price_override",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "line_discount_amount",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "line_discount_amount_text",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "original_unit_price",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "original_unit_price_text",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "price_override_reason",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "invoice_discount_amount",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "invoice_discount_amount_text",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "invoice_discount_reason",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "line_discount_total",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "line_discount_total_text",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "subtotal",
                table: "sale_documents");

            migrationBuilder.DropColumn(
                name: "subtotal_text",
                table: "sale_documents");
        }
    }
}
