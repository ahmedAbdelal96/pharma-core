using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class ProductPackagingAndUnitDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "product_packaging_definitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    validation_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provenance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    effective_from_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    effective_to_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    approval_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_packaging_definitions", x => x.id);
                    table.CheckConstraint("ck_packaging_definition_status_valid", "status IN ('Draft', 'Approved', 'Superseded', 'Rejected')");
                    table.CheckConstraint("ck_packaging_definition_validation_valid", "validation_status IN ('Unresolved', 'Valid', 'Invalid', 'Exception')");
                    table.CheckConstraint("ck_packaging_definition_version_positive", "version_number > 0");
                    table.ForeignKey(
                        name: "FK_product_packaging_definitions_catalog_products_catalog_prod~",
                        column: x => x.catalog_product_id,
                        principalTable: "catalog_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "unit_definitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    lifecycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provenance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    legacy_source_system = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_table = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    legacy_deleted_raw = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_unit_definitions", x => x.id);
                    table.CheckConstraint("ck_unit_definitions_name_ar_non_empty", "btrim(name_ar) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "product_packaging_levels",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_packaging_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    level_order = table.Column<int>(type: "integer", nullable: false),
                    units_per_reference_unit = table.Column<decimal>(type: "numeric(38,12)", precision: 38, scale: 12, nullable: false),
                    sellable = table.Column<bool>(type: "boolean", nullable: false),
                    purchasable = table.Column<bool>(type: "boolean", nullable: false),
                    source_evidence_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_packaging_levels", x => x.id);
                    table.CheckConstraint("ck_packaging_level_factor_positive", "units_per_reference_unit > 0");
                    table.CheckConstraint("ck_packaging_level_order_valid", "level_order BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_product_packaging_levels_product_packaging_definitions_prod~",
                        column: x => x.product_packaging_definition_id,
                        principalTable: "product_packaging_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_product_packaging_levels_unit_definitions_unit_definition_id",
                        column: x => x.unit_definition_id,
                        principalTable: "unit_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_product_packaging_definitions_catalog_product_id",
                table: "product_packaging_definitions",
                column: "catalog_product_id",
                unique: true,
                filter: "status = 'Approved'");

            migrationBuilder.CreateIndex(
                name: "IX_product_packaging_definitions_catalog_product_id_status",
                table: "product_packaging_definitions",
                columns: new[] { "catalog_product_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_product_packaging_definitions_catalog_product_id_version_nu~",
                table: "product_packaging_definitions",
                columns: new[] { "catalog_product_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_packaging_levels_product_packaging_definition_id_le~",
                table: "product_packaging_levels",
                columns: new[] { "product_packaging_definition_id", "level_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_packaging_levels_unit_definition_id",
                table: "product_packaging_levels",
                column: "unit_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_unit_definitions_code",
                table: "unit_definitions",
                column: "code",
                filter: "code IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_unit_definitions_legacy_source_system_legacy_source_table_l~",
                table: "unit_definitions",
                columns: new[] { "legacy_source_system", "legacy_source_table", "legacy_source_id" },
                unique: true,
                filter: "legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_unit_definitions_lifecycle",
                table: "unit_definitions",
                column: "lifecycle");

            migrationBuilder.Sql("""
                INSERT INTO permissions (id, code, name_en, name_ar, module, sensitivity, is_active, created_at_utc, updated_at_utc)
                VALUES
                    ('8260e4a1-c0d7-2913-3ce4-39d7a591ceaa', 'products.packaging.view', 'products.packaging.view', 'عرض عبوة الصنف', 'products', 'Low', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('30189a5c-13f3-bace-05cc-34246d8931b4', 'products.packaging.edit', 'products.packaging.edit', 'تعديل عبوة الصنف', 'products', 'Medium', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('03f6d1aa-8fa5-3675-f52e-faa1baad6375', 'products.packaging.approve', 'products.packaging.approve', 'اعتماد عبوة الصنف', 'products', 'High', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('a5914ef9-20a9-fe42-5e22-0705b08a7cc8', 'products.packaging.history.view', 'products.packaging.history.view', 'عرض تاريخ عبوة الصنف', 'products', 'Medium', TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
                ON CONFLICT (code) DO UPDATE SET name_ar = EXCLUDED.name_ar, module = EXCLUDED.module, sensitivity = EXCLUDED.sensitivity, is_active = TRUE, updated_at_utc = CURRENT_TIMESTAMP;

                INSERT INTO role_permissions (role_id, permission_id, granted_at_utc)
                SELECT roles.id, permissions.id, CURRENT_TIMESTAMP
                FROM roles CROSS JOIN permissions
                WHERE roles.code IN ('OWNER', 'MANAGER')
                  AND permissions.code IN ('products.packaging.view', 'products.packaging.edit', 'products.packaging.approve', 'products.packaging.history.view')
                ON CONFLICT (role_id, permission_id) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM role_permissions
                WHERE permission_id IN (SELECT id FROM permissions WHERE code IN ('products.packaging.view', 'products.packaging.edit', 'products.packaging.approve', 'products.packaging.history.view'));
                DELETE FROM permissions
                WHERE code IN ('products.packaging.view', 'products.packaging.edit', 'products.packaging.approve', 'products.packaging.history.view');
                """);
            migrationBuilder.DropTable(
                name: "product_packaging_levels");

            migrationBuilder.DropTable(
                name: "product_packaging_definitions");

            migrationBuilder.DropTable(
                name: "unit_definitions");
        }
    }
}
