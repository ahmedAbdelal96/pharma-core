using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class LegacyProductPromotionAndEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "amount_zero_raw",
                table: "legacy_product_observations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "company_name_ar_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "company_name_en_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_name_ar_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_name_en_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "drug_raw",
                table: "legacy_product_observations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "group_name_ar_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "group_name_en_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "identifier_candidates_json",
                table: "legacy_product_observations",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "made_raw",
                table: "legacy_product_observations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "minus_raw",
                table: "legacy_product_observations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unit1_name_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unit1_sale_raw",
                table: "legacy_product_observations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unit2_name_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unit3_name_candidate",
                table: "legacy_product_observations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_buy_price_candidate",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_company_name_ar_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_company_name_en_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_description_name_ar_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_description_name_en_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_group_name_ar_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_group_name_en_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_sell_price_candidate",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_tax_price_candidate",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit1_name_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit1_sale_raw",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit2_name_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit2_raw",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit3_name_candidate",
                table: "catalog_products",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legacy_unit3_raw",
                table: "catalog_products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "amount_zero_raw",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "company_name_ar_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "company_name_en_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "description_name_ar_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "description_name_en_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "drug_raw",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "group_name_ar_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "group_name_en_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "identifier_candidates_json",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "made_raw",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "minus_raw",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "unit1_name_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "unit1_sale_raw",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "unit2_name_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "unit3_name_candidate",
                table: "legacy_product_observations");

            migrationBuilder.DropColumn(
                name: "legacy_buy_price_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_company_name_ar_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_company_name_en_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_description_name_ar_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_description_name_en_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_group_name_ar_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_group_name_en_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_sell_price_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_tax_price_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit1_name_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit1_sale_raw",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit2_name_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit2_raw",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit3_name_candidate",
                table: "catalog_products");

            migrationBuilder.DropColumn(
                name: "legacy_unit3_raw",
                table: "catalog_products");
        }
    }
}
