using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class IdentitySecureAccessAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_name_non_empty",
                table: "roles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_permissions_name_non_empty",
                table: "permissions");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "roles",
                newName: "name_en");

            migrationBuilder.RenameColumn(
                name: "assigned_at_utc",
                table: "role_permissions",
                newName: "granted_at_utc");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "permissions",
                newName: "name_en");

            migrationBuilder.AddColumn<Guid>(
                name: "assigned_by_user_id",
                table: "user_roles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "failed_login_count",
                table: "user_accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "locked_until_utc",
                table: "user_accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "user_accounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_ar",
                table: "roles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "granted_by_user_id",
                table: "role_permissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "module",
                table: "permissions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_ar",
                table: "permissions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sensitivity",
                table: "permissions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql("UPDATE user_accounts SET status = CASE WHEN is_active THEN 'Active' ELSE 'Suspended' END WHERE status IS NULL;");
            migrationBuilder.Sql("UPDATE roles SET name_ar = name_en WHERE name_ar IS NULL;");
            migrationBuilder.Sql("UPDATE permissions SET name_ar = name_en, module = split_part(code, '.', 1), sensitivity = 'Medium' WHERE name_ar IS NULL OR module IS NULL OR sensitivity IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "user_accounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "name_ar",
                table: "roles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "sensitivity",
                table: "permissions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "module",
                table: "permissions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "name_ar",
                table: "permissions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "user_accounts");

            migrationBuilder.CreateTable(
                name: "legacy_identity_staging",
                columns: table => new
                {
                    legacy_employee_id = table.Column<long>(type: "bigint", nullable: false),
                    legacy_username_present = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    legacy_flags = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    session_count = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    first_session_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_session_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    target_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    migration_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "PENDING"),
                    migration_notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_identity_staging", x => x.legacy_employee_id);
                    table.CheckConstraint("ck_legacy_identity_staging_status_valid", "migration_status IN ('PENDING', 'MAPPED', 'REJECTED', 'DEFERRED')");
                    table.ForeignKey(
                        name: "FK_legacy_identity_staging_employees_target_employee_id",
                        column: x => x.target_employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "security_audit_log",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    module = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    resource_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    resource_id = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    legacy_employee_id = table.Column<long>(type: "bigint", nullable: true),
                    store_scope_id = table.Column<long>(type: "bigint", nullable: true),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    workstation_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ip_address = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    result = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    before_json = table.Column<string>(type: "jsonb", nullable: true),
                    after_json = table.Column<string>(type: "jsonb", nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    schema_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "1"),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_security_audit_log", x => x.id);
                    table.ForeignKey(
                        name: "FK_security_audit_log_user_accounts_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_security_audit_log_user_accounts_target_user_id",
                        column: x => x.target_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "user_credentials",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    algorithm = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    last_changed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    must_change_on_next_login = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_credentials", x => x.id);
                    table.CheckConstraint("ck_user_credentials_algorithm_non_empty", "btrim(algorithm) <> ''");
                    table.ForeignKey(
                        name: "FK_user_credentials_user_accounts_user_account_id",
                        column: x => x.user_account_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_permission_overrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_granted = table.Column<bool>(type: "boolean", nullable: false),
                    scope_store_id = table.Column<long>(type: "bigint", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    granted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    granted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_permission_overrides", x => x.id);
                    table.CheckConstraint("ck_user_permission_overrides_reason_non_empty", "reason IS NULL OR btrim(reason) <> ''");
                    table.ForeignKey(
                        name: "FK_user_permission_overrides_permissions_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_permission_overrides_user_accounts_granted_by_user_id",
                        column: x => x.granted_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_permission_overrides_user_accounts_user_account_id",
                        column: x => x.user_account_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    workstation_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ip_address = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revocation_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_sessions", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_sessions_user_accounts_user_account_id",
                        column: x => x.user_account_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_user_roles_assigned_by_user_id",
                table: "user_roles",
                column: "assigned_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_accounts_status",
                table: "user_accounts",
                column: "status");

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_accounts_failed_login_count_non_negative",
                table: "user_accounts",
                sql: "failed_login_count >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_accounts_status_valid",
                table: "user_accounts",
                sql: "status IN ('Active', 'Suspended', 'Deactivated')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_name_ar_non_empty",
                table: "roles",
                sql: "btrim(name_ar) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_name_non_empty",
                table: "roles",
                sql: "btrim(name_en) <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_role_permissions_granted_by_user_id",
                table: "role_permissions",
                column: "granted_by_user_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permissions_module_non_empty",
                table: "permissions",
                sql: "btrim(module) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permissions_name_ar_non_empty",
                table: "permissions",
                sql: "btrim(name_ar) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permissions_name_non_empty",
                table: "permissions",
                sql: "btrim(name_en) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permissions_sensitivity_valid",
                table: "permissions",
                sql: "sensitivity IN ('Low', 'Medium', 'High', 'Critical')");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_identity_staging_target_employee_id",
                table: "legacy_identity_staging",
                column: "target_employee_id");

            migrationBuilder.CreateIndex(
                name: "IX_security_audit_log_actor_user_id",
                table: "security_audit_log",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_security_audit_log_event_type_occurred_at_utc",
                table: "security_audit_log",
                columns: new[] { "event_type", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_security_audit_log_occurred_at_utc",
                table: "security_audit_log",
                column: "occurred_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_security_audit_log_target_user_id",
                table: "security_audit_log",
                column: "target_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_credentials_user_account_id",
                table: "user_credentials",
                column: "user_account_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_permission_overrides_granted_by_user_id",
                table: "user_permission_overrides",
                column: "granted_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_permission_overrides_permission_id",
                table: "user_permission_overrides",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_permission_overrides_user_account_id_permission_id",
                table: "user_permission_overrides",
                columns: new[] { "user_account_id", "permission_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_sessions_session_token_hash",
                table: "user_sessions",
                column: "session_token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_sessions_user_account_id_expires_at_utc",
                table: "user_sessions",
                columns: new[] { "user_account_id", "expires_at_utc" });

            migrationBuilder.AddForeignKey(
                name: "FK_role_permissions_user_accounts_granted_by_user_id",
                table: "role_permissions",
                column: "granted_by_user_id",
                principalTable: "user_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_user_roles_user_accounts_assigned_by_user_id",
                table: "user_roles",
                column: "assigned_by_user_id",
                principalTable: "user_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_role_permissions_user_accounts_granted_by_user_id",
                table: "role_permissions");

            migrationBuilder.DropForeignKey(
                name: "FK_user_roles_user_accounts_assigned_by_user_id",
                table: "user_roles");

            migrationBuilder.DropTable(
                name: "legacy_identity_staging");

            migrationBuilder.DropTable(
                name: "security_audit_log");

            migrationBuilder.DropTable(
                name: "user_credentials");

            migrationBuilder.DropTable(
                name: "user_permission_overrides");

            migrationBuilder.DropTable(
                name: "user_sessions");

            migrationBuilder.DropIndex(
                name: "IX_user_roles_assigned_by_user_id",
                table: "user_roles");

            migrationBuilder.DropIndex(
                name: "IX_user_accounts_status",
                table: "user_accounts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_user_accounts_failed_login_count_non_negative",
                table: "user_accounts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_user_accounts_status_valid",
                table: "user_accounts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_name_ar_non_empty",
                table: "roles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_name_non_empty",
                table: "roles");

            migrationBuilder.DropIndex(
                name: "IX_role_permissions_granted_by_user_id",
                table: "role_permissions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_permissions_module_non_empty",
                table: "permissions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_permissions_name_ar_non_empty",
                table: "permissions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_permissions_name_non_empty",
                table: "permissions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_permissions_sensitivity_valid",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "assigned_by_user_id",
                table: "user_roles");

            migrationBuilder.DropColumn(
                name: "failed_login_count",
                table: "user_accounts");

            migrationBuilder.DropColumn(
                name: "locked_until_utc",
                table: "user_accounts");

            migrationBuilder.DropColumn(
                name: "status",
                table: "user_accounts");

            migrationBuilder.DropColumn(
                name: "name_ar",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "granted_by_user_id",
                table: "role_permissions");

            migrationBuilder.DropColumn(
                name: "module",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "name_ar",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "sensitivity",
                table: "permissions");

            migrationBuilder.RenameColumn(
                name: "name_en",
                table: "roles",
                newName: "name");

            migrationBuilder.RenameColumn(
                name: "granted_at_utc",
                table: "role_permissions",
                newName: "assigned_at_utc");

            migrationBuilder.RenameColumn(
                name: "name_en",
                table: "permissions",
                newName: "name");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "user_accounts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_name_non_empty",
                table: "roles",
                sql: "btrim(name) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permissions_name_non_empty",
                table: "permissions",
                sql: "btrim(name) <> ''");
        }
    }
}
