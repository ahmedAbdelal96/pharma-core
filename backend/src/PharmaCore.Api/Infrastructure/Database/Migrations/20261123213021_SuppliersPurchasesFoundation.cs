using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PharmaCore.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class SuppliersPurchasesFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "suppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Phone = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Lifecycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Provenance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LegacySourceSystem = table.Column<string>(type: "text", nullable: true),
                    LegacySourceTable = table.Column<string>(type: "text", nullable: true),
                    LegacySourceId = table.Column<string>(type: "text", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_suppliers", x => x.Id);
                    table.CheckConstraint("ck_suppliers_code_non_empty", "btrim(\"Code\") <> ''");
                });

            migrationBuilder.CreateTable(
                name: "purchase_documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    InvoiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    DiscountTotal = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    ChargesTotal = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    GrandTotal = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    LastPostingError = table.Column<string>(type: "text", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_documents", x => x.Id);
                    table.CheckConstraint("ck_purchase_documents_totals_non_negative", "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"ChargesTotal\" >= 0 AND \"GrandTotal\" >= 0");
                    table.ForeignKey(
                        name: "FK_purchase_documents_suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supplier_product_associations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    CatalogProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierProductCode = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    LastBuyPrice = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: true),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Provenance = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supplier_product_associations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_supplier_product_associations_suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "goods_receipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LastPostingError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    FinancialStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_goods_receipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_goods_receipts_purchase_documents_PurchaseDocumentId",
                        column: x => x.PurchaseDocumentId,
                        principalTable: "purchase_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "purchase_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    CatalogProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PackagingDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PackagingVersionNumber = table.Column<int>(type: "integer", nullable: true),
                    PackagingSnapshotJson = table.Column<string>(type: "jsonb", nullable: true),
                    QuantityText = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    BonusQuantityText = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    UnitCost = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BatchReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    LegacyCounterId = table.Column<long>(type: "bigint", nullable: true),
                    LegacyQuantityRaw = table.Column<string>(type: "text", nullable: true),
                    LegacyUnitRaw = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_lines", x => x.Id);
                    table.CheckConstraint("ck_purchase_lines_quantity_non_empty", "btrim(\"QuantityText\") <> ''");
                    table.ForeignKey(
                        name: "FK_purchase_lines_purchase_documents_PurchaseDocumentId",
                        column: x => x.PurchaseDocumentId,
                        principalTable: "purchase_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "purchase_return_documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastPostingError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    FinancialStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_return_documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_purchase_return_documents_purchase_documents_PurchaseDocume~",
                        column: x => x.PurchaseDocumentId,
                        principalTable: "purchase_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "goods_receipt_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockIdentityId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityText = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    InventoryMovementId = table.Column<Guid>(type: "uuid", nullable: true),
                    PostingError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_goods_receipt_lines", x => x.Id);
                    table.CheckConstraint("ck_goods_receipt_lines_quantity_non_empty", "btrim(\"QuantityText\") <> ''");
                    table.ForeignKey(
                        name: "FK_goods_receipt_lines_goods_receipts_GoodsReceiptId",
                        column: x => x.GoodsReceiptId,
                        principalTable: "goods_receipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_goods_receipt_lines_purchase_lines_PurchaseLineId",
                        column: x => x.PurchaseLineId,
                        principalTable: "purchase_lines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "purchase_return_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseReturnDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalPurchaseLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalReceiptLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockIdentityId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityText = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    OriginalInventoryMovementId = table.Column<Guid>(type: "uuid", nullable: true),
                    InventoryMovementId = table.Column<Guid>(type: "uuid", nullable: true),
                    PostingError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_purchase_return_lines", x => x.Id);
                    table.CheckConstraint("ck_purchase_return_lines_quantity_non_empty", "btrim(\"QuantityText\") <> ''");
                    table.ForeignKey(
                        name: "FK_purchase_return_lines_purchase_lines_OriginalPurchaseLineId",
                        column: x => x.OriginalPurchaseLineId,
                        principalTable: "purchase_lines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_purchase_return_lines_purchase_return_documents_PurchaseRet~",
                        column: x => x.PurchaseReturnDocumentId,
                        principalTable: "purchase_return_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_goods_receipt_lines_GoodsReceiptId_PurchaseLineId",
                table: "goods_receipt_lines",
                columns: new[] { "GoodsReceiptId", "PurchaseLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_goods_receipt_lines_InventoryMovementId",
                table: "goods_receipt_lines",
                column: "InventoryMovementId",
                unique: true,
                filter: "\"InventoryMovementId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_goods_receipt_lines_PurchaseLineId",
                table: "goods_receipt_lines",
                column: "PurchaseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_goods_receipts_IdempotencyKey",
                table: "goods_receipts",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_goods_receipts_PurchaseDocumentId_Status",
                table: "goods_receipts",
                columns: new[] { "PurchaseDocumentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_documents_IdempotencyKey",
                table: "purchase_documents",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_documents_Status_UpdatedAtUtc",
                table: "purchase_documents",
                columns: new[] { "Status", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_documents_SupplierId_StoreLocationId_InvoiceNumber",
                table: "purchase_documents",
                columns: new[] { "SupplierId", "StoreLocationId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_lines_PurchaseDocumentId_LineNumber",
                table: "purchase_lines",
                columns: new[] { "PurchaseDocumentId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_documents_IdempotencyKey",
                table: "purchase_return_documents",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_documents_PurchaseDocumentId_Status",
                table: "purchase_return_documents",
                columns: new[] { "PurchaseDocumentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_lines_InventoryMovementId",
                table: "purchase_return_lines",
                column: "InventoryMovementId",
                unique: true,
                filter: "\"InventoryMovementId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_lines_OriginalPurchaseLineId",
                table: "purchase_return_lines",
                column: "OriginalPurchaseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_return_lines_PurchaseReturnDocumentId_OriginalPurc~",
                table: "purchase_return_lines",
                columns: new[] { "PurchaseReturnDocumentId", "OriginalPurchaseLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_supplier_product_associations_CatalogProductId",
                table: "supplier_product_associations",
                column: "CatalogProductId");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_product_associations_SupplierId_CatalogProductId",
                table: "supplier_product_associations",
                columns: new[] { "SupplierId", "CatalogProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_suppliers_Code",
                table: "suppliers",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_suppliers_LegacySourceSystem_LegacySourceTable_LegacySource~",
                table: "suppliers",
                columns: new[] { "LegacySourceSystem", "LegacySourceTable", "LegacySourceId" },
                unique: true,
                filter: "\"LegacySourceSystem\" IS NOT NULL AND \"LegacySourceTable\" IS NOT NULL AND \"LegacySourceId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_suppliers_NameAr_Id",
                table: "suppliers",
                columns: new[] { "NameAr", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "goods_receipt_lines");

            migrationBuilder.DropTable(
                name: "purchase_return_lines");

            migrationBuilder.DropTable(
                name: "supplier_product_associations");

            migrationBuilder.DropTable(
                name: "goods_receipts");

            migrationBuilder.DropTable(
                name: "purchase_lines");

            migrationBuilder.DropTable(
                name: "purchase_return_documents");

            migrationBuilder.DropTable(
                name: "purchase_documents");

            migrationBuilder.DropTable(
                name: "suppliers");
        }
    }
}
