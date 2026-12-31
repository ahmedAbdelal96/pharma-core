using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ProductsReportsR12Indexes20261231 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_count_items_catalog_product_id",
                table: "stock_count_items");

            migrationBuilder.CreateIndex(
                name: "ix_stock_count_items_product_counted",
                table: "stock_count_items",
                columns: new[] { "catalog_product_id", "counted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_security_audit_logs_resource_occurred",
                table: "security_audit_log",
                columns: new[] { "resource_type", "resource_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_product_sale_prices_effective_from",
                table: "product_sale_prices",
                column: "effective_from_utc");

            migrationBuilder.CreateIndex(
                name: "ix_label_queue_product_created",
                table: "product_label_print_queue_items",
                columns: new[] { "catalog_product_id", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stock_count_items_product_counted",
                table: "stock_count_items");

            migrationBuilder.DropIndex(
                name: "ix_security_audit_logs_resource_occurred",
                table: "security_audit_log");

            migrationBuilder.DropIndex(
                name: "ix_product_sale_prices_effective_from",
                table: "product_sale_prices");

            migrationBuilder.DropIndex(
                name: "ix_label_queue_product_created",
                table: "product_label_print_queue_items");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_catalog_product_id",
                table: "stock_count_items",
                column: "catalog_product_id");
        }
    }
}
