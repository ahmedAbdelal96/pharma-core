using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class SaleDocumentConfiguration : IEntityTypeConfiguration<SaleDocument>
{
    public void Configure(EntityTypeBuilder<SaleDocument> b)
    {
        b.ToTable("sale_documents", t => { t.HasCheckConstraint("ck_sale_documents_total_non_negative", "total >= 0"); t.HasCheckConstraint("ck_sale_documents_idempotency_non_empty", "btrim(idempotency_key) <> ''"); });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.DocumentNumber).HasColumnName("document_number").IsRequired(); b.Property(x => x.StoreLocationId).HasColumnName("store_location_id").IsRequired(); b.Property(x => x.CustomerId).HasColumnName("customer_id"); b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired(); b.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired(); b.Property(x => x.Total).HasColumnName("total").HasPrecision(20, 4).IsRequired(); b.Property(x => x.TotalText).HasColumnName("total_text").HasMaxLength(40).IsRequired(); b.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(20,4).IsRequired(); b.Property(x => x.SubtotalText).HasColumnName("subtotal_text").HasMaxLength(40).IsRequired(); b.Property(x => x.LineDiscountTotal).HasColumnName("line_discount_total").HasPrecision(20,4).IsRequired(); b.Property(x => x.LineDiscountTotalText).HasColumnName("line_discount_total_text").HasMaxLength(40).IsRequired(); b.Property(x => x.InvoiceDiscountAmount).HasColumnName("invoice_discount_amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.InvoiceDiscountAmountText).HasColumnName("invoice_discount_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.InvoiceDiscountReason).HasColumnName("invoice_discount_reason").HasMaxLength(500); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired(); b.Property(x => x.ActorUserId).HasColumnName("actor_user_id"); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.Property(x => x.PostedAtUtc).HasColumnName("posted_at_utc"); b.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500); b.Property(x => x.CashReceivedText).HasColumnName("cash_received_text").HasMaxLength(40); b.Property(x => x.CashChangeText).HasColumnName("cash_change_text").HasMaxLength(40).IsRequired(); b.Property(x => x.ReceiptSnapshotJson).HasColumnName("receipt_snapshot_json").HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => x.DocumentNumber).IsUnique(); b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => new { x.StoreLocationId, x.CreatedAtUtc, x.Id }); b.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreLocationId).OnDelete(DeleteBehavior.Restrict); b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict); b.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class SaleLineConfiguration : IEntityTypeConfiguration<SaleLine>
{
    public void Configure(EntityTypeBuilder<SaleLine> b)
    {
        b.ToTable("sale_lines"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.SaleDocumentId).HasColumnName("sale_document_id").IsRequired(); b.Property(x => x.LineNumber).HasColumnName("line_number").IsRequired(); b.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired(); b.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired(); b.Property(x => x.StockIdentityId).HasColumnName("stock_identity_id").IsRequired(); b.Property(x => x.PriceId).HasColumnName("price_id").IsRequired(); b.Property(x => x.ProductNameArSnapshot).HasColumnName("product_name_ar_snapshot").HasMaxLength(200).IsRequired(); b.Property(x => x.UnitNameArSnapshot).HasColumnName("unit_name_ar_snapshot").HasMaxLength(120).IsRequired(); b.Property(x => x.QuantityText).HasColumnName("quantity_text").HasMaxLength(120).IsRequired(); b.Property(x => x.ExactQuantityNumerator).HasColumnName("exact_quantity_numerator").HasMaxLength(200).IsRequired(); b.Property(x => x.ExactQuantityDenominator).HasColumnName("exact_quantity_denominator").HasMaxLength(200).IsRequired(); b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(20, 4).IsRequired(); b.Property(x => x.UnitPriceText).HasColumnName("unit_price_text").HasMaxLength(40).IsRequired(); b.Property(x => x.OriginalUnitPrice).HasColumnName("original_unit_price").HasPrecision(20,4).IsRequired(); b.Property(x => x.OriginalUnitPriceText).HasColumnName("original_unit_price_text").HasMaxLength(40).IsRequired(); b.Property(x => x.GrossAmount).HasColumnName("gross_amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.GrossAmountText).HasColumnName("gross_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.LineDiscountAmount).HasColumnName("line_discount_amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.LineDiscountAmountText).HasColumnName("line_discount_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.AllocatedInvoiceDiscountAmount).HasColumnName("allocated_invoice_discount_amount").HasPrecision(20,4).IsRequired(); b.Property(x => x.AllocatedInvoiceDiscountAmountText).HasColumnName("allocated_invoice_discount_amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.DiscountReason).HasColumnName("discount_reason").HasMaxLength(500); b.Property(x => x.PriceOverrideReason).HasColumnName("price_override_reason").HasMaxLength(500); b.Property(x => x.IsPriceOverride).HasColumnName("is_price_override").IsRequired(); b.Property(x => x.LineTotal).HasColumnName("line_total").HasPrecision(20, 4).IsRequired(); b.Property(x => x.LineTotalText).HasColumnName("line_total_text").HasMaxLength(40).IsRequired(); b.Property(x => x.PackagingDefinitionId).HasColumnName("packaging_definition_id").IsRequired(); b.Property(x => x.PackagingVersionNumber).HasColumnName("packaging_version_number").IsRequired(); b.Property(x => x.InventoryMovementId).HasColumnName("inventory_movement_id"); b.Property(x => x.CostStatus).HasColumnName("cost_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(PharmaCore.Api.Modules.Inventory.Entities.InventoryCostStatus.Unknown).IsRequired(); b.Property(x => x.CostAmount).HasColumnName("cost_amount").HasPrecision(20, 4); b.HasIndex(x => new { x.SaleDocumentId, x.LineNumber }).IsUnique(); b.HasIndex(x => x.InventoryMovementId).IsUnique().HasFilter("inventory_movement_id IS NOT NULL"); b.HasOne(x => x.SaleDocument).WithMany(x => x.Lines).HasForeignKey(x => x.SaleDocumentId).OnDelete(DeleteBehavior.Cascade); b.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict); b.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict); b.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalePaymentAllocationConfiguration : IEntityTypeConfiguration<SalePaymentAllocation>
{
    public void Configure(EntityTypeBuilder<SalePaymentAllocation> b)
    {
        b.ToTable("sale_payment_allocations"); b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.SaleDocumentId).HasColumnName("sale_document_id").IsRequired();
        b.Property(x => x.AllocationIndex).HasColumnName("allocation_index").HasDefaultValue(0).IsRequired();
        b.Property(x => x.Method).HasColumnName("method").HasMaxLength(20).IsRequired(); b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4).IsRequired(); b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired(); b.Property(x => x.AccountId).HasColumnName("account_id"); b.Property(x => x.OperatorReference).HasColumnName("operator_reference").HasMaxLength(200);
        b.Property(x => x.FeeAmount).HasColumnName("fee_amount").HasPrecision(20,4).HasDefaultValue(0m).IsRequired(); b.Property(x => x.FeeAmountText).HasColumnName("fee_amount_text").HasMaxLength(40).HasDefaultValue("0").IsRequired(); b.Property(x => x.CustomerFeeAmount).HasColumnName("customer_fee_amount").HasPrecision(20,4).HasDefaultValue(0m).IsRequired(); b.Property(x => x.CustomerFeeAmountText).HasColumnName("customer_fee_amount_text").HasMaxLength(40).HasDefaultValue("0").IsRequired(); b.Property(x => x.PharmacyFeeAmount).HasColumnName("pharmacy_fee_amount").HasPrecision(20,4).HasDefaultValue(0m).IsRequired(); b.Property(x => x.PharmacyFeeAmountText).HasColumnName("pharmacy_fee_amount_text").HasMaxLength(40).HasDefaultValue("0").IsRequired(); b.Property(x => x.FeePolicySnapshot).HasColumnName("fee_policy_snapshot").HasMaxLength(60).HasDefaultValue("None").IsRequired(); b.Property(x => x.FeeOverrideReason).HasColumnName("fee_override_reason").HasMaxLength(500);
        b.HasIndex(x => new { x.SaleDocumentId, x.AllocationIndex }).IsUnique(); b.HasOne(x => x.SaleDocument).WithMany(x => x.Payments).HasForeignKey(x => x.SaleDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SaleReturnConfiguration : IEntityTypeConfiguration<SaleReturn>
{
    public void Configure(EntityTypeBuilder<SaleReturn> b) { b.ToTable("sale_returns"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.DocumentNumber).HasColumnName("document_number").IsRequired(); b.Property(x => x.OriginalSaleId).HasColumnName("original_sale_id").IsRequired(); b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired(); b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired(); b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired(); b.Property(x => x.ActorUserId).HasColumnName("actor_user_id"); b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired(); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.HasIndex(x => x.DocumentNumber).IsUnique(); b.HasIndex(x => x.IdempotencyKey).IsUnique(); b.HasIndex(x => x.OriginalSaleId); b.HasOne<SaleDocument>().WithMany().HasForeignKey(x => x.OriginalSaleId).OnDelete(DeleteBehavior.Restrict); }
}

public sealed class SaleReturnLineConfiguration : IEntityTypeConfiguration<SaleReturnLine>
{
    public void Configure(EntityTypeBuilder<SaleReturnLine> b) { b.ToTable("sale_return_lines"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.SaleReturnId).HasColumnName("sale_return_id").IsRequired(); b.Property(x => x.OriginalSaleLineId).HasColumnName("original_sale_line_id").IsRequired(); b.Property(x => x.QuantityText).HasColumnName("quantity_text").HasMaxLength(120).IsRequired(); b.Property(x => x.ExactQuantityNumerator).HasColumnName("exact_quantity_numerator").HasMaxLength(200).IsRequired(); b.Property(x => x.ExactQuantityDenominator).HasColumnName("exact_quantity_denominator").HasMaxLength(200).IsRequired(); b.Property(x => x.Disposition).HasColumnName("disposition").HasConversion<string>().HasMaxLength(20).IsRequired(); b.Property(x => x.InventoryMovementId).HasColumnName("inventory_movement_id"); b.Property(x => x.RefundAmountText).HasColumnName("refund_amount_text").HasMaxLength(40); b.Property(x => x.NoRefund).HasColumnName("no_refund").IsRequired(); b.Property(x => x.FinancialMovementId).HasColumnName("financial_movement_id"); b.HasIndex(x => x.InventoryMovementId).IsUnique().HasFilter("inventory_movement_id IS NOT NULL"); b.HasIndex(x => x.FinancialMovementId).IsUnique().HasFilter("financial_movement_id IS NOT NULL"); b.HasOne(x => x.SaleReturn).WithMany(x => x.Lines).HasForeignKey(x => x.SaleReturnId).OnDelete(DeleteBehavior.Cascade); b.HasOne<SaleLine>().WithMany().HasForeignKey(x => x.OriginalSaleLineId).OnDelete(DeleteBehavior.Restrict); }
}

public sealed class SalePrintAttemptConfiguration : IEntityTypeConfiguration<SalePrintAttempt>
{
    public void Configure(EntityTypeBuilder<SalePrintAttempt> b) { b.ToTable("sale_print_attempts"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id"); b.Property(x => x.SaleDocumentId).HasColumnName("sale_document_id").IsRequired(); b.Property(x => x.Outcome).HasColumnName("outcome").HasMaxLength(40).IsRequired(); b.Property(x => x.ClientReference).HasColumnName("client_reference").HasMaxLength(200); b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired(); b.HasIndex(x => new { x.SaleDocumentId, x.CreatedAtUtc }); b.HasOne<SaleDocument>().WithMany().HasForeignKey(x => x.SaleDocumentId).OnDelete(DeleteBehavior.Cascade); }
}

public sealed class SaleCheckoutAttemptConfiguration : IEntityTypeConfiguration<SaleCheckoutAttempt>
{
    public void Configure(EntityTypeBuilder<SaleCheckoutAttempt> b)
    {
        b.ToTable("sale_checkout_attempts", t => t.HasCheckConstraint("ck_sale_checkout_attempts_key_non_empty", "btrim(idempotency_key) <> ''"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        b.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128).IsRequired();
        b.Property(x => x.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        b.Property(x => x.ActorUserId).HasColumnName("actor_user_id").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.SaleDocumentId).HasColumnName("sale_document_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        b.Property(x => x.LastObservedAtUtc).HasColumnName("last_observed_at_utc").IsRequired();
        b.Property(x => x.ResolvedAtUtc).HasColumnName("resolved_at_utc");
        b.Property(x => x.ResolutionReason).HasColumnName("resolution_reason").HasMaxLength(500);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.StoreLocationId, x.ActorUserId, x.Status, x.CreatedAtUtc });
        b.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreLocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SaleDocument>().WithMany().HasForeignKey(x => x.SaleDocumentId).OnDelete(DeleteBehavior.SetNull);
    }
}
