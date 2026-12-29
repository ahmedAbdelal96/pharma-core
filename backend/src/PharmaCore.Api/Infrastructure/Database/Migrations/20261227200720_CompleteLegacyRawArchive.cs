using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class CompleteLegacyRawArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "archived_row_count",
                table: "legacy_import_runs",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "archived_table_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "excluded_sensitive_column_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "legacy_archive_rows",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_table = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    row_ordinal = table.Column<long>(type: "bigint", nullable: false),
                    source_key_json = table.Column<string>(type: "jsonb", nullable: true),
                    row_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    data_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_archive_rows", x => x.id);
                    table.ForeignKey(
                        name: "FK_legacy_archive_rows_legacy_import_source_snapshots_source_s~",
                        column: x => x.source_snapshot_id,
                        principalTable: "legacy_import_source_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "legacy_archive_tables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_table = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    schema_json = table.Column<string>(type: "jsonb", nullable: false),
                    source_row_count = table.Column<long>(type: "bigint", nullable: false),
                    excluded_sensitive_columns_json = table.Column<string>(type: "jsonb", nullable: false),
                    captured_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_archive_tables", x => x.id);
                    table.CheckConstraint("ck_legacy_archive_tables_row_count_non_negative", "source_row_count >= 0");
                    table.ForeignKey(
                        name: "FK_legacy_archive_tables_legacy_import_source_snapshots_source~",
                        column: x => x.source_snapshot_id,
                        principalTable: "legacy_import_source_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_archive_rows_source_snapshot_id_source_table_row_fin~",
                table: "legacy_archive_rows",
                columns: new[] { "source_snapshot_id", "source_table", "row_fingerprint" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_archive_rows_source_snapshot_id_source_table_row_ord~",
                table: "legacy_archive_rows",
                columns: new[] { "source_snapshot_id", "source_table", "row_ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_archive_tables_source_snapshot_id_source_table",
                table: "legacy_archive_tables",
                columns: new[] { "source_snapshot_id", "source_table" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_archive_rows");

            migrationBuilder.DropTable(
                name: "legacy_archive_tables");

            migrationBuilder.DropColumn(
                name: "archived_row_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "archived_table_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "excluded_sensitive_column_count",
                table: "legacy_import_runs");
        }
    }
}
