using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.DuplicateCleanup.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Platform.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class FieldAcceptanceAttestationConfiguration : IEntityTypeConfiguration<FieldAcceptanceAttestation>
{
    public void Configure(EntityTypeBuilder<FieldAcceptanceAttestation> b)
    {
        b.ToTable("field_acceptance_attestations", t => t.HasCheckConstraint("ck_field_acceptance_result", "result IN ('Passed','Failed','Pending')"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.PlatformInstallationId).HasColumnName("platform_installation_id").IsRequired();
        b.Property(x => x.ItemCode).HasColumnName("item_code").HasMaxLength(80).IsRequired();
        b.Property(x => x.Result).HasColumnName("result").HasMaxLength(20).IsRequired();
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(2000);
        b.Property(x => x.AttestedByUserId).HasColumnName("attested_by_user_id").IsRequired();
        b.Property(x => x.AttestedAtUtc).HasColumnName("attested_at_utc").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => new { x.PlatformInstallationId, x.ItemCode }).IsUnique();
        b.HasOne<PlatformInstallation>().WithMany().HasForeignKey(x => x.PlatformInstallationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AttestedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class ProductActiveIngredientConfiguration : IEntityTypeConfiguration<ProductActiveIngredient>
{
    public void Configure(EntityTypeBuilder<ProductActiveIngredient> b)
    {
        b.ToTable("product_active_ingredients");
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        b.Property(x => x.IngredientName).HasColumnName("ingredient_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.IngredientNormalized).HasColumnName("ingredient_normalized").HasMaxLength(200).IsRequired();
        b.Property(x => x.StrengthValue).HasColumnName("strength_value").HasPrecision(20, 6);
        b.Property(x => x.StrengthUnitCode).HasColumnName("strength_unit_code").HasMaxLength(20);
        b.Property(x => x.StrengthText).HasColumnName("strength_text").HasMaxLength(100).IsRequired();
        b.Property(x => x.MatchKey).HasColumnName("match_key").HasMaxLength(300).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => new { x.CatalogProductId, x.MatchKey }).IsUnique();
        b.HasIndex(x => x.MatchKey);
        b.HasOne(x => x.CatalogProduct).WithMany(x => x.ActiveIngredients).HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductLabelPrintQueueItemConfiguration : IEntityTypeConfiguration<ProductLabelPrintQueueItem>
{
    public void Configure(EntityTypeBuilder<ProductLabelPrintQueueItem> b)
    {
        b.ToTable("product_label_print_queue_items", t =>
        {
            t.HasCheckConstraint("ck_label_queue_quantity", "quantity BETWEEN 1 AND 1000");
            t.HasCheckConstraint("ck_label_queue_source", "source IN ('BulkPrice','Purchase','SinglePrice','Manual')");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        b.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        b.Property(x => x.ProductSalePriceId).HasColumnName("product_sale_price_id");
        b.Property(x => x.PriceTextSnapshot).HasColumnName("price_text_snapshot").HasMaxLength(60).IsRequired();
        b.Property(x => x.BarcodeValueSnapshot).HasColumnName("barcode_value_snapshot").HasMaxLength(120);
        b.Property(x => x.BarcodeKind).HasColumnName("barcode_kind").HasMaxLength(40);
        b.Property(x => x.ItemCodeSnapshot).HasColumnName("item_code_snapshot").HasMaxLength(120);
        b.Property(x => x.SupplierCodeSnapshot).HasColumnName("supplier_code_snapshot").HasMaxLength(120);
        b.Property(x => x.SupplierIdSnapshot).HasColumnName("supplier_id_snapshot");
        b.Property(x => x.ExpiryDateSnapshot).HasColumnName("expiry_date_snapshot");
        b.Property(x => x.BatchReferenceSnapshot).HasColumnName("batch_reference_snapshot").HasMaxLength(120);
        b.Property(x => x.Quantity).HasColumnName("quantity").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.Source).HasColumnName("source").HasMaxLength(30).IsRequired();
        b.Property(x => x.SourceReferenceId).HasColumnName("source_reference_id").HasMaxLength(200);
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.PrintedByUserId).HasColumnName("printed_by_user_id");
        b.Property(x => x.PrintedAtUtc).HasColumnName("printed_at_utc");
        b.Property(x => x.CancelledByUserId).HasColumnName("cancelled_by_user_id");
        b.Property(x => x.CancelledAtUtc).HasColumnName("cancelled_at_utc");
        b.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        b.HasIndex(x => new { x.CatalogProductId, x.CreatedAtUtc }).HasDatabaseName("ix_label_queue_product_created");
        b.HasIndex(x => new { x.CatalogProductId, x.ProductSalePriceId, x.Source, x.SourceReferenceId }).IsUnique().HasFilter("status = 'Pending' AND product_sale_price_id IS NOT NULL AND source_reference_id IS NOT NULL");
        b.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductSalePrice>().WithMany().HasForeignKey(x => x.ProductSalePriceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class ProductPriceBulkBatchConfiguration : IEntityTypeConfiguration<ProductPriceBulkBatch>
{
    public void Configure(EntityTypeBuilder<ProductPriceBulkBatch> b)
    {
        b.ToTable("product_price_bulk_batches");
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200).IsRequired();
        b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000).IsRequired();
        b.Property(x => x.ChangedCount).HasColumnName("changed_count").IsRequired();
        b.Property(x => x.UnchangedCount).HasColumnName("unchanged_count").IsRequired();
        b.Property(x => x.ResultJson).HasColumnName("result_json").IsRequired();
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> b)
    {
        b.ToTable("purchase_orders");
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.OrderNumber).HasColumnName("order_number").HasMaxLength(60).IsRequired();
        b.Property(x => x.SupplierId).HasColumnName("supplier_id").IsRequired();
        b.Property(x => x.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(1000);
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(300).IsRequired();
        b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
        b.Property(x => x.CancelledByUserId).HasColumnName("cancelled_by_user_id");
        b.Property(x => x.CancelReason).HasColumnName("cancel_reason").HasMaxLength(1000);
        b.Property(x => x.CloseShortReason).HasColumnName("close_short_reason").HasMaxLength(1000);
        b.Property(x => x.SentAtUtc).HasColumnName("sent_at_utc");
        b.Property(x => x.ClosedAtUtc).HasColumnName("closed_at_utc");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => x.OrderNumber).IsUnique();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        b.HasIndex(x => new { x.SupplierId, x.Status });
        b.HasIndex(x => new { x.SupplierId, x.CreatedAtUtc }).HasDatabaseName("ix_purchase_orders_supplier_created");
        b.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreLocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> b)
    {
        b.ToTable("purchase_order_lines");
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.PurchaseOrderId).HasColumnName("purchase_order_id").IsRequired();
        b.Property(x => x.LineNumber).HasColumnName("line_number").IsRequired();
        b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        b.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        b.Property(x => x.OrderedNumerator).HasColumnName("ordered_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.OrderedDenominator).HasColumnName("ordered_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.ExpectedPublicPrice).HasColumnName("expected_public_price").HasPrecision(20, 4);
        b.Property(x => x.ExpectedDiscountPercent).HasColumnName("expected_discount_percent").HasPrecision(9, 4);
        b.Property(x => x.SupplierProductCode).HasColumnName("supplier_product_code").HasMaxLength(120);
        b.Property(x => x.SourceKind).HasColumnName("source_kind").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.InventoryShortageId).HasColumnName("inventory_shortage_id");
        b.Property(x => x.ProductStoreMinimumStockId).HasColumnName("product_store_minimum_stock_id");
        b.Property(x => x.SourceUnitDefinitionId).HasColumnName("source_unit_definition_id");
        b.Property(x => x.SourceQuantityNumerator).HasColumnName("source_quantity_numerator").HasMaxLength(200);
        b.Property(x => x.SourceQuantityDenominator).HasColumnName("source_quantity_denominator").HasMaxLength(200);
        b.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        b.HasIndex(x => new { x.PurchaseOrderId, x.LineNumber }).IsUnique();
        b.HasIndex(x => x.InventoryShortageId);
        b.HasIndex(x => x.ProductStoreMinimumStockId);
        b.HasIndex(x => x.CatalogProductId);
        b.HasIndex(x => new { x.CatalogProductId, x.UnitDefinitionId }).HasDatabaseName("ix_purchase_order_lines_product_unit");
        b.HasOne(x => x.PurchaseOrder).WithMany(x => x.Lines).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryShortage>().WithMany().HasForeignKey(x => x.InventoryShortageId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductStoreMinimumStock>().WithMany().HasForeignKey(x => x.ProductStoreMinimumStockId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.SourceUnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseOrderAllocationConfiguration : IEntityTypeConfiguration<PurchaseOrderAllocation>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderAllocation> b)
    {
        b.ToTable("purchase_order_allocations");
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.PurchaseOrderLineId).HasColumnName("purchase_order_line_id").IsRequired();
        b.Property(x => x.PurchaseDocumentId).HasColumnName("purchase_document_id").IsRequired();
        b.Property(x => x.PurchaseLineId).HasColumnName("purchase_line_id");
        b.Property(x => x.QuantityNumerator).HasColumnName("quantity_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.QuantityDenominator).HasColumnName("quantity_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.BonusNumerator).HasColumnName("bonus_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.BonusDenominator).HasColumnName("bonus_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => new { x.PurchaseOrderLineId, x.PurchaseDocumentId }).IsUnique();
        b.HasIndex(x => x.PurchaseDocumentId);
        b.HasIndex(x => new { x.PurchaseOrderLineId, x.Status }).HasDatabaseName("ix_purchase_order_allocations_line_status");
        b.HasOne(x => x.PurchaseOrderLine).WithMany(x => x.Allocations).HasForeignKey(x => x.PurchaseOrderLineId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PurchaseDocument>().WithMany().HasForeignKey(x => x.PurchaseDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DuplicateMergeConfiguration : IEntityTypeConfiguration<DuplicateMerge>
{
    public void Configure(EntityTypeBuilder<DuplicateMerge> b)
    {
        b.ToTable("duplicate_merges", t => t.HasCheckConstraint("ck_duplicate_merges_type", "entity_type IN ('Product','Customer','Supplier')"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(20).IsRequired();
        b.Property(x => x.LoserId).HasColumnName("loser_id").IsRequired();
        b.Property(x => x.SurvivorId).HasColumnName("survivor_id").IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200).IsRequired();
        b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000).IsRequired();
        b.Property(x => x.BeforeJson).HasColumnName("before_json").IsRequired();
        b.Property(x => x.RepointCountsJson).HasColumnName("repoint_counts_json").IsRequired();
        b.Property(x => x.ChoicesJson).HasColumnName("choices_json").IsRequired();
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.HasIndex(x => new { x.EntityType, x.LoserId }).IsUnique();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.EntityType, x.SurvivorId });
        b.HasIndex(x => new { x.CreatedAtUtc, x.EntityType }).HasDatabaseName("ix_duplicate_merges_created_type_r16");
        b.HasIndex(x => new { x.CreatedByUserId, x.CreatedAtUtc }).HasDatabaseName("ix_duplicate_merges_actor_created_r16");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
