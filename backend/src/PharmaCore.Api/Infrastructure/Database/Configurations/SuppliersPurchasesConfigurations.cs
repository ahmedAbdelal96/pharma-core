using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> b)
    {
        b.ToTable("suppliers", t => t.HasCheckConstraint("ck_suppliers_code_non_empty", "btrim(\"Code\") <> ''"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(50).IsRequired();
        b.Property(x => x.NameAr).HasMaxLength(200).IsRequired();
        b.Property(x => x.NameEn).HasMaxLength(200);
        b.Property(x => x.Phone).HasMaxLength(80);
        b.Property(x => x.Mobile).HasMaxLength(80);
        b.Property(x => x.Telephone).HasMaxLength(80);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.CompanyCode).HasMaxLength(80);
        b.Property(x => x.Lifecycle).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.MaxPayableLimit).HasPrecision(20, 4);
        b.Property(x => x.Provenance).HasMaxLength(30).IsRequired();
        b.Property(x => x.LegacySourceFingerprint).HasMaxLength(64);
        b.Property(x => x.LegacyActiveRaw).HasMaxLength(50);
        b.Property(x => x.LegacyDeletedRaw).HasMaxLength(50);
        b.Property(x => x.LegacyOriginalCodeRaw).HasMaxLength(120);
        b.Property(x => x.LegacyImportedProfileJson).HasColumnType("jsonb");
        b.Property(x => x.LegacyReviewReason).HasMaxLength(250);
        b.Property(x => x.LegacyImportedProfileJson).HasColumnType("jsonb");
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => new { x.NameAr, x.Id });
        b.HasIndex(x => new { x.LegacySourceSystem, x.LegacySourceTable, x.LegacySourceId }).IsUnique().HasFilter("\"LegacySourceSystem\" IS NOT NULL AND \"LegacySourceTable\" IS NOT NULL AND \"LegacySourceId\" IS NOT NULL");
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class SupplierProductAssociationConfiguration : IEntityTypeConfiguration<SupplierProductAssociation>
{
    public void Configure(EntityTypeBuilder<SupplierProductAssociation> b)
    {
        b.ToTable("supplier_product_associations");
        b.HasKey(x => x.Id);
        b.Property(x => x.SupplierProductCode).HasMaxLength(120);
        b.Property(x => x.LastBuyPrice).HasPrecision(20, 6);
        b.Property(x => x.LastPublicPrice).HasPrecision(20, 4);
        b.Property(x => x.LastDiscountPercent).HasPrecision(9, 4);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.Provenance).HasMaxLength(30).IsRequired();
        b.Property(x => x.LegacySourceSystem).HasMaxLength(120);
        b.Property(x => x.LegacySourceTable).HasMaxLength(120);
        b.Property(x => x.LegacySourceId).HasMaxLength(240);
        b.Property(x => x.LegacySourceFingerprint).HasMaxLength(64);
        b.Property(x => x.LegacyBuyPriceRaw).HasMaxLength(120);
        b.Property(x => x.LegacyTaxPriceRaw).HasMaxLength(120);
        b.Property(x => x.LegacySellPriceRaw).HasMaxLength(120);
        b.Property(x => x.LegacyDiscount1Raw).HasMaxLength(120);
        b.Property(x => x.LegacyDiscount2Raw).HasMaxLength(120);
        b.Property(x => x.LegacyDiscount3Raw).HasMaxLength(120);
        b.Property(x => x.LegacyReviewReason).HasMaxLength(250);
        b.HasOne(x => x.Supplier).WithMany(x => x.ProductAssociations).HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SupplierId, x.CatalogProductId }).IsUnique();
        b.HasIndex(x => new { x.LegacySourceSystem, x.LegacySourceTable, x.LegacySourceId }).IsUnique().HasFilter("\"LegacySourceSystem\" IS NOT NULL AND \"LegacySourceTable\" IS NOT NULL AND \"LegacySourceId\" IS NOT NULL");
        b.HasIndex(x => x.CatalogProductId);
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class PurchaseDocumentConfiguration : IEntityTypeConfiguration<PurchaseDocument>
{
    public void Configure(EntityTypeBuilder<PurchaseDocument> b)
    {
        b.ToTable("purchase_documents", t => t.HasCheckConstraint("ck_purchase_documents_totals_non_negative", "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"ChargesTotal\" >= 0 AND \"GrandTotal\" >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.InvoiceNumber).HasMaxLength(120).IsRequired();
        b.Property(x => x.SupplierInvoiceNumber).HasMaxLength(120);
        b.Property(x => x.PaymentMode).HasMaxLength(20).HasDefaultValue("Credit").IsRequired();
        b.Property(x => x.PaidAmount).HasPrecision(20, 4).HasDefaultValue(0m).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Subtotal).HasPrecision(20, 6);
        b.Property(x => x.DiscountTotal).HasPrecision(20, 6);
        b.Property(x => x.ChargesTotal).HasPrecision(20, 6);
        b.Property(x => x.GrandTotal).HasPrecision(20, 6);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.IdempotencyKey).HasMaxLength(500).IsRequired();
        b.HasOne(x => x.Supplier).WithMany(x => x.PurchaseDocuments).HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SupplierId, x.StoreLocationId, x.InvoiceNumber }).IsUnique();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.Status, x.UpdatedAtUtc });
        b.HasIndex(x => new { x.Status, x.InvoiceDate }).HasDatabaseName("ix_purchase_documents_status_invoice_date");
        b.HasIndex(x => new { x.SupplierId, x.InvoiceDate }).HasDatabaseName("ix_purchase_documents_supplier_invoice_date");
        b.HasIndex(x => new { x.StoreLocationId, x.InvoiceDate }).HasDatabaseName("ix_purchase_documents_store_invoice_date");
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class PurchaseLineConfiguration : IEntityTypeConfiguration<PurchaseLine>
{
    public void Configure(EntityTypeBuilder<PurchaseLine> b)
    {
        b.ToTable("purchase_lines", t => t.HasCheckConstraint("ck_purchase_lines_quantity_non_empty", "btrim(\"QuantityText\") <> ''"));
        b.HasKey(x => x.Id);
        b.Property(x => x.QuantityText).HasMaxLength(120).IsRequired();
        b.Property(x => x.BonusQuantityText).HasMaxLength(120);
        b.Property(x => x.PackagingSnapshotJson).HasColumnType("jsonb");
        b.Property(x => x.PublicPrice).HasPrecision(20, 4);
        b.Property(x => x.DiscountPercent).HasPrecision(9, 4);
        b.Property(x => x.UnitCost).HasPrecision(20, 6);
        b.Property(x => x.LineTotal).HasPrecision(20, 6);
        b.Property(x => x.BatchReference).HasMaxLength(120);
        b.HasOne(x => x.PurchaseDocument).WithMany(x => x.Lines).HasForeignKey(x => x.PurchaseDocumentId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.PurchaseDocumentId, x.LineNumber }).IsUnique();
        b.HasIndex(x => new { x.CatalogProductId, x.UnitDefinitionId }).HasDatabaseName("ix_purchase_lines_product_unit");
    }
}

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> b)
    {
        b.ToTable("goods_receipts");
        b.HasKey(x => x.Id);
        b.Property(x => x.IdempotencyKey).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.FinancialStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.PaymentAmountText).HasMaxLength(120);
        b.Property(x => x.LastPostingError).HasMaxLength(2000);
        b.HasOne(x => x.PurchaseDocument).WithMany(x => x.Receipts).HasForeignKey(x => x.PurchaseDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FinancialAccount>().WithMany().HasForeignKey(x => x.CashDrawerAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.PurchaseDocumentId, x.Status });
        b.HasIndex(x => new { x.Status, x.PostedAtUtc }).HasDatabaseName("ix_goods_receipts_status_posted");
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> b)
    {
        b.ToTable("goods_receipt_lines", t => t.HasCheckConstraint("ck_goods_receipt_lines_quantity_non_empty", "btrim(\"QuantityText\") <> ''"));
        b.HasKey(x => x.Id);
        b.Property(x => x.QuantityText).HasMaxLength(120).IsRequired();
        b.Property(x => x.BonusQuantityText).HasMaxLength(120);
        b.Property(x => x.CostSourceAmount).HasPrecision(20, 4);
        b.Property(x => x.CostStatus).HasMaxLength(20).HasDefaultValue("Unknown").IsRequired();
        b.Property(x => x.CostAmount).HasPrecision(20, 4);
        b.Property(x => x.PostingError).HasMaxLength(2000);
        b.HasOne(x => x.GoodsReceipt).WithMany(x => x.Lines).HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.PurchaseLine).WithMany(x => x.ReceiptLines).HasForeignKey(x => x.PurchaseLineId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.GoodsReceiptId, x.PurchaseLineId }).IsUnique();
        b.HasIndex(x => x.PurchaseLineId).HasDatabaseName("ix_goods_receipt_lines_purchase_line");
        b.HasIndex(x => x.InventoryMovementId).IsUnique().HasFilter("\"InventoryMovementId\" IS NOT NULL");
    }
}

public sealed class PurchaseReturnDocumentConfiguration : IEntityTypeConfiguration<PurchaseReturnDocument>
{
    public void Configure(EntityTypeBuilder<PurchaseReturnDocument> b)
    {
        b.ToTable("purchase_return_documents");
        b.HasKey(x => x.Id);
        b.Property(x => x.IdempotencyKey).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.FinancialStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.LastPostingError).HasMaxLength(2000);
        b.HasOne(x => x.PurchaseDocument).WithMany(x => x.Returns).HasForeignKey(x => x.PurchaseDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.PurchaseDocumentId, x.Status });
        b.HasIndex(x => new { x.SupplierId, x.PostedAtUtc }).HasDatabaseName("ix_purchase_returns_supplier_posted");
        b.HasIndex(x => new { x.Status, x.FinancialStatus }).HasDatabaseName("ix_purchase_returns_status_financial");
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class PurchaseReturnLineConfiguration : IEntityTypeConfiguration<PurchaseReturnLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReturnLine> b)
    {
        b.ToTable("purchase_return_lines", t => t.HasCheckConstraint("ck_purchase_return_lines_quantity_non_empty", "btrim(\"QuantityText\") <> ''"));
        b.HasKey(x => x.Id);
        b.Property(x => x.QuantityText).HasMaxLength(120).IsRequired();
        b.Property(x => x.PostingError).HasMaxLength(2000);
        b.HasOne(x => x.PurchaseReturnDocument).WithMany(x => x.Lines).HasForeignKey(x => x.PurchaseReturnDocumentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.OriginalPurchaseLine).WithMany(x => x.ReturnLines).HasForeignKey(x => x.OriginalPurchaseLineId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.PurchaseReturnDocumentId, x.OriginalPurchaseLineId }).IsUnique();
        b.HasIndex(x => x.OriginalPurchaseLineId).HasDatabaseName("ix_purchase_return_lines_original_line");
        b.HasIndex(x => x.InventoryMovementId).IsUnique().HasFilter("\"InventoryMovementId\" IS NOT NULL");
    }
}

public sealed class LegacyPurchaseEvidenceConfiguration : IEntityTypeConfiguration<LegacyPurchaseEvidence>
{
    public void Configure(EntityTypeBuilder<LegacyPurchaseEvidence> b)
    {
        b.ToTable("legacy_purchase_evidence");
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceLineageId).HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceTable).HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceRecordId).HasMaxLength(240).IsRequired();
        b.Property(x => x.SourceFingerprint).HasMaxLength(64).IsRequired();
        b.Property(x => x.DocumentKind).HasMaxLength(30).IsRequired();
        b.Property(x => x.HistoricalStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.DocumentNumber).HasMaxLength(200);
        b.Property(x => x.RawHeaderJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.MappingReviewJson).HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => new { x.SourceLineageId, x.SourceTable, x.SourceRecordId }).IsUnique();
        b.HasIndex(x => new { x.DocumentDate, x.DocumentKind });
        b.HasIndex(x => x.SupplierId);
        b.HasIndex(x => x.StoreLocationId);
        b.HasMany(x => x.Lines).WithOne(x => x.Document).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacyPurchaseLineEvidenceConfiguration : IEntityTypeConfiguration<LegacyPurchaseLineEvidence>
{
    public void Configure(EntityTypeBuilder<LegacyPurchaseLineEvidence> b)
    {
        b.ToTable("legacy_purchase_line_evidence");
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceRecordId).HasMaxLength(240).IsRequired();
        b.Property(x => x.SourceFingerprint).HasMaxLength(64).IsRequired();
        b.Property(x => x.UnitStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.RawLineJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.MappingReviewJson).HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => new { x.DocumentId, x.SourceRecordId }).IsUnique();
        b.HasIndex(x => x.CatalogProductId);
    }
}

public sealed class LegacySalesEvidenceConfiguration : IEntityTypeConfiguration<LegacySalesEvidence>
{
    public void Configure(EntityTypeBuilder<LegacySalesEvidence> b)
    {
        b.ToTable("legacy_sales_evidence");
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceLineageId).HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceTable).HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceRecordId).HasMaxLength(240).IsRequired();
        b.Property(x => x.SourceFingerprint).HasMaxLength(64).IsRequired();
        b.Property(x => x.DocumentKind).HasMaxLength(30).IsRequired();
        b.Property(x => x.HistoricalStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceDocumentNumber).HasMaxLength(200);
        b.Property(x => x.CustomerAttribution).HasMaxLength(40).IsRequired();
        b.Property(x => x.RawHeaderJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.MappingReviewJson).HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => new { x.SourceLineageId, x.SourceTable, x.SourceRecordId }).IsUnique();
        b.HasIndex(x => new { x.SourceDocumentDate, x.DocumentKind });
        b.HasIndex(x => x.CustomerId);
        b.HasIndex(x => x.StoreLocationId);
        b.HasMany(x => x.Lines).WithOne(x => x.Document).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LegacySalesLineEvidenceConfiguration : IEntityTypeConfiguration<LegacySalesLineEvidence>
{
    public void Configure(EntityTypeBuilder<LegacySalesLineEvidence> b)
    {
        b.ToTable("legacy_sales_line_evidence");
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceTable).HasMaxLength(120).IsRequired();
        b.Property(x => x.SourceRecordId).HasMaxLength(240).IsRequired();
        b.Property(x => x.SourceFingerprint).HasMaxLength(64).IsRequired();
        b.Property(x => x.UnitStatus).HasMaxLength(50).IsRequired();
        b.Property(x => x.RawLineJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.MappingReviewJson).HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => new { x.DocumentId, x.SourceTable, x.SourceRecordId }).IsUnique();
        b.HasIndex(x => x.CatalogProductId);
        b.HasIndex(x => new { x.OriginalSalesSourceId, x.OriginalDetailsSourceId });
    }
}
