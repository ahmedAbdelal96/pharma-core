using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyIdentityCompatibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_display_name_non_empty",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_employee_code_non_empty",
                table: "employees");

            migrationBuilder.RenameColumn(
                name: "display_name",
                table: "employees",
                newName: "name_ar");

            migrationBuilder.AlterColumn<string>(
                name: "employee_code",
                table: "employees",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AddColumn<long>(
                name: "legacy_employee_id",
                table: "employees",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_en",
                table: "employees",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_employees_legacy_employee_id",
                table: "employees",
                column: "legacy_employee_id",
                unique: true,
                filter: "legacy_employee_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_employee_code_non_empty",
                table: "employees",
                sql: "employee_code IS NULL OR btrim(employee_code) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_name_ar_non_empty",
                table: "employees",
                sql: "btrim(name_ar) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_name_en_non_empty",
                table: "employees",
                sql: "name_en IS NULL OR btrim(name_en) <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_employees_legacy_employee_id",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_employee_code_non_empty",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_name_ar_non_empty",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_name_en_non_empty",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "legacy_employee_id",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "name_en",
                table: "employees");

            migrationBuilder.RenameColumn(
                name: "name_ar",
                table: "employees",
                newName: "display_name");

            migrationBuilder.AlterColumn<string>(
                name: "employee_code",
                table: "employees",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_display_name_non_empty",
                table: "employees",
                sql: "btrim(display_name) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_employee_code_non_empty",
                table: "employees",
                sql: "btrim(employee_code) <> ''");
        }
    }
}
