using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class CustomersReportsR10Indexes20261231 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_customer_credit_consumptions_customer_credit_entry_id",
                table: "customer_credit_consumptions");

            migrationBuilder.DropIndex(
                name: "IX_customer_collection_allocations_customer_receivable_id",
                table: "customer_collection_allocations");

            migrationBuilder.RenameIndex(
                name: "IX_customer_credit_entries_account_movement_id",
                table: "customer_credit_entries",
                newName: "ix_customer_credit_entries_movement");

            migrationBuilder.CreateIndex(
                name: "ix_customer_receivables_customer_created",
                table: "customer_receivables",
                columns: new[] { "customer_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_customer_credit_entries_customer_created",
                table: "customer_credit_entries",
                columns: new[] { "customer_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_customer_credit_consumptions_entry_created",
                table: "customer_credit_consumptions",
                columns: new[] { "customer_credit_entry_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_customer_collection_allocations_receivable_created",
                table: "customer_collection_allocations",
                columns: new[] { "customer_receivable_id", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_customer_receivables_customer_created",
                table: "customer_receivables");

            migrationBuilder.DropIndex(
                name: "ix_customer_credit_entries_customer_created",
                table: "customer_credit_entries");

            migrationBuilder.DropIndex(
                name: "ix_customer_credit_consumptions_entry_created",
                table: "customer_credit_consumptions");

            migrationBuilder.DropIndex(
                name: "ix_customer_collection_allocations_receivable_created",
                table: "customer_collection_allocations");

            migrationBuilder.RenameIndex(
                name: "ix_customer_credit_entries_movement",
                table: "customer_credit_entries",
                newName: "IX_customer_credit_entries_account_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_credit_consumptions_customer_credit_entry_id",
                table: "customer_credit_consumptions",
                column: "customer_credit_entry_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_collection_allocations_customer_receivable_id",
                table: "customer_collection_allocations",
                column: "customer_receivable_id");
        }
    }
}
