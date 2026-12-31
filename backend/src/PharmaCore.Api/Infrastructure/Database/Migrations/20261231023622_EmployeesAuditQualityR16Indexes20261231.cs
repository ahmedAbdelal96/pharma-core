using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class EmployeesAuditQualityR16Indexes20261231 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_duplicate_merges_created_by_user_id",
                table: "duplicate_merges");

            migrationBuilder.CreateIndex(
                name: "ix_security_audit_logs_actor_occurred_r16",
                table: "security_audit_log",
                columns: new[] { "actor_user_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_security_audit_logs_module_action_occurred_r16",
                table: "security_audit_log",
                columns: new[] { "module", "action", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_security_audit_logs_result_occurred_r16",
                table: "security_audit_log",
                columns: new[] { "result", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_legacy_import_changes_domain_kind_created_r16",
                table: "legacy_import_changes",
                columns: new[] { "domain", "change_kind", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_legacy_import_changes_kind_created_r16",
                table: "legacy_import_changes",
                columns: new[] { "change_kind", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_duplicate_merges_actor_created_r16",
                table: "duplicate_merges",
                columns: new[] { "created_by_user_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_duplicate_merges_created_type_r16",
                table: "duplicate_merges",
                columns: new[] { "created_at_utc", "entity_type" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_security_audit_logs_actor_occurred_r16",
                table: "security_audit_log");

            migrationBuilder.DropIndex(
                name: "ix_security_audit_logs_module_action_occurred_r16",
                table: "security_audit_log");

            migrationBuilder.DropIndex(
                name: "ix_security_audit_logs_result_occurred_r16",
                table: "security_audit_log");

            migrationBuilder.DropIndex(
                name: "ix_legacy_import_changes_domain_kind_created_r16",
                table: "legacy_import_changes");

            migrationBuilder.DropIndex(
                name: "ix_legacy_import_changes_kind_created_r16",
                table: "legacy_import_changes");

            migrationBuilder.DropIndex(
                name: "ix_duplicate_merges_actor_created_r16",
                table: "duplicate_merges");

            migrationBuilder.DropIndex(
                name: "ix_duplicate_merges_created_type_r16",
                table: "duplicate_merges");

            migrationBuilder.CreateIndex(
                name: "IX_duplicate_merges_created_by_user_id",
                table: "duplicate_merges",
                column: "created_by_user_id");
        }
    }
}
