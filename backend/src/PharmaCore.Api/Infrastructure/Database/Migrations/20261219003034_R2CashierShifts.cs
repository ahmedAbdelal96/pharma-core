using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R2CashierShifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "require_cashier_shift",
                table: "financial_accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "cashier_shift_id",
                table: "account_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cashier_shifts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cashier_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    opening_count = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    opening_count_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    expected_closing = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    expected_closing_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    counted_closing = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    counted_closing_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    variance = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    variance_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    close_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    review_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    handed_over_to_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opened_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reviewed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cashier_shifts", x => x.id);
                    table.CheckConstraint("ck_cashier_shifts_close_values", "(counted_closing IS NULL AND expected_closing IS NULL AND variance IS NULL) OR (counted_closing >= 0 AND expected_closing IS NOT NULL AND variance = counted_closing - expected_closing)");
                    table.CheckConstraint("ck_cashier_shifts_opening_count", "opening_count >= 0 AND opening_count = round(opening_count, 4)");
                    table.CheckConstraint("ck_cashier_shifts_status", "status IN ('Open','Closed','NeedsReview','Reviewed')");
                    table.ForeignKey(
                        name: "FK_cashier_shifts_financial_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "financial_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cashier_shifts_user_accounts_cashier_user_id",
                        column: x => x.cashier_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_cashier_shift_id_business_date_created_at~",
                table: "account_movements",
                columns: new[] { "cashier_shift_id", "business_date", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_cashier_shifts_account_id",
                table: "cashier_shifts",
                column: "account_id",
                unique: true,
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_cashier_shifts_cashier_user_id_business_date_opened_at_utc",
                table: "cashier_shifts",
                columns: new[] { "cashier_user_id", "business_date", "opened_at_utc" });

            migrationBuilder.AddForeignKey(
                name: "FK_account_movements_cashier_shifts_cashier_shift_id",
                table: "account_movements",
                column: "cashier_shift_id",
                principalTable: "cashier_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_account_movements_cashier_shifts_cashier_shift_id",
                table: "account_movements");

            migrationBuilder.DropTable(
                name: "cashier_shifts");

            migrationBuilder.DropIndex(
                name: "IX_account_movements_cashier_shift_id_business_date_created_at~",
                table: "account_movements");

            migrationBuilder.DropColumn(
                name: "require_cashier_shift",
                table: "financial_accounts");

            migrationBuilder.DropColumn(
                name: "cashier_shift_id",
                table: "account_movements");
        }
    }
}
