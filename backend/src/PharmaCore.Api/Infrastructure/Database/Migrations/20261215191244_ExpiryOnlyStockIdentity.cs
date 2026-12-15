using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ExpiryOnlyStockIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_identities_batch_status_valid",
                table: "stock_identities");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_identities_batch_status_valid",
                table: "stock_identities",
                sql: "batch_identity_status IN ('Verified', 'Absent', 'Unknown', 'NotSupplied', 'ExpiryOnly')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_identities_batch_status_valid",
                table: "stock_identities");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_identities_batch_status_valid",
                table: "stock_identities",
                sql: "batch_identity_status IN ('Verified', 'Absent', 'Unknown', 'NotSupplied')");
        }
    }
}
