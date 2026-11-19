using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class EmployeeStatusSourceEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "employment_status_source",
                table: "employees",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_employment_status_source_valid",
                table: "employees",
                sql: "employment_status_source IN ('Unknown', 'Modern', 'VerifiedLegacy')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_employment_status_source_valid",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "employment_status_source",
                table: "employees");
        }
    }
}
