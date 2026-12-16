using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class CashFinancialOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "account_movements",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reverses_movement_id",
                table: "account_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "transfer_group_id",
                table: "account_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cash_balance_reconciliations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    book_balance = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    book_balance_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    counted_balance = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    counted_balance_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    variance = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    variance_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cash_balance_reconciliations", x => x.id);
                    table.ForeignKey(
                        name: "FK_cash_balance_reconciliations_financial_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "financial_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "financial_opening_balances",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    effective_date = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    source_evidence_ids_json = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    posted_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    review_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_opening_balances", x => x.id);
                    table.CheckConstraint("ck_financial_opening_balances_amount_nonnegative", "amount >= 0");
                    table.CheckConstraint("ck_financial_opening_balances_reason", "btrim(reason) <> ''");
                    table.CheckConstraint("ck_financial_opening_balances_status", "status IN ('PendingApproval','Approved','Rejected')");
                    table.ForeignKey(
                        name: "FK_financial_opening_balances_account_movements_posted_movemen~",
                        column: x => x.posted_movement_id,
                        principalTable: "account_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supplier_payables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    original_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    outstanding_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    original_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    outstanding_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supplier_payables", x => x.id);
                    table.CheckConstraint("ck_supplier_payables_original_nonnegative", "original_amount >= 0");
                    table.CheckConstraint("ck_supplier_payables_precision", "original_amount = round(original_amount, 4) AND outstanding_amount = round(outstanding_amount, 4)");
                    table.ForeignKey(
                        name: "FK_supplier_payables_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supplier_payable_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_payable_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_document_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supplier_payable_adjustments", x => x.id);
                    table.CheckConstraint("ck_supplier_payable_adjustments_positive", "amount > 0");
                    table.ForeignKey(
                        name: "FK_supplier_payable_adjustments_supplier_payables_supplier_pay~",
                        column: x => x.supplier_payable_id,
                        principalTable: "supplier_payables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supplier_payment_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_payable_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supplier_payment_allocations", x => x.id);
                    table.CheckConstraint("ck_supplier_payment_allocations_positive", "amount > 0");
                    table.ForeignKey(
                        name: "FK_supplier_payment_allocations_account_movements_account_move~",
                        column: x => x.account_movement_id,
                        principalTable: "account_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_supplier_payment_allocations_supplier_payables_supplier_pay~",
                        column: x => x.supplier_payable_id,
                        principalTable: "supplier_payables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_reverses_movement_id",
                table: "account_movements",
                column: "reverses_movement_id",
                unique: true,
                filter: "reverses_movement_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_account_movements_transfer_group_id",
                table: "account_movements",
                column: "transfer_group_id");

            migrationBuilder.CreateIndex(
                name: "IX_cash_balance_reconciliations_account_id_business_date_creat~",
                table: "cash_balance_reconciliations",
                columns: new[] { "account_id", "business_date", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_opening_balances_idempotency_key",
                table: "financial_opening_balances",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_opening_balances_posted_movement_id",
                table: "financial_opening_balances",
                column: "posted_movement_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_opening_balances_status",
                table: "financial_opening_balances",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_financial_opening_balances_target_type_target_id",
                table: "financial_opening_balances",
                columns: new[] { "target_type", "target_id" },
                unique: true,
                filter: "status IN ('PendingApproval','Approved')");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payable_adjustments_idempotency_key",
                table: "supplier_payable_adjustments",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payable_adjustments_supplier_payable_id",
                table: "supplier_payable_adjustments",
                column: "supplier_payable_id");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payables_idempotency_key",
                table: "supplier_payables",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payables_supplier_id_business_date_created_at_utc",
                table: "supplier_payables",
                columns: new[] { "supplier_id", "business_date", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payables_supplier_id_source_document_id",
                table: "supplier_payables",
                columns: new[] { "supplier_id", "source_document_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payment_allocations_account_movement_id_supplier_p~",
                table: "supplier_payment_allocations",
                columns: new[] { "account_movement_id", "supplier_payable_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_supplier_payment_allocations_supplier_payable_id",
                table: "supplier_payment_allocations",
                column: "supplier_payable_id");

            migrationBuilder.AddForeignKey(
                name: "FK_account_movements_account_movements_reverses_movement_id",
                table: "account_movements",
                column: "reverses_movement_id",
                principalTable: "account_movements",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_account_movements_account_movements_reverses_movement_id",
                table: "account_movements");

            migrationBuilder.DropTable(
                name: "cash_balance_reconciliations");

            migrationBuilder.DropTable(
                name: "financial_opening_balances");

            migrationBuilder.DropTable(
                name: "supplier_payable_adjustments");

            migrationBuilder.DropTable(
                name: "supplier_payment_allocations");

            migrationBuilder.DropTable(
                name: "supplier_payables");

            migrationBuilder.DropIndex(
                name: "IX_account_movements_reverses_movement_id",
                table: "account_movements");

            migrationBuilder.DropIndex(
                name: "IX_account_movements_transfer_group_id",
                table: "account_movements");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "account_movements");

            migrationBuilder.DropColumn(
                name: "reverses_movement_id",
                table: "account_movements");

            migrationBuilder.DropColumn(
                name: "transfer_group_id",
                table: "account_movements");
        }
    }
}
