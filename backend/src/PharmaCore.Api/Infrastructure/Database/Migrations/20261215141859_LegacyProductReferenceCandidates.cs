using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyProductReferenceCandidates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "last_promoted_fingerprint",
                table: "legacy_product_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "legacy_catalog_reference_candidates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_lineage_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    reference_kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    row_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    review_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_catalog_reference_candidates", x => x.id);
                    table.CheckConstraint("ck_legacy_catalog_reference_candidates_identity_non_empty", "btrim(source_lineage_id) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                    table.CheckConstraint("ck_legacy_catalog_reference_candidates_kind_valid", "reference_kind IN ('Company', 'Group', 'Description', 'Unit')");
                    table.CheckConstraint("ck_legacy_catalog_reference_candidates_review_valid", "review_state IN ('UNREVIEWED', 'CONFLICT', 'APPROVED')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_catalog_reference_candidates_source_lineage_id_refer~",
                table: "legacy_catalog_reference_candidates",
                columns: new[] { "source_lineage_id", "reference_kind", "name_ar" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_catalog_reference_candidates_source_lineage_id_sourc~",
                table: "legacy_catalog_reference_candidates",
                columns: new[] { "source_lineage_id", "source_table", "source_record_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_catalog_reference_candidates");

            migrationBuilder.DropColumn(
                name: "last_promoted_fingerprint",
                table: "legacy_product_mappings");
        }
    }
}
