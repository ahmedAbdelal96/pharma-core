using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyStockSnapshotCosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "legacy_vendor_id",
                table: "legacy_stock_snapshots",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "raw_buy_price_text",
                table: "legacy_stock_snapshots",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "raw_sell_price_text",
                table: "legacy_stock_snapshots",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "raw_tax_price_text",
                table: "legacy_stock_snapshots",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "legacy_vendor_id",
                table: "legacy_stock_snapshots");

            migrationBuilder.DropColumn(
                name: "raw_buy_price_text",
                table: "legacy_stock_snapshots");

            migrationBuilder.DropColumn(
                name: "raw_sell_price_text",
                table: "legacy_stock_snapshots");

            migrationBuilder.DropColumn(
                name: "raw_tax_price_text",
                table: "legacy_stock_snapshots");
        }
    }
}
