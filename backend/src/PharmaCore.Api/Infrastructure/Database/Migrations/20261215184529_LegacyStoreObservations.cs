using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyStoreObservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "legacy_store_observations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    row_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    active_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    inventory_row_count = table.Column<int>(type: "integer", nullable: false),
                    sales_header_count = table.Column<int>(type: "integer", nullable: false),
                    purchase_header_count = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_store_observations", x => x.id);
                    table.CheckConstraint("ck_legacy_store_observations_source_non_empty", "btrim(source_record_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_store_observations_legacy_import_source_snapshots_so~",
                        column: x => x.source_snapshot_id,
                        principalTable: "legacy_import_source_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_store_observations_source_snapshot_id_source_record_~",
                table: "legacy_store_observations",
                columns: new[] { "source_snapshot_id", "source_record_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_store_observations");
        }
    }
}
