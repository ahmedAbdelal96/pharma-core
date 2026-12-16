using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class CatalogSearchIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");

            migrationBuilder.Sql("CREATE INDEX ix_catalog_products_name_ar_trgm ON catalog_products USING gin (name_ar gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_catalog_products_name_en_trgm ON catalog_products USING gin (name_en gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_catalog_products_scientific_name_trgm ON catalog_products USING gin (scientific_name_candidate gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_product_identifiers_raw_value_trgm ON product_identifiers USING gin (raw_value gin_trgm_ops);");

            migrationBuilder.CreateIndex(
                name: "ix_catalog_products_legacy_source_id",
                table: "catalog_products",
                column: "legacy_source_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_catalog_products_legacy_source_id",
                table: "catalog_products");

            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_product_identifiers_raw_value_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_catalog_products_scientific_name_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_catalog_products_name_en_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_catalog_products_name_ar_trgm;");
        }
    }
}
