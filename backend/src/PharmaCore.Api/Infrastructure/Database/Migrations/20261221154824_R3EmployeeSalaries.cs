using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R3EmployeeSalaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "monthly_salary",
                table: "employees",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "monthly_salary_obligations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    month = table.Column<int>(type: "integer", nullable: false),
                    agreed_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_monthly_salary_obligations", x => x.id);
                    table.CheckConstraint("ck_monthly_salary_obligations_amount", "agreed_amount > 0");
                    table.CheckConstraint("ck_monthly_salary_obligations_month", "month BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_monthly_salary_obligations_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "salary_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    obligation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    financial_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    payment_date = table.Column<DateOnly>(type: "date", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_payments", x => x.id);
                    table.CheckConstraint("ck_salary_payments_amount", "amount > 0");
                    table.ForeignKey(
                        name: "FK_salary_payments_financial_documents_financial_document_id",
                        column: x => x.financial_document_id,
                        principalTable: "financial_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_salary_payments_monthly_salary_obligations_obligation_id",
                        column: x => x.obligation_id,
                        principalTable: "monthly_salary_obligations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_monthly_salary_positive",
                table: "employees",
                sql: "monthly_salary IS NULL OR monthly_salary > 0");

            migrationBuilder.CreateIndex(
                name: "IX_monthly_salary_obligations_employee_id_year_month",
                table: "monthly_salary_obligations",
                columns: new[] { "employee_id", "year", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_salary_payments_financial_document_id",
                table: "salary_payments",
                column: "financial_document_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_salary_payments_idempotency_key",
                table: "salary_payments",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_salary_payments_obligation_id_payment_date",
                table: "salary_payments",
                columns: new[] { "obligation_id", "payment_date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "salary_payments");

            migrationBuilder.DropTable(
                name: "monthly_salary_obligations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_monthly_salary_positive",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "monthly_salary",
                table: "employees");
        }
    }
}
