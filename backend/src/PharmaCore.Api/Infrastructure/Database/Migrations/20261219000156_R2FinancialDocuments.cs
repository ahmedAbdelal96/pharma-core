using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class R2FinancialDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "financial_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_operating_result = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_categories", x => x.id);
                    table.CheckConstraint("ck_financial_categories_code", "btrim(code) <> '' AND btrim(name_ar) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "financial_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_number = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    beneficiary = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    supporting_document_reference = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversal_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reversal_idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    posted_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversal_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    posted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reversed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_documents", x => x.id);
                    table.CheckConstraint("ck_financial_documents_amount", "amount > 0 AND amount = round(amount, 4)");
                    table.CheckConstraint("ck_financial_documents_posting", "(status = 'Draft' AND movement_id IS NULL AND posted_at_utc IS NULL) OR (status IN ('Posted','Reversed') AND movement_id IS NOT NULL AND posted_at_utc IS NOT NULL)");
                    table.CheckConstraint("ck_financial_documents_reversal", "(status = 'Reversed' AND reversal_movement_id IS NOT NULL AND reversal_idempotency_key IS NOT NULL AND reversal_reason IS NOT NULL) OR (status <> 'Reversed' AND reversal_movement_id IS NULL AND reversal_idempotency_key IS NULL AND reversal_reason IS NULL)");
                    table.CheckConstraint("ck_financial_documents_text", "btrim(document_number) <> '' AND btrim(amount_text) <> '' AND btrim(description) <> '' AND btrim(idempotency_key) <> ''");
                    table.ForeignKey(
                        name: "FK_financial_documents_account_movements_movement_id",
                        column: x => x.movement_id,
                        principalTable: "account_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_documents_account_movements_reversal_movement_id",
                        column: x => x.reversal_movement_id,
                        principalTable: "account_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_documents_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_documents_financial_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "financial_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_documents_financial_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "financial_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recurring_expense_definitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    suggested_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    expected_amount = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: true),
                    expected_amount_text = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    cadence = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    due_day = table.Column<int>(type: "integer", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recurring_expense_definitions", x => x.id);
                    table.CheckConstraint("ck_recurring_expense_definitions_amount", "(expected_amount IS NULL AND expected_amount_text IS NULL) OR (expected_amount > 0 AND expected_amount = round(expected_amount, 4) AND expected_amount_text <> '')");
                    table.CheckConstraint("ck_recurring_expense_definitions_dates", "ends_on IS NULL OR ends_on >= starts_on");
                    table.ForeignKey(
                        name: "FK_recurring_expense_definitions_financial_accounts_suggested_~",
                        column: x => x.suggested_account_id,
                        principalTable: "financial_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recurring_expense_definitions_financial_categories_category~",
                        column: x => x.category_id,
                        principalTable: "financial_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recurring_expense_occurrences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_key = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    financial_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recurring_expense_occurrences", x => x.id);
                    table.ForeignKey(
                        name: "FK_recurring_expense_occurrences_financial_documents_financial~",
                        column: x => x.financial_document_id,
                        principalTable: "financial_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recurring_expense_occurrences_recurring_expense_definitions~",
                        column: x => x.definition_id,
                        principalTable: "recurring_expense_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_financial_categories_kind_code",
                table: "financial_categories",
                columns: new[] { "kind", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_categories_kind_is_active_sort_order",
                table: "financial_categories",
                columns: new[] { "kind", "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_account_id_business_date",
                table: "financial_documents",
                columns: new[] { "account_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_category_id_business_date",
                table: "financial_documents",
                columns: new[] { "category_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_document_number",
                table: "financial_documents",
                column: "document_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_employee_id",
                table: "financial_documents",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_idempotency_key",
                table: "financial_documents",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_kind_business_date_status",
                table: "financial_documents",
                columns: new[] { "kind", "business_date", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_movement_id",
                table: "financial_documents",
                column: "movement_id",
                unique: true,
                filter: "movement_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_financial_documents_reversal_movement_id",
                table: "financial_documents",
                column: "reversal_movement_id",
                unique: true,
                filter: "reversal_movement_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expense_definitions_category_id",
                table: "recurring_expense_definitions",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expense_definitions_is_active_starts_on_ends_on",
                table: "recurring_expense_definitions",
                columns: new[] { "is_active", "starts_on", "ends_on" });

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expense_definitions_suggested_account_id",
                table: "recurring_expense_definitions",
                column: "suggested_account_id");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expense_occurrences_definition_id_period_key",
                table: "recurring_expense_occurrences",
                columns: new[] { "definition_id", "period_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expense_occurrences_financial_document_id",
                table: "recurring_expense_occurrences",
                column: "financial_document_id",
                unique: true,
                filter: "financial_document_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expense_occurrences_status_due_date",
                table: "recurring_expense_occurrences",
                columns: new[] { "status", "due_date" });

            migrationBuilder.Sql("""
                INSERT INTO financial_categories
                    (id, kind, code, name_ar, is_active, is_system, is_operating_result, sort_order, created_at_utc, updated_at_utc)
                VALUES
                    ('10000000-0000-0000-0000-000000000001', 'Expense', 'RENT', 'إيجار', TRUE, TRUE, FALSE, 10, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000002', 'Expense', 'ELECTRICITY', 'كهرباء', TRUE, TRUE, FALSE, 20, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000003', 'Expense', 'WATER', 'مياه', TRUE, TRUE, FALSE, 30, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000004', 'Expense', 'INTERNET', 'إنترنت', TRUE, TRUE, FALSE, 40, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000005', 'Expense', 'MAINTENANCE', 'صيانة', TRUE, TRUE, FALSE, 50, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000006', 'Expense', 'TRANSPORTATION', 'نقل ومواصلات', TRUE, TRUE, FALSE, 60, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000007', 'Expense', 'SALARIES', 'أجور ورواتب', TRUE, TRUE, FALSE, 70, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000008', 'Expense', 'CLEANING', 'نظافة', TRUE, TRUE, FALSE, 80, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000009', 'Expense', 'OFFICE_SUPPLIES', 'مستلزمات مكتبية', TRUE, TRUE, FALSE, 90, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-00000000000a', 'Expense', 'PAYMENT_FEES', 'رسوم تحصيل', TRUE, TRUE, FALSE, 100, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-00000000000b', 'Expense', 'OTHER', 'مصروفات أخرى', TRUE, TRUE, FALSE, 110, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('20000000-0000-0000-0000-000000000001', 'OtherIncome', 'OPERATING_OTHER', 'دخل تشغيلي آخر', TRUE, TRUE, TRUE, 10, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('20000000-0000-0000-0000-000000000002', 'OtherIncome', 'NON_OPERATING_OTHER', 'إيراد غير تشغيلي', TRUE, TRUE, FALSE, 20, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
                ON CONFLICT (kind, code) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recurring_expense_occurrences");

            migrationBuilder.DropTable(
                name: "financial_documents");

            migrationBuilder.DropTable(
                name: "recurring_expense_definitions");

            migrationBuilder.DropTable(
                name: "financial_categories");
        }
    }
}
