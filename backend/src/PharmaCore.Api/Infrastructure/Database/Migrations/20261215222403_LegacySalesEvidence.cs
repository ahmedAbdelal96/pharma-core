using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacySalesEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "legacy_sales_evidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceLineageId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SourceTable = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SourceRecordId = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    SourceFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DocumentKind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    HistoricalStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SourceDocumentNumber = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SourceDocumentDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SourceInsertedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CustomerAttribution = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                    StoreLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    CashierSourceId = table.Column<string>(type: "text", nullable: true),
                    CashierEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    InsertActorSourceId = table.Column<string>(type: "text", nullable: true),
                    InsertActorEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    RawHeaderJson = table.Column<string>(type: "jsonb", nullable: false),
                    MappingReviewJson = table.Column<string>(type: "jsonb", nullable: false),
                    ImportedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_sales_evidence", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "legacy_sales_line_evidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceTable = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SourceRecordId = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    SourceFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CatalogProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalSaleDocumentId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalSaleLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalSalesSourceId = table.Column<string>(type: "text", nullable: true),
                    OriginalDetailsSourceId = table.Column<string>(type: "text", nullable: true),
                    UnitStatus = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    MappingReviewJson = table.Column<string>(type: "jsonb", nullable: false),
                    RawLineJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_sales_line_evidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_legacy_sales_line_evidence_legacy_sales_evidence_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "legacy_sales_evidence",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_evidence_CustomerId",
                table: "legacy_sales_evidence",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_evidence_SourceDocumentDate_DocumentKind",
                table: "legacy_sales_evidence",
                columns: new[] { "SourceDocumentDate", "DocumentKind" });

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_evidence_SourceLineageId_SourceTable_SourceRec~",
                table: "legacy_sales_evidence",
                columns: new[] { "SourceLineageId", "SourceTable", "SourceRecordId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_evidence_StoreLocationId",
                table: "legacy_sales_evidence",
                column: "StoreLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_line_evidence_CatalogProductId",
                table: "legacy_sales_line_evidence",
                column: "CatalogProductId");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_line_evidence_DocumentId_SourceTable_SourceRec~",
                table: "legacy_sales_line_evidence",
                columns: new[] { "DocumentId", "SourceTable", "SourceRecordId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_sales_line_evidence_OriginalSalesSourceId_OriginalDe~",
                table: "legacy_sales_line_evidence",
                columns: new[] { "OriginalSalesSourceId", "OriginalDetailsSourceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_sales_line_evidence");

            migrationBuilder.DropTable(
                name: "legacy_sales_evidence");
        }
    }
}
