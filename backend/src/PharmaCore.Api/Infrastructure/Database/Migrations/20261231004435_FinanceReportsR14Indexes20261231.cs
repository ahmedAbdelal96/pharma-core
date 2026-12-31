using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class FinanceReportsR14Indexes20261231 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_financial_documents_employee_id",
                table: "financial_documents");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_salary_obligations_year_month_employee",
                table: "monthly_salary_obligations",
                columns: new[] { "year", "month", "employee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_financial_documents_business_date_status_kind",
                table: "financial_documents",
                columns: new[] { "business_date", "status", "kind" });

            migrationBuilder.CreateIndex(
                name: "ix_financial_documents_employee_business_date",
                table: "financial_documents",
                columns: new[] { "employee_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "ix_cashier_shifts_account_opened",
                table: "cashier_shifts",
                columns: new[] { "account_id", "opened_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_cashier_shifts_business_date_status",
                table: "cashier_shifts",
                columns: new[] { "business_date", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_account_movements_actor_business_date",
                table: "account_movements",
                columns: new[] { "actor_user_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "ix_account_movements_business_date_account_created",
                table: "account_movements",
                columns: new[] { "business_date", "account_id", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_monthly_salary_obligations_year_month_employee",
                table: "monthly_salary_obligations");

            migrationBuilder.DropIndex(
                name: "ix_financial_documents_business_date_status_kind",
                table: "financial_documents");

            migrationBuilder.DropIndex(
                name: "ix_financial_documents_employee_business_date",
                table: "financial_documents");

            migrationBuilder.DropIndex(
                name: "ix_cashier_shifts_account_opened",
                table: "cashier_shifts");

            migrationBuilder.DropIndex(
                name: "ix_cashier_shifts_business_date_status",
                table: "cashier_shifts");

            migrationBuilder.DropIndex(
                name: "ix_account_movements_actor_business_date",
                table: "account_movements");

            migrationBuilder.DropIndex(
                name: "ix_account_movements_business_date_account_created",
                table: "account_movements");

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_employee_id",
                table: "financial_documents",
                column: "employee_id");
        }
    }
}
