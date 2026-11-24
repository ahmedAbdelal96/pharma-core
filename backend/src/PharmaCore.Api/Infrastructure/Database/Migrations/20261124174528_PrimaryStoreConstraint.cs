using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class PrimaryStoreConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_primary",
                table: "store_locations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ux_store_locations_single_primary",
                table: "store_locations",
                column: "is_primary",
                unique: true,
                filter: "is_primary = TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "ck_store_locations_primary_requires_active",
                table: "store_locations",
                sql: "is_primary = FALSE OR lifecycle = 'Active'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_store_locations_single_primary",
                table: "store_locations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_store_locations_primary_requires_active",
                table: "store_locations");

            migrationBuilder.DropColumn(
                name: "is_primary",
                table: "store_locations");
        }
    }
}
