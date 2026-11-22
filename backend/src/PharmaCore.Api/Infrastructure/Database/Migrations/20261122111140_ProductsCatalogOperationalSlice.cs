using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ProductsCatalogOperationalSlice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "catalog_products",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    legacy_source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    scientific_name_candidate = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    lifecycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Active"),
                    legacy_active_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_deleted_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_product_drug_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_product_has_expire_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_amount_zero_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_product_minus_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_product_made_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    legacy_unit1_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_unit1_part2_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_unit1_part3_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_sale_unit_raw = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit_evidence_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Unresolved"),
                    legacy_company_id = table.Column<long>(type: "bigint", nullable: true),
                    legacy_group_id = table.Column<long>(type: "bigint", nullable: true),
                    legacy_description_id = table.Column<long>(type: "bigint", nullable: true),
                    legacy_dose_id = table.Column<long>(type: "bigint", nullable: true),
                    legacy_site_id = table.Column<long>(type: "bigint", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_products", x => x.id);
                    table.CheckConstraint("ck_catalog_products_lifecycle_valid", "lifecycle IN ('Draft', 'Active', 'Retired')");
                    table.CheckConstraint("ck_catalog_products_name_ar_non_empty", "btrim(name_ar) <> ''");
                    table.CheckConstraint("ck_catalog_products_unit_evidence_valid", "unit_evidence_status IN ('Unresolved', 'Approved')");
                });

            migrationBuilder.CreateTable(
                name: "product_identifiers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    raw_value = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    normalized_value = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    source_field = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    provenance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    review_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    legacy_source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_identifiers", x => x.id);
                    table.CheckConstraint("ck_product_identifiers_kind_valid", "kind IN ('ProductCode', 'FastCode', 'InternalCode', 'PrintBarcode', 'Other')");
                    table.CheckConstraint("ck_product_identifiers_review_state_valid", "review_state IN ('APPROVED', 'UNREVIEWED', 'COLLISION', 'REJECTED')");
                    table.CheckConstraint("ck_product_identifiers_value_non_empty", "btrim(raw_value) <> '' AND btrim(normalized_value) <> ''");
                    table.ForeignKey(
                        name: "FK_product_identifiers_catalog_products_catalog_product_id",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_catalog_products_legacy_source_system_legacy_source_table_l~",
                table: "catalog_products",
                columns: new[] { "legacy_source_system", "legacy_source_table", "legacy_source_id" },
                unique: true,
                filter: "legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_products_lifecycle",
                table: "catalog_products",
                column: "lifecycle");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_products_name_ar",
                table: "catalog_products",
                column: "name_ar");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_products_name_en",
                table: "catalog_products",
                column: "name_en");

            migrationBuilder.CreateIndex(
                name: "IX_product_identifiers_catalog_product_id",
                table: "product_identifiers",
                column: "catalog_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_identifiers_normalized_value_kind",
                table: "product_identifiers",
                columns: new[] { "normalized_value", "kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "product_identifiers");

            migrationBuilder.DropTable(
                name: "catalog_products");
        }
    }
}
