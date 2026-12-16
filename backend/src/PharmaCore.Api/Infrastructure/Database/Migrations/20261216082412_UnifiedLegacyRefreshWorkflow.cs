using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class UnifiedLegacyRefreshWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "legacy_unified_refresh_executions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    backup_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    mapping_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    legacy_import_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_lineage_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    source_database_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    snapshot_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    source_backup_started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    current_stage = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    source_stage_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    products_stage_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    inventory_stage_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    business_stage_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    products_result_json = table.Column<string>(type: "jsonb", nullable: true),
                    inventory_result_json = table.Column<string>(type: "jsonb", nullable: true),
                    business_result_json = table.Column<string>(type: "jsonb", nullable: true),
                    failure_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_unified_refresh_executions", x => x.id);
                    table.CheckConstraint("ck_legacy_unified_refresh_business_stage", "business_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
                    table.CheckConstraint("ck_legacy_unified_refresh_inventory_stage", "inventory_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
                    table.CheckConstraint("ck_legacy_unified_refresh_products_stage", "products_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
                    table.CheckConstraint("ck_legacy_unified_refresh_source_stage", "source_stage_status IN ('Pending','Running','Completed','Failed','Rejected')");
                    table.CheckConstraint("ck_legacy_unified_refresh_status", "status IN ('Running','Completed','Rejected','Failed')");
                    table.ForeignKey(
                        name: "FK_legacy_unified_refresh_executions_legacy_import_runs_legacy~",
                        column: x => x.legacy_import_run_id,
                        principalTable: "legacy_import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_unified_refresh_executions_legacy_import_run_id",
                table: "legacy_unified_refresh_executions",
                column: "legacy_import_run_id",
                unique: true,
                filter: "legacy_import_run_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_unified_refresh_executions_status_started_at_utc",
                table: "legacy_unified_refresh_executions",
                columns: new[] { "status", "started_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_unified_refresh_executions");
        }
    }
}
