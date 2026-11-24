using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SalesCreditRefundLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "customer_receivable_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_receivable_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    source_module = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_receivable_adjustments", x => x.id);
                    table.CheckConstraint("ck_customer_receivable_adjustments_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "FK_customer_receivable_adjustments_customer_receivables_custom~",
                        column: x => x.customer_receivable_id,
                        principalTable: "customer_receivables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_receivable_adjustments_customer_receivable_id_crea~",
                table: "customer_receivable_adjustments",
                columns: new[] { "customer_receivable_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_receivable_adjustments_idempotency_key",
                table: "customer_receivable_adjustments",
                column: "idempotency_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "customer_receivable_adjustments");
        }
    }
}
