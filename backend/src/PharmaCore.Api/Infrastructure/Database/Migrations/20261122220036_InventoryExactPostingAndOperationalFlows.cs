using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventoryExactPostingAndOperationalFlows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "quantity",
                table: "stock_movements",
                type: "numeric(38,18)",
                precision: 38,
                scale: 18,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)",
                oldPrecision: 38,
                oldScale: 18);

            migrationBuilder.AddColumn<string>(
                name: "exact_quantity_denominator",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_quantity_numerator",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_counted_quantity_denominator",
                table: "stock_count_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_counted_quantity_numerator",
                table: "stock_count_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_expected_quantity_denominator",
                table: "stock_count_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_expected_quantity_numerator",
                table: "stock_count_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_variance_quantity_denominator",
                table: "stock_count_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_variance_quantity_numerator",
                table: "stock_count_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "quantity",
                table: "stock_balances",
                type: "numeric(38,18)",
                precision: 38,
                scale: 18,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)",
                oldPrecision: 38,
                oldScale: 18);

            migrationBuilder.AddColumn<string>(
                name: "exact_quantity_denominator",
                table: "stock_balances",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_quantity_numerator",
                table: "stock_balances",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_quantity_denominator",
                table: "opening_stock_baselines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exact_quantity_numerator",
                table: "opening_stock_baselines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "exact_quantity_denominator",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "exact_quantity_numerator",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "exact_counted_quantity_denominator",
                table: "stock_count_lines");

            migrationBuilder.DropColumn(
                name: "exact_counted_quantity_numerator",
                table: "stock_count_lines");

            migrationBuilder.DropColumn(
                name: "exact_expected_quantity_denominator",
                table: "stock_count_lines");

            migrationBuilder.DropColumn(
                name: "exact_expected_quantity_numerator",
                table: "stock_count_lines");

            migrationBuilder.DropColumn(
                name: "exact_variance_quantity_denominator",
                table: "stock_count_lines");

            migrationBuilder.DropColumn(
                name: "exact_variance_quantity_numerator",
                table: "stock_count_lines");

            migrationBuilder.DropColumn(
                name: "exact_quantity_denominator",
                table: "stock_balances");

            migrationBuilder.DropColumn(
                name: "exact_quantity_numerator",
                table: "stock_balances");

            migrationBuilder.DropColumn(
                name: "exact_quantity_denominator",
                table: "opening_stock_baselines");

            migrationBuilder.DropColumn(
                name: "exact_quantity_numerator",
                table: "opening_stock_baselines");

            migrationBuilder.AlterColumn<decimal>(
                name: "quantity",
                table: "stock_movements",
                type: "numeric(38,18)",
                precision: 38,
                scale: 18,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)",
                oldPrecision: 38,
                oldScale: 18,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "quantity",
                table: "stock_balances",
                type: "numeric(38,18)",
                precision: 38,
                scale: 18,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)",
                oldPrecision: 38,
                oldScale: 18,
                oldNullable: true);
        }
    }
}
