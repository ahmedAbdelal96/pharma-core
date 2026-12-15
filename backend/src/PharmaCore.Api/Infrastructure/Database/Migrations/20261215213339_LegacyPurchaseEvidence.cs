using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyPurchaseEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LegacyOriginalCodeRaw",
                table: "suppliers",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "legacy_purchase_evidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceLineageId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SourceTable = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SourceRecordId = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    SourceFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DocumentKind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    HistoricalStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DocumentNumber = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DocumentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                    StoreLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    RawHeaderJson = table.Column<string>(type: "jsonb", nullable: false),
                    MappingReviewJson = table.Column<string>(type: "jsonb", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_purchase_evidence", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "legacy_purchase_line_evidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceRecordId = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    SourceFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CatalogProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    UnitStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RawLineJson = table.Column<string>(type: "jsonb", nullable: false),
                    MappingReviewJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_purchase_line_evidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_legacy_purchase_line_evidence_legacy_purchase_evidence_Docu~",
                        column: x => x.DocumentId,
                        principalTable: "legacy_purchase_evidence",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_purchase_evidence_DocumentDate_DocumentKind",
                table: "legacy_purchase_evidence",
                columns: new[] { "DocumentDate", "DocumentKind" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_purchase_evidence_SourceLineageId_SourceTable_Source~",
                table: "legacy_purchase_evidence",
                columns: new[] { "SourceLineageId", "SourceTable", "SourceRecordId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_purchase_evidence_StoreLocationId",
                table: "legacy_purchase_evidence",
                column: "StoreLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_purchase_evidence_SupplierId",
                table: "legacy_purchase_evidence",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_purchase_line_evidence_CatalogProductId",
                table: "legacy_purchase_line_evidence",
                column: "CatalogProductId");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_purchase_line_evidence_DocumentId_SourceRecordId",
                table: "legacy_purchase_line_evidence",
                columns: new[] { "DocumentId", "SourceRecordId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_purchase_line_evidence");

            migrationBuilder.DropTable(
                name: "legacy_purchase_evidence");

            migrationBuilder.DropColumn(
                name: "LegacyOriginalCodeRaw",
                table: "suppliers");
        }
    }
}
