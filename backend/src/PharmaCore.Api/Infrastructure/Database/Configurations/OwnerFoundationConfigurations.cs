using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class CustomerCreditEntryConfiguration : IEntityTypeConfiguration<CustomerCreditEntry>
{
    public void Configure(EntityTypeBuilder<CustomerCreditEntry> b)
    {
        b.ToTable("customer_credit_entries", t => t.HasCheckConstraint("ck_customer_credit_entries_amounts", "original_amount > 0 AND remaining_amount >= 0 AND remaining_amount <= original_amount"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id").IsRequired();
        b.Property(x => x.OriginalAmount).HasColumnName("original_amount").HasPrecision(20, 4).IsRequired();
        b.Property(x => x.RemainingAmount).HasColumnName("remaining_amount").HasPrecision(20, 4).IsRequired();
        b.Property(x => x.OriginalAmountText).HasColumnName("original_amount_text").HasMaxLength(40).IsRequired();
        b.Property(x => x.RemainingAmountText).HasColumnName("remaining_amount_text").HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceModule).HasColumnName("source_module").HasMaxLength(80).IsRequired();
        b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(200).IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        b.Property(x => x.AccountMovementId).HasColumnName("account_movement_id");
        b.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.CustomerId, x.RemainingAmount, x.CreatedAtUtc });
        b.HasIndex(x => new { x.CustomerId, x.CreatedAtUtc }).HasDatabaseName("ix_customer_credit_entries_customer_created");
        b.HasIndex(x => x.AccountMovementId).HasDatabaseName("ix_customer_credit_entries_movement");
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AccountMovement>().WithMany().HasForeignKey(x => x.AccountMovementId).OnDelete(DeleteBehavior.Restrict);
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class CustomerCreditConsumptionConfiguration : IEntityTypeConfiguration<CustomerCreditConsumption>
{
    public void Configure(EntityTypeBuilder<CustomerCreditConsumption> b)
    {
        b.ToTable("customer_credit_consumptions", t => t.HasCheckConstraint("ck_customer_credit_consumptions_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.CustomerCreditEntryId).HasColumnName("customer_credit_entry_id").IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4).IsRequired();
        b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceModule).HasColumnName("source_module").HasMaxLength(80).IsRequired();
        b.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(200).IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        b.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.SourceModule, x.SourceDocumentId });
        b.HasIndex(x => new { x.CustomerCreditEntryId, x.CreatedAtUtc }).HasDatabaseName("ix_customer_credit_consumptions_entry_created");
        b.HasOne(x => x.CustomerCreditEntry).WithMany().HasForeignKey(x => x.CustomerCreditEntryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SaleLineStockAllocationConfiguration : IEntityTypeConfiguration<SaleLineStockAllocation>
{
    public void Configure(EntityTypeBuilder<SaleLineStockAllocation> b)
    {
        b.ToTable("sale_line_stock_allocations");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.SaleLineId).HasColumnName("sale_line_id").IsRequired();
        b.Property(x => x.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        b.Property(x => x.InventoryMovementId).HasColumnName("inventory_movement_id");
        b.Property(x => x.QuantityText).HasColumnName("quantity_text").HasMaxLength(120).IsRequired();
        b.Property(x => x.ExactQuantityNumerator).HasColumnName("exact_quantity_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.ExactQuantityDenominator).HasColumnName("exact_quantity_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.ExpiryDateText).HasColumnName("expiry_date_text").HasMaxLength(20);
        b.Property(x => x.BatchReference).HasColumnName("batch_reference").HasMaxLength(120);
        b.Property(x => x.CostAmount).HasColumnName("cost_amount").HasPrecision(20, 4);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => new { x.SaleLineId, x.StockIdentityId }).IsUnique();
        b.HasIndex(x => x.InventoryMovementId).IsUnique().HasFilter("inventory_movement_id IS NOT NULL");
        b.HasOne(x => x.SaleLine).WithMany(x => x.StockAllocations).HasForeignKey(x => x.SaleLineId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.InventoryMovementId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class HeldSaleConfiguration : IEntityTypeConfiguration<HeldSale>
{
    public void Configure(EntityTypeBuilder<HeldSale> b)
    {
        b.ToTable("held_sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(HeldSaleStatus.Held).IsRequired();
        b.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(40).HasDefaultValue("CashDrawer").IsRequired();
        b.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        b.Property(x => x.InvoiceDiscountKind).HasColumnName("invoice_discount_kind").HasMaxLength(20);
        b.Property(x => x.InvoiceDiscountValueText).HasColumnName("invoice_discount_value_text").HasMaxLength(40);
        b.Property(x => x.InvoiceDiscountReason).HasColumnName("invoice_discount_reason").HasMaxLength(500);
        b.Property(x => x.AdditionalChargesJson).HasColumnName("additional_charges_json").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
        b.Property(x => x.PaymentAllocationsJson).HasColumnName("payment_allocations_json").HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.UpdatedByUserId).HasColumnName("updated_by_user_id").IsRequired();
        b.Property(x => x.CompletedSaleDocumentId).HasColumnName("completed_sale_document_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
        b.Property(x => x.CancelledAtUtc).HasColumnName("cancelled_at_utc");
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.Status, x.UpdatedAtUtc });
        b.HasIndex(x => new { x.Status, x.CreatedAtUtc }).HasDatabaseName("ix_held_sales_status_created");
        b.HasIndex(x => new { x.CustomerId, x.Status }); b.HasIndex(x => new { x.CreatedByUserId, x.Status, x.CreatedAtUtc }).HasDatabaseName("ix_held_sales_creator_status_created");
        b.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreLocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SaleDocument>().WithMany().HasForeignKey(x => x.CompletedSaleDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class HeldSaleLineConfiguration : IEntityTypeConfiguration<HeldSaleLine>
{
    public void Configure(EntityTypeBuilder<HeldSaleLine> b)
    {
        b.ToTable("held_sale_lines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.HeldSaleId).HasColumnName("held_sale_id").IsRequired();
        b.Property(x => x.LineNumber).HasColumnName("line_number").IsRequired();
        b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        b.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        b.Property(x => x.StockIdentityId).HasColumnName("stock_identity_id");
        b.Property(x => x.PriceId).HasColumnName("price_id");
        b.Property(x => x.ProductNameArSnapshot).HasColumnName("product_name_ar_snapshot").HasMaxLength(200).IsRequired();
        b.Property(x => x.UnitNameArSnapshot).HasColumnName("unit_name_ar_snapshot").HasMaxLength(120).IsRequired();
        b.Property(x => x.QuantityText).HasColumnName("quantity_text").HasMaxLength(120).IsRequired();
        b.Property(x => x.UnitPriceText).HasColumnName("unit_price_text").HasMaxLength(40);
        b.Property(x => x.DiscountKind).HasColumnName("discount_kind").HasMaxLength(20);
        b.Property(x => x.DiscountValueText).HasColumnName("discount_value_text").HasMaxLength(40);
        b.Property(x => x.DiscountReason).HasColumnName("discount_reason").HasMaxLength(500);
        b.Property(x => x.PriceOverrideReason).HasColumnName("price_override_reason").HasMaxLength(500);
        b.HasIndex(x => new { x.HeldSaleId, x.LineNumber }).IsUnique();
        b.HasOne(x => x.HeldSale).WithMany(x => x.Lines).HasForeignKey(x => x.HeldSaleId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockCountItemConfiguration : IEntityTypeConfiguration<StockCountItem>
{
    public void Configure(EntityTypeBuilder<StockCountItem> b)
    {
        b.ToTable("stock_count_items");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.StockCountSessionId).HasColumnName("stock_count_session_id").IsRequired();
        b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(StockCountItemStatus.Posted).IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpectedFingerprint).HasColumnName("expected_fingerprint").HasMaxLength(128).IsRequired();
        b.Property(x => x.BeforeExactNumerator).HasColumnName("before_exact_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.BeforeExactDenominator).HasColumnName("before_exact_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.AfterExactNumerator).HasColumnName("after_exact_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.AfterExactDenominator).HasColumnName("after_exact_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.PackagingSnapshotJson).HasColumnName("packaging_snapshot_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CountedByUserId).HasColumnName("counted_by_user_id").IsRequired();
        b.Property(x => x.CountedAtUtc).HasColumnName("counted_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.StockCountSessionId, x.CatalogProductId, x.CountedAtUtc });
        b.HasIndex(x => new { x.CatalogProductId, x.CountedAtUtc }).HasDatabaseName("ix_stock_count_items_product_counted");
        b.HasOne(x => x.StockCountSession).WithMany(x => x.Items).HasForeignKey(x => x.StockCountSessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockCountItemLineConfiguration : IEntityTypeConfiguration<StockCountItemLine>
{
    public void Configure(EntityTypeBuilder<StockCountItemLine> b)
    {
        b.ToTable("stock_count_item_lines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.StockCountItemId).HasColumnName("stock_count_item_id").IsRequired();
        b.Property(x => x.SourceStockIdentityId).HasColumnName("source_stock_identity_id");
        b.Property(x => x.TargetStockIdentityId).HasColumnName("target_stock_identity_id");
        b.Property(x => x.BeforeExpiryDate).HasColumnName("before_expiry_date");
        b.Property(x => x.AfterExpiryDate).HasColumnName("after_expiry_date");
        b.Property(x => x.BatchReference).HasColumnName("batch_reference").HasMaxLength(120);
        b.Property(x => x.BeforeExactNumerator).HasColumnName("before_exact_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.BeforeExactDenominator).HasColumnName("before_exact_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.AfterExactNumerator).HasColumnName("after_exact_numerator").HasMaxLength(200).IsRequired();
        b.Property(x => x.AfterExactDenominator).HasColumnName("after_exact_denominator").HasMaxLength(200).IsRequired();
        b.Property(x => x.ComponentsJson).HasColumnName("components_json").HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => x.StockCountItemId);
        b.HasOne(x => x.StockCountItem).WithMany(x => x.Lines).HasForeignKey(x => x.StockCountItemId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.SourceStockIdentityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.TargetStockIdentityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockCountScopeProductConfiguration : IEntityTypeConfiguration<StockCountScopeProduct>
{
    public void Configure(EntityTypeBuilder<StockCountScopeProduct> b)
    {
        b.ToTable("stock_count_scope_products");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.StockCountSessionId).HasColumnName("stock_count_session_id").IsRequired();
        b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.HasIndex(x => new { x.StockCountSessionId, x.CatalogProductId }).IsUnique();
        b.HasOne(x => x.StockCountSession).WithMany(x => x.ScopeProducts).HasForeignKey(x => x.StockCountSessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
