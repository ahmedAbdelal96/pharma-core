using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SalesPosCheckoutRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sale_checkout_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    request_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    store_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sale_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    last_observed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    resolution_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sale_checkout_attempts", x => x.id);
                    table.CheckConstraint("ck_sale_checkout_attempts_key_non_empty", "btrim(idempotency_key) <> ''");
                    table.ForeignKey(
                        name: "FK_sale_checkout_attempts_sale_documents_sale_document_id",
                        column: x => x.sale_document_id,
                        principalTable: "sale_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_sale_checkout_attempts_store_locations_store_location_id",
                        column: x => x.store_location_id,
                        principalTable: "store_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sale_checkout_attempts_idempotency_key",
                table: "sale_checkout_attempts",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sale_checkout_attempts_sale_document_id",
                table: "sale_checkout_attempts",
                column: "sale_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_sale_checkout_attempts_store_location_id_actor_user_id_stat~",
                table: "sale_checkout_attempts",
                columns: new[] { "store_location_id", "actor_user_id", "status", "created_at_utc" });

            // Existing installations do not rerun the one-time identity
            // bootstrap seeder. Add the narrowly scoped escalation permission
            // here, while fresh installs still receive it from the catalog.
            migrationBuilder.Sql("""
                INSERT INTO permissions (id, code, name_en, name_ar, module, sensitivity, is_active, created_at_utc, updated_at_utc)
                VALUES ('09b9e6b8-7fb7-4ddc-d48d-8e34def7644c', 'sales.recovery.resolve', 'sales.recovery.resolve', 'تحرير عملية بيع غير محسومة بعد المراجعة', 'sales', 'High', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
                ON CONFLICT (code) DO NOTHING;
                INSERT INTO role_permissions (role_id, permission_id, granted_at_utc)
                SELECT r.id, p.id, CURRENT_TIMESTAMP
                FROM roles r CROSS JOIN permissions p
                WHERE r.code IN ('OWNER', 'MANAGER') AND p.code = 'sales.recovery.resolve'
                ON CONFLICT (role_id, permission_id) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sale_checkout_attempts");
        }
    }
}
