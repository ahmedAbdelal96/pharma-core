using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PharmaCore.Api.Infrastructure.Database;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations;

[DbContext(typeof(PharmaCoreDbContext))]
[Migration("20261119003000_IdentityFinalHardening")]
public partial class IdentityFinalHardening : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddCheckConstraint(
            name: "ck_user_permission_overrides_scope_not_configured",
            table: "user_permission_overrides",
            sql: "scope_store_id IS NULL");

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION pharmacore_reject_audit_mutation()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                IF current_user <> 'pharmacore_audit_maintenance' THEN
                    RAISE EXCEPTION 'security_audit_log is append-only for the application role';
                END IF;
                RETURN COALESCE(NEW, OLD);
            END;
            $$;

            DROP TRIGGER IF EXISTS trg_security_audit_append_only ON security_audit_log;
            CREATE TRIGGER trg_security_audit_append_only
            BEFORE UPDATE OR DELETE ON security_audit_log
            FOR EACH ROW EXECUTE FUNCTION pharmacore_reject_audit_mutation();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_security_audit_append_only ON security_audit_log;");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS pharmacore_reject_audit_mutation();");
        migrationBuilder.DropCheckConstraint(
            name: "ck_user_permission_overrides_scope_not_configured",
            table: "user_permission_overrides");
    }
}
