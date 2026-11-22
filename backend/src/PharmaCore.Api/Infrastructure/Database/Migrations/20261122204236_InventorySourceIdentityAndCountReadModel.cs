using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class InventorySourceIdentityAndCountReadModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_identities_stock_identity_key",
                table: "stock_identities");

            migrationBuilder.AddColumn<string>(
                name: "source_identity_key",
                table: "stock_identities",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_source_identity_key",
                table: "stock_identities",
                column: "source_identity_key",
                unique: true,
                filter: "provenance = 'LEGACY_EVIDENCE' AND source_identity_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_stock_identity_key",
                table: "stock_identities",
                column: "stock_identity_key",
                unique: true,
                filter: "provenance = 'MODERN'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stock_identities_source_identity_key",
                table: "stock_identities");

            migrationBuilder.DropIndex(
                name: "IX_stock_identities_stock_identity_key",
                table: "stock_identities");

            migrationBuilder.DropColumn(
                name: "source_identity_key",
                table: "stock_identities");

            migrationBuilder.CreateIndex(
                name: "IX_stock_identities_stock_identity_key",
                table: "stock_identities",
                column: "stock_identity_key",
                unique: true);
        }
    }
}
