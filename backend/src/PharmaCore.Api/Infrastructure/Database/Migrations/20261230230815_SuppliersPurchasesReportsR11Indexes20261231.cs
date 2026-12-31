using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SuppliersPurchasesReportsR11Indexes20261231 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_supplier_payment_allocations_supplier_payable_id",
                table: "supplier_payment_allocations");

            migrationBuilder.DropIndex(
                name: "IX_supplier_payable_adjustments_supplier_payable_id",
                table: "supplier_payable_adjustments");

            migrationBuilder.RenameIndex(
                name: "IX_purchase_return_lines_OriginalPurchaseLineId",
                table: "purchase_return_lines",
                newName: "ix_purchase_return_lines_original_line");

            migrationBuilder.RenameIndex(
                name: "IX_goods_receipt_lines_PurchaseLineId",
                table: "goods_receipt_lines",
                newName: "ix_goods_receipt_lines_purchase_line");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_payment_allocations_payable_created",
                table: "supplier_payment_allocations",
                columns: new[] { "supplier_payable_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_supplier_payable_adjustments_payable_created",
                table: "supplier_payable_adjustments",
                columns: new[] { "supplier_payable_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_supplier_payable_adjustments_source",
                table: "supplier_payable_adjustments",
                column: "source_document_id");

            migrationBuilder.CreateIndex(
                name: "ix_purchase_returns_status_financial",
                table: "purchase_return_documents",
                columns: new[] { "Status", "FinancialStatus" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_returns_supplier_posted",
                table: "purchase_return_documents",
                columns: new[] { "SupplierId", "PostedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_orders_supplier_created",
                table: "purchase_orders",
                columns: new[] { "supplier_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_order_lines_product_unit",
                table: "purchase_order_lines",
                columns: new[] { "catalog_product_id", "unit_definition_id" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_order_allocations_line_status",
                table: "purchase_order_allocations",
                columns: new[] { "purchase_order_line_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_lines_product_unit",
                table: "purchase_lines",
                columns: new[] { "CatalogProductId", "UnitDefinitionId" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_documents_store_invoice_date",
                table: "purchase_documents",
                columns: new[] { "StoreLocationId", "InvoiceDate" });

            migrationBuilder.CreateIndex(
                name: "ix_purchase_documents_supplier_invoice_date",
                table: "purchase_documents",
                columns: new[] { "SupplierId", "InvoiceDate" });

            migrationBuilder.CreateIndex(
                name: "ix_goods_receipts_status_posted",
                table: "goods_receipts",
                columns: new[] { "Status", "PostedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_supplier_payment_allocations_payable_created",
                table: "supplier_payment_allocations");

            migrationBuilder.DropIndex(
                name: "ix_supplier_payable_adjustments_payable_created",
                table: "supplier_payable_adjustments");

            migrationBuilder.DropIndex(
                name: "ix_supplier_payable_adjustments_source",
                table: "supplier_payable_adjustments");

            migrationBuilder.DropIndex(
                name: "ix_purchase_returns_status_financial",
                table: "purchase_return_documents");

            migrationBuilder.DropIndex(
                name: "ix_purchase_returns_supplier_posted",
                table: "purchase_return_documents");

            migrationBuilder.DropIndex(
                name: "ix_purchase_orders_supplier_created",
                table: "purchase_orders");

            migrationBuilder.DropIndex(
                name: "ix_purchase_order_lines_product_unit",
                table: "purchase_order_lines");

            migrationBuilder.DropIndex(
                name: "ix_purchase_order_allocations_line_status",
                table: "purchase_order_allocations");

            migrationBuilder.DropIndex(
                name: "ix_purchase_lines_product_unit",
                table: "purchase_lines");

            migrationBuilder.DropIndex(
                name: "ix_purchase_documents_store_invoice_date",
                table: "purchase_documents");

            migrationBuilder.DropIndex(
                name: "ix_purchase_documents_supplier_invoice_date",
                table: "purchase_documents");

            migrationBuilder.DropIndex(
                name: "ix_goods_receipts_status_posted",
                table: "goods_receipts");

            migrationBuilder.RenameIndex(
                name: "ix_purchase_return_lines_original_line",
                table: "purchase_return_lines",
                newName: "IX_purchase_return_lines_OriginalPurchaseLineId");

            migrationBuilder.RenameIndex(
                name: "ix_goods_receipt_lines_purchase_line",
                table: "goods_receipt_lines",
                newName: "IX_goods_receipt_lines_PurchaseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payment_allocations_supplier_payable_id",
                table: "supplier_payment_allocations",
                column: "supplier_payable_id");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payable_adjustments_supplier_payable_id",
                table: "supplier_payable_adjustments",
                column: "supplier_payable_id");
        }
    }
}
