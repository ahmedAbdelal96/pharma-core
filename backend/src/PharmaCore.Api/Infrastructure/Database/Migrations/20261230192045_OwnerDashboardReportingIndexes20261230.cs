using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class OwnerDashboardReportingIndexes20261230 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_sale_returns_status_created",
                table: "sale_returns",
                columns: new[] { "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_sale_lines_product_unit_document",
                table: "sale_lines",
                columns: new[] { "catalog_product_id", "unit_definition_id", "sale_document_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sale_documents_status_posted_number",
                table: "sale_documents",
                columns: new[] { "status", "posted_at_utc", "document_number" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_documents_status_invoice_date",
                table: "purchase_documents",
                columns: new[] { "Status", "InvoiceDate" });

            migrationBuilder.CreateIndex(
                name: "ix_held_sales_status_created",
                table: "held_sales",
                columns: new[] { "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_account_movements_type_business_date",
                table: "account_movements",
                columns: new[] { "movement_type", "business_date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sale_returns_status_created",
                table: "sale_returns");

            migrationBuilder.DropIndex(
                name: "ix_sale_lines_product_unit_document",
                table: "sale_lines");

            migrationBuilder.DropIndex(
                name: "ix_sale_documents_status_posted_number",
                table: "sale_documents");

            migrationBuilder.DropIndex(
                name: "ix_purchase_documents_status_invoice_date",
                table: "purchase_documents");

            migrationBuilder.DropIndex(
                name: "ix_held_sales_status_created",
                table: "held_sales");

            migrationBuilder.DropIndex(
                name: "ix_account_movements_type_business_date",
                table: "account_movements");

        }
    }
}
