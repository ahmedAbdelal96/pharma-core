using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyBusinessImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompanyCode",
                table: "suppliers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyActiveRaw",
                table: "suppliers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyDeletedRaw",
                table: "suppliers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyImportedProfileJson",
                table: "suppliers",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyReviewReason",
                table: "suppliers",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySourceFingerprint",
                table: "suppliers",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mobile",
                table: "suppliers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Telephone",
                table: "suppliers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyBuyPriceRaw",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyDiscount1Raw",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyDiscount2Raw",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyDiscount3Raw",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyReviewReason",
                table: "supplier_product_associations",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySellPriceRaw",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySourceFingerprint",
                table: "supplier_product_associations",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySourceId",
                table: "supplier_product_associations",
                type: "character varying(240)",
                maxLength: 240,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySourceSystem",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySourceTable",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyTaxPriceRaw",
                table: "supplier_product_associations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "company_row_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "customer_row_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "financial_evidence_row_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "product_supplier_row_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "supplier_row_count",
                table: "legacy_import_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "customers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_active_raw",
                table: "customers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_deleted_raw",
                table: "customers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_imported_profile_json",
                table: "customers",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "legacy_lifecycle_review_required",
                table: "customers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "legacy_source_fingerprint",
                table: "customers",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_source_id",
                table: "customers",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_source_system",
                table: "customers",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_source_table",
                table: "customers",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mobile",
                table: "customers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_en",
                table: "customers",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "telephone",
                table: "customers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "legacy_business_observations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_table = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_record_id = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    canonical_source_key_json = table.Column<string>(type: "jsonb", nullable: false),
                    row_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    raw_data_json = table.Column<string>(type: "jsonb", nullable: false),
                    change_kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    review_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legacy_business_observations", x => x.id);
                    table.CheckConstraint("ck_legacy_business_observations_source_non_empty", "btrim(source_table) <> '' AND btrim(source_record_id) <> ''");
                    table.ForeignKey(
                        name: "FK_legacy_business_observations_legacy_import_source_snapshots~",
                        column: x => x.source_snapshot_id,
                        principalTable: "legacy_import_source_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_supplier_product_associations_LegacySourceSystem_LegacySour~",
                table: "supplier_product_associations",
                columns: new[] { "LegacySourceSystem", "LegacySourceTable", "LegacySourceId" },
                unique: true,
                filter: "\"LegacySourceSystem\" IS NOT NULL AND \"LegacySourceTable\" IS NOT NULL AND \"LegacySourceId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_customers_legacy_source_system_legacy_source_table_legacy_s~",
                table: "customers",
                columns: new[] { "legacy_source_system", "legacy_source_table", "legacy_source_id" },
                unique: true,
                filter: "legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_legacy_business_observations_source_snapshot_id_source_tabl~",
                table: "legacy_business_observations",
                columns: new[] { "source_snapshot_id", "source_table", "source_record_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legacy_business_observations_source_table_source_record_id",
                table: "legacy_business_observations",
                columns: new[] { "source_table", "source_record_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "legacy_business_observations");

            migrationBuilder.DropIndex(
                name: "IX_supplier_product_associations_LegacySourceSystem_LegacySour~",
                table: "supplier_product_associations");

            migrationBuilder.DropIndex(
                name: "IX_customers_legacy_source_system_legacy_source_table_legacy_s~",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "CompanyCode",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LegacyActiveRaw",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LegacyDeletedRaw",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LegacyImportedProfileJson",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LegacyReviewReason",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LegacySourceFingerprint",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "Mobile",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "Telephone",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "LegacyBuyPriceRaw",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacyDiscount1Raw",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacyDiscount2Raw",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacyDiscount3Raw",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacyReviewReason",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacySellPriceRaw",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacySourceFingerprint",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacySourceId",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacySourceSystem",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacySourceTable",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "LegacyTaxPriceRaw",
                table: "supplier_product_associations");

            migrationBuilder.DropColumn(
                name: "company_row_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "customer_row_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "financial_evidence_row_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "product_supplier_row_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "supplier_row_count",
                table: "legacy_import_runs");

            migrationBuilder.DropColumn(
                name: "address",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_active_raw",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_deleted_raw",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_imported_profile_json",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_lifecycle_review_required",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_source_fingerprint",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_source_id",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_source_system",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "legacy_source_table",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "mobile",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "name_en",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "telephone",
                table: "customers");
        }
    }
}
