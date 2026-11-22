using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SystemSettingsConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "manager_name",
                table: "pharmacy_profiles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "owner_name",
                table: "pharmacy_profiles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "barcode_label_configs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label_pharmacy_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    label_pharmacy_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_barcode_label_configs", x => x.id);
                    table.ForeignKey(
                        name: "FK_barcode_label_configs_platform_installations_platform_insta~",
                        column: x => x.platform_installation_id,
                        principalTable: "platform_installations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "receipt_print_configs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_pharmacy_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    receipt_pharmacy_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    header_text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    footer_text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    copies_per_transaction = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_print_configs", x => x.id);
                    table.CheckConstraint("ck_receipt_print_configs_copies_range", "copies_per_transaction BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_receipt_print_configs_platform_installations_platform_insta~",
                        column: x => x.platform_installation_id,
                        principalTable: "platform_installations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_barcode_label_configs_platform_installation_id",
                table: "barcode_label_configs",
                column: "platform_installation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_print_configs_platform_installation_id",
                table: "receipt_print_configs",
                column: "platform_installation_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "barcode_label_configs");

            migrationBuilder.DropTable(
                name: "receipt_print_configs");

            migrationBuilder.DropColumn(
                name: "manager_name",
                table: "pharmacy_profiles");

            migrationBuilder.DropColumn(
                name: "owner_name",
                table: "pharmacy_profiles");

        }
    }
}
