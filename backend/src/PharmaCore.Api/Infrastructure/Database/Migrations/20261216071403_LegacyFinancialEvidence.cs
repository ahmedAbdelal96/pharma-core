using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyFinancialEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "legacy_financial_evidence",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_lineage_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    source_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    evidence_kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    classification_status = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    source_inserted_at_text = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    source_date = table.Column<DateOnly>(type: "date", nullable: true),
                    amount_text = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_source_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    actor_name_ar = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    safe_fields_json = table.Column<string>(type: "jsonb", nullable: false),
                    raw_evidence_json = table.Column<string>(type: "jsonb", nullable: false),
                    is_current_snapshot = table.Column<bool>(type: "boolean", nullable: false),
                    review_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    review_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    imported_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_financial_evidence", x => x.id);
                    table.CheckConstraint("ck_legacy_financial_evidence_identity", "btrim(source_lineage_id) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> '' AND btrim(source_fingerprint) <> ''");
                    table.CheckConstraint("ck_legacy_financial_evidence_review_status", "review_status IN ('NeedsReview','ReviewedDeferred')");
                });

            migrationBuilder.CreateTable(
                name: "legacy_financial_evidence_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    financial_evidence_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relationship_kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    related_source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    related_source_record_id = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    target_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resolution_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    reference_field = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_financial_evidence_links", x => x.id);
                    table.ForeignKey(
                        name: "FK_legacy_financial_evidence_links_legacy_financial_evidence_f~",
                        column: x => x.financial_evidence_id,
                        principalTable: "legacy_financial_evidence",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_customer_id",
                table: "legacy_financial_evidence",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_source_date_evidence_kind",
                table: "legacy_financial_evidence",
                columns: new[] { "source_date", "evidence_kind" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_source_lineage_id_source_table_s~1",
                table: "legacy_financial_evidence",
                columns: new[] { "source_lineage_id", "source_table", "source_record_id", "source_fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_source_lineage_id_source_table_so~",
                table: "legacy_financial_evidence",
                columns: new[] { "source_lineage_id", "source_table", "source_record_id", "is_current_snapshot" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_supplier_id",
                table: "legacy_financial_evidence",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_links_financial_evidence_id_relat~",
                table: "legacy_financial_evidence_links",
                columns: new[] { "financial_evidence_id", "relationship_kind", "related_source_table", "related_source_record_id", "reference_field" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_links_related_source_table_relate~",
                table: "legacy_financial_evidence_links",
                columns: new[] { "related_source_table", "related_source_record_id" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_financial_evidence_links_target_document_id",
                table: "legacy_financial_evidence_links",
                column: "target_document_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_financial_evidence_links");

            migrationBuilder.DropTable(
                name: "legacy_financial_evidence");
        }
    }
}
