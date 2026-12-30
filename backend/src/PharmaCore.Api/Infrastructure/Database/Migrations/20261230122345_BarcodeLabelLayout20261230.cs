using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class BarcodeLabelLayout20261230 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "item_code_snapshot",
                table: "product_label_print_queue_items",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "supplier_code_snapshot",
                table: "product_label_print_queue_items",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "supplier_id_snapshot",
                table: "product_label_print_queue_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "barcode_height_mm",
                table: "barcode_label_configs",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "font_scale_percent",
                table: "barcode_label_configs",
                type: "integer",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<int>(
                name: "label_height_mm",
                table: "barcode_label_configs",
                type: "integer",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<int>(
                name: "label_width_mm",
                table: "barcode_label_configs",
                type: "integer",
                nullable: false,
                defaultValue: 58);

            migrationBuilder.AddColumn<string>(
                name: "layout_fields_json",
                table: "barcode_label_configs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "medicine_name_language",
                table: "barcode_label_configs",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Arabic");

            migrationBuilder.AddCheckConstraint(
                name: "ck_barcode_label_barcode_height",
                table: "barcode_label_configs",
                sql: "barcode_height_mm BETWEEN 5 AND 40 AND barcode_height_mm < label_height_mm");

            migrationBuilder.AddCheckConstraint(
                name: "ck_barcode_label_font_scale",
                table: "barcode_label_configs",
                sql: "font_scale_percent BETWEEN 70 AND 160");

            migrationBuilder.AddCheckConstraint(
                name: "ck_barcode_label_height",
                table: "barcode_label_configs",
                sql: "label_height_mm BETWEEN 15 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_barcode_label_name_language",
                table: "barcode_label_configs",
                sql: "medicine_name_language IN ('Arabic','English','Both')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_barcode_label_width",
                table: "barcode_label_configs",
                sql: "label_width_mm BETWEEN 20 AND 60");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_barcode_label_barcode_height",
                table: "barcode_label_configs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_barcode_label_font_scale",
                table: "barcode_label_configs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_barcode_label_height",
                table: "barcode_label_configs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_barcode_label_name_language",
                table: "barcode_label_configs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_barcode_label_width",
                table: "barcode_label_configs");

            migrationBuilder.DropColumn(
                name: "item_code_snapshot",
                table: "product_label_print_queue_items");

            migrationBuilder.DropColumn(
                name: "supplier_code_snapshot",
                table: "product_label_print_queue_items");

            migrationBuilder.DropColumn(
                name: "supplier_id_snapshot",
                table: "product_label_print_queue_items");

            migrationBuilder.DropColumn(
                name: "barcode_height_mm",
                table: "barcode_label_configs");

            migrationBuilder.DropColumn(
                name: "font_scale_percent",
                table: "barcode_label_configs");

            migrationBuilder.DropColumn(
                name: "label_height_mm",
                table: "barcode_label_configs");

            migrationBuilder.DropColumn(
                name: "label_width_mm",
                table: "barcode_label_configs");

            migrationBuilder.DropColumn(
                name: "layout_fields_json",
                table: "barcode_label_configs");

            migrationBuilder.DropColumn(
                name: "medicine_name_language",
                table: "barcode_label_configs");
        }
    }
}
