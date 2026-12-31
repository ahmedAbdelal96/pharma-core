using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SalesReportsR9Indexes20261230 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_sale_returns_actor_created",
                table: "sale_returns",
                columns: new[] { "actor_user_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_sale_returns_customer_created",
                table: "sale_returns",
                columns: new[] { "customer_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_sale_payment_allocations_method_account",
                table: "sale_payment_allocations",
                columns: new[] { "method", "account_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sale_documents_actor_posted",
                table: "sale_documents",
                columns: new[] { "actor_user_id", "posted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_sale_documents_customer_posted",
                table: "sale_documents",
                columns: new[] { "customer_id", "posted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_held_sales_creator_status_created",
                table: "held_sales",
                columns: new[] { "created_by_user_id", "status", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sale_returns_actor_created",
                table: "sale_returns");

            migrationBuilder.DropIndex(
                name: "ix_sale_returns_customer_created",
                table: "sale_returns");

            migrationBuilder.DropIndex(
                name: "ix_sale_payment_allocations_method_account",
                table: "sale_payment_allocations");

            migrationBuilder.DropIndex(
                name: "ix_sale_documents_actor_posted",
                table: "sale_documents");

            migrationBuilder.DropIndex(
                name: "ix_sale_documents_customer_posted",
                table: "sale_documents");

            migrationBuilder.DropIndex(
                name: "ix_held_sales_creator_status_created",
                table: "held_sales");
        }
    }
}
