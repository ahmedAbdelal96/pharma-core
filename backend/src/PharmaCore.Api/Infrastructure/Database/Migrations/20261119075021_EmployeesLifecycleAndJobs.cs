using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class EmployeesLifecycleAndJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "is_active",
                table: "employees",
                newName: "legacy_is_active");

            migrationBuilder.AddColumn<string>(
                name: "employment_status",
                table: "employees",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<Guid>(
                name: "job_id",
                table: "employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "employee_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    legacy_job_id = table.Column<long>(type: "bigint", nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employee_jobs", x => x.id);
                    table.CheckConstraint("ck_employee_jobs_code_non_empty", "btrim(code) <> ''");
                    table.CheckConstraint("ck_employee_jobs_name_ar_non_empty", "name_ar IS NULL OR btrim(name_ar) <> ''");
                });

            migrationBuilder.CreateIndex(
                name: "IX_employees_job_id",
                table: "employees",
                column: "job_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_employment_status_valid",
                table: "employees",
                sql: "employment_status IN ('Active', 'Suspended', 'Retired', 'Deactivated')");

            migrationBuilder.CreateIndex(
                name: "IX_employee_jobs_code",
                table: "employee_jobs",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_jobs_legacy_job_id",
                table: "employee_jobs",
                column: "legacy_job_id",
                unique: true,
                filter: "legacy_job_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_employees_employee_jobs_job_id",
                table: "employees",
                column: "job_id",
                principalTable: "employee_jobs",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_employees_employee_jobs_job_id",
                table: "employees");

            migrationBuilder.DropTable(
                name: "employee_jobs");

            migrationBuilder.DropIndex(
                name: "IX_employees_job_id",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_employment_status_valid",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "employment_status",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "job_id",
                table: "employees");

            migrationBuilder.RenameColumn(
                name: "legacy_is_active",
                table: "employees",
                newName: "is_active");
        }
    }
}
