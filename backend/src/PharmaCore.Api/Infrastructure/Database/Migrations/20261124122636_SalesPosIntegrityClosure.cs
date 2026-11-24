using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SalesPosIntegrityClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "customer_collection_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_receivable_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_collection_allocations", x => x.id);
                    table.CheckConstraint("ck_customer_collection_allocations_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "FK_customer_collection_allocations_account_movements_account_m~",
                        column: x => x.account_movement_id,
                        principalTable: "account_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_customer_collection_allocations_customer_receivables_custom~",
                        column: x => x.customer_receivable_id,
                        principalTable: "customer_receivables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_collection_allocations_account_movement_id_custome~",
                table: "customer_collection_allocations",
                columns: new[] { "account_movement_id", "customer_receivable_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_collection_allocations_customer_receivable_id",
                table: "customer_collection_allocations",
                column: "customer_receivable_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "customer_collection_allocations");
        }
    }
}
