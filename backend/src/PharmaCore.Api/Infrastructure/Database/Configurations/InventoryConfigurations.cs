using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class StoreLocationConfiguration : IEntityTypeConfiguration<StoreLocation>
{
    public void Configure(EntityTypeBuilder<StoreLocation> builder)
    {
        builder.ToTable("store_locations", table =>
        {
            table.HasCheckConstraint("ck_store_locations_name_ar_non_empty", "btrim(name_ar) <> ''");
            table.HasCheckConstraint("ck_store_locations_lifecycle_valid", "lifecycle IN ('Draft', 'Active', 'Inactive', 'Unknown')");
            table.HasCheckConstraint("ck_store_locations_primary_requires_active", "is_primary = FALSE OR lifecycle = 'Active'");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.Code).HasColumnName("code").HasMaxLength(50);
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(160).IsRequired();
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(160);
        builder.Property(item => item.Lifecycle).HasColumnName("lifecycle").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.IsPrimary).HasColumnName("is_primary").HasDefaultValue(false).IsRequired();
        builder.Property(item => item.LegacySourceSystem).HasColumnName("legacy_source_system").HasMaxLength(100);
        builder.Property(item => item.LegacySourceTable).HasColumnName("legacy_source_table").HasMaxLength(100);
        builder.Property(item => item.LegacySourceId).HasColumnName("legacy_source_id").HasMaxLength(100);
        builder.Property(item => item.LegacyActiveRaw).HasColumnName("legacy_active_raw").HasMaxLength(50);
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => item.Code).IsUnique().HasFilter("code IS NOT NULL");
        builder.HasIndex(item => item.IsPrimary).IsUnique().HasDatabaseName("ux_store_locations_single_primary").HasFilter("is_primary = TRUE");
        builder.HasIndex(item => new { item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId }).IsUnique().HasFilter("legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class StockIdentityConfiguration : IEntityTypeConfiguration<StockIdentity>
{
    public void Configure(EntityTypeBuilder<StockIdentity> builder)
    {
        builder.ToTable("stock_identities", table =>
        {
            table.HasCheckConstraint("ck_stock_identities_key_non_empty", "btrim(stock_identity_key) <> ''");
            table.HasCheckConstraint("ck_stock_identities_batch_status_valid", "batch_identity_status IN ('Verified', 'Absent', 'Unknown', 'NotSupplied', 'ExpiryOnly')");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        builder.Property(item => item.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        builder.Property(item => item.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(item => item.ExpiryDate).HasColumnName("expiry_date");
        builder.Property(item => item.BatchIdentityStatus).HasColumnName("batch_identity_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.BatchReference).HasColumnName("batch_reference").HasMaxLength(120);
        builder.Property(item => item.LegacyCounterId).HasColumnName("legacy_counter_id");
        builder.Property(item => item.StockIdentityKey).HasColumnName("stock_identity_key").HasMaxLength(500).IsRequired();
        builder.Property(item => item.SourceIdentityKey).HasColumnName("source_identity_key").HasMaxLength(500);
        builder.Property(item => item.Provenance).HasColumnName("provenance").HasMaxLength(30).IsRequired();
        builder.Property(item => item.LegacySourceSystem).HasColumnName("legacy_source_system").HasMaxLength(100);
        builder.Property(item => item.LegacySourceTable).HasColumnName("legacy_source_table").HasMaxLength(100);
        builder.Property(item => item.LegacySourceId).HasColumnName("legacy_source_id").HasMaxLength(100);
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => item.StockIdentityKey).IsUnique().HasFilter("provenance = 'MODERN'");
        builder.HasIndex(item => item.SourceIdentityKey).IsUnique().HasFilter("provenance = 'LEGACY_EVIDENCE' AND source_identity_key IS NOT NULL");
        builder.HasIndex(item => new { item.CatalogProductId, item.StoreLocationId });
        builder.HasIndex(item => new { item.StoreLocationId, item.ExpiryDate });
        builder.HasIndex(item => new { item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId }).IsUnique().HasFilter("legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");
        builder.HasOne(item => item.StoreLocation).WithMany(item => item.StockIdentities).HasForeignKey(item => item.StoreLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.ProductsCatalog.Entities.CatalogProduct>().WithMany().HasForeignKey(item => item.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitDefinition>().WithMany().HasForeignKey(item => item.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.ToTable("stock_balances", table => table.HasCheckConstraint("ck_stock_balances_quantity_finite", "quantity = quantity"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        builder.Property(item => item.Quantity).HasColumnName("quantity").HasPrecision(38, 18);
        builder.Property(item => item.ExactQuantityNumerator).HasColumnName("exact_quantity_numerator").HasMaxLength(200);
        builder.Property(item => item.ExactQuantityDenominator).HasColumnName("exact_quantity_denominator").HasMaxLength(200);
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.EvidenceSource).HasColumnName("evidence_source").HasMaxLength(80).IsRequired();
        builder.Property(item => item.AsOfUtc).HasColumnName("as_of_utc");
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => item.StockIdentityId).IsUnique();
        builder.HasOne(item => item.StockIdentity).WithOne(item => item.Balance).HasForeignKey<StockBalance>(item => item.StockIdentityId).OnDelete(DeleteBehavior.Cascade);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements", table =>
        {
            table.HasCheckConstraint("ck_stock_movements_source_module_non_empty", "btrim(source_module) <> ''");
            table.HasCheckConstraint("ck_stock_movements_source_document_non_empty", "btrim(source_document_id) <> ''");
            table.HasCheckConstraint("ck_stock_movements_idempotency_non_empty", "btrim(idempotency_key) <> ''");
            table.HasCheckConstraint("ck_stock_movements_posting_version_positive", "posting_version > 0");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        builder.Property(item => item.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        builder.Property(item => item.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        builder.Property(item => item.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(item => item.PackagingDefinitionId).HasColumnName("packaging_definition_id");
        builder.Property(item => item.PackagingVersionNumber).HasColumnName("packaging_version_number");
        builder.Property(item => item.ConversionOutcome).HasColumnName("conversion_outcome").HasMaxLength(30);
        builder.Property(item => item.Quantity).HasColumnName("quantity").HasPrecision(38, 18);
        builder.Property(item => item.ExactQuantityNumerator).HasColumnName("exact_quantity_numerator").HasMaxLength(200);
        builder.Property(item => item.ExactQuantityDenominator).HasColumnName("exact_quantity_denominator").HasMaxLength(200);
        builder.Property(item => item.RequestedQuantityText).HasColumnName("requested_quantity_text").HasMaxLength(120);
        builder.Property(item => item.CostStatus).HasColumnName("cost_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(InventoryCostStatus.Unknown).IsRequired();
        builder.Property(item => item.CostAmount).HasColumnName("cost_amount").HasPrecision(20, 4);
        builder.Property(item => item.ReturnDisposition).HasColumnName("return_disposition").HasConversion<string>().HasMaxLength(20);
        builder.Property(item => item.LossReason).HasColumnName("loss_reason").HasConversion<string>().HasMaxLength(30);
        builder.Property(item => item.ReturnOfMovementId).HasColumnName("return_of_movement_id");
        builder.Property(item => item.TransferId).HasColumnName("transfer_id");
        builder.Property(item => item.PairedMovementId).HasColumnName("paired_movement_id");
        builder.Property(item => item.ReversalOfTransferId).HasColumnName("reversal_of_transfer_id");
        builder.Property(item => item.MovementType).HasColumnName("movement_type").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.State).HasColumnName("state").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.SourceModule).HasColumnName("source_module").HasMaxLength(50).IsRequired();
        builder.Property(item => item.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceLineId).HasColumnName("source_line_id").HasMaxLength(120);
        builder.Property(item => item.PostingVersion).HasColumnName("posting_version").IsRequired();
        builder.Property(item => item.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        builder.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(item => item.CorrelationId).HasColumnName("correlation_id").HasMaxLength(120);
        builder.Property(item => item.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(item => item.BalanceBeforeExactNumerator).HasColumnName("balance_before_exact_numerator").HasMaxLength(200);
        builder.Property(item => item.BalanceBeforeExactDenominator).HasColumnName("balance_before_exact_denominator").HasMaxLength(200);
        builder.Property(item => item.BalanceAfterExactNumerator).HasColumnName("balance_after_exact_numerator").HasMaxLength(200);
        builder.Property(item => item.BalanceAfterExactDenominator).HasColumnName("balance_after_exact_denominator").HasMaxLength(200);
        builder.Property(item => item.StockCountItemId).HasColumnName("stock_count_item_id");
        builder.Property(item => item.ReversalOfMovementId).HasColumnName("reversal_of_movement_id");
        builder.Property(item => item.EffectiveAtUtc).HasColumnName("effective_at_utc").IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.PostedAtUtc).HasColumnName("posted_at_utc");
        builder.HasIndex(item => item.IdempotencyKey).IsUnique();
        builder.HasIndex(item => item.TransferId);
        builder.HasIndex(item => item.ReturnOfMovementId);
        builder.HasIndex(item => item.PairedMovementId);
        builder.HasIndex(item => new { item.StockIdentityId, item.EffectiveAtUtc, item.Id });
        builder.HasIndex(item => new { item.StoreLocationId, item.CatalogProductId, item.EffectiveAtUtc });
        builder.HasOne(item => item.StockIdentity).WithMany(item => item.Movements).HasForeignKey(item => item.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.ProductsCatalog.Entities.CatalogProduct>().WithMany().HasForeignKey(item => item.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitDefinition>().WithMany().HasForeignKey(item => item.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoreLocation>().WithMany().HasForeignKey(item => item.StoreLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockMovement>().WithMany().HasForeignKey(item => item.ReversalOfMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockMovement>().WithMany().HasForeignKey(item => item.ReturnOfMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.CatalogProductId, item.EffectiveAtUtc, item.Id });
        builder.HasOne<StockCountItem>().WithMany().HasForeignKey(item => item.StockCountItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OpeningStockBaselineConfiguration : IEntityTypeConfiguration<OpeningStockBaseline>
{
    public void Configure(EntityTypeBuilder<OpeningStockBaseline> builder)
    {
        builder.ToTable("opening_stock_baselines", table =>
        {
            table.HasCheckConstraint("ck_opening_baselines_raw_quantity_non_empty", "btrim(raw_quantity_text) <> ''");
            table.HasCheckConstraint("ck_opening_baselines_mapping_version_non_empty", "btrim(mapping_version) <> ''");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        builder.Property(item => item.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(item => item.SourceType).HasColumnName("source_type").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.ReconciliationStatus).HasColumnName("reconciliation_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.RawQuantityText).HasColumnName("raw_quantity_text").HasMaxLength(120).IsRequired();
        builder.Property(item => item.NormalizedQuantity).HasColumnName("normalized_quantity").HasPrecision(38, 18);
        builder.Property(item => item.ExactQuantityNumerator).HasColumnName("exact_quantity_numerator").HasMaxLength(200);
        builder.Property(item => item.ExactQuantityDenominator).HasColumnName("exact_quantity_denominator").HasMaxLength(200);
        builder.Property(item => item.SourceSystem).HasColumnName("source_system").HasMaxLength(100);
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(100);
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120);
        builder.Property(item => item.SourceSnapshotReference).HasColumnName("source_snapshot_reference").HasMaxLength(200);
        builder.Property(item => item.SourceSnapshotAtUtc).HasColumnName("source_snapshot_at_utc");
        builder.Property(item => item.MappingVersion).HasColumnName("mapping_version").HasMaxLength(100).IsRequired();
        builder.Property(item => item.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        builder.Property(item => item.DecisionCodes).HasColumnName("decision_codes").HasMaxLength(1000);
        builder.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(item => item.ReconciliationReference).HasColumnName("reconciliation_reference").HasMaxLength(200);
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.ApprovedByUserId).HasColumnName("approved_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.ApprovedAtUtc).HasColumnName("approved_at_utc");
        builder.HasIndex(item => item.IdempotencyKey).IsUnique();
        builder.HasIndex(item => new { item.StockIdentityId, item.Status });
        builder.HasIndex(item => new { item.SourceSystem, item.SourceTable, item.SourceRecordId, item.MappingVersion }).IsUnique().HasFilter("source_system IS NOT NULL AND source_table IS NOT NULL AND source_record_id IS NOT NULL");
        builder.HasOne(item => item.StockIdentity).WithMany(item => item.OpeningBaselines).HasForeignKey(item => item.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitDefinition>().WithMany().HasForeignKey(item => item.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class StockCountSessionConfiguration : IEntityTypeConfiguration<StockCountSession>
{
    public void Configure(EntityTypeBuilder<StockCountSession> builder)
    {
        builder.ToTable("stock_count_sessions");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.StoreLocationId).HasColumnName("store_location_id").IsRequired();
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20).HasDefaultValue(StockCountKind.Random).IsRequired();
        builder.Property(item => item.CompletedByUserId).HasColumnName("completed_by_user_id");
        builder.Property(item => item.CompletedAtUtc).HasColumnName("completed_at_utc");
        builder.Property(item => item.ScopeReference).HasColumnName("scope_reference").HasMaxLength(200);
        builder.Property(item => item.ExpectedAsOfUtc).HasColumnName("expected_as_of_utc");
        builder.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.ApprovedByUserId).HasColumnName("approved_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => new { item.StoreLocationId, item.Status, item.CreatedAtUtc });
        builder.HasOne<StoreLocation>().WithMany().HasForeignKey(item => item.StoreLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
{
    public void Configure(EntityTypeBuilder<StockCountLine> builder)
    {
        builder.ToTable("stock_count_lines");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.StockCountSessionId).HasColumnName("stock_count_session_id").IsRequired();
        builder.Property(item => item.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        builder.Property(item => item.CountedQuantityText).HasColumnName("counted_quantity_text").HasMaxLength(120).IsRequired();
        builder.Property(item => item.CountedQuantity).HasColumnName("counted_quantity").HasPrecision(38, 18);
        builder.Property(item => item.ExactCountedQuantityNumerator).HasColumnName("exact_counted_quantity_numerator").HasMaxLength(200);
        builder.Property(item => item.ExactCountedQuantityDenominator).HasColumnName("exact_counted_quantity_denominator").HasMaxLength(200);
        builder.Property(item => item.ExpectedQuantity).HasColumnName("expected_quantity").HasPrecision(38, 18);
        builder.Property(item => item.ExactExpectedQuantityNumerator).HasColumnName("exact_expected_quantity_numerator").HasMaxLength(200);
        builder.Property(item => item.ExactExpectedQuantityDenominator).HasColumnName("exact_expected_quantity_denominator").HasMaxLength(200);
        builder.Property(item => item.VarianceQuantity).HasColumnName("variance_quantity").HasPrecision(38, 18);
        builder.Property(item => item.ExactVarianceQuantityNumerator).HasColumnName("exact_variance_quantity_numerator").HasMaxLength(200);
        builder.Property(item => item.ExactVarianceQuantityDenominator).HasColumnName("exact_variance_quantity_denominator").HasMaxLength(200);
        builder.Property(item => item.ReviewState).HasColumnName("review_state").HasMaxLength(30);
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => new { item.StockCountSessionId, item.StockIdentityId }).IsUnique();
        builder.HasOne(item => item.StockCountSession).WithMany(item => item.Lines).HasForeignKey(item => item.StockCountSessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(item => item.StockIdentity).WithMany(item => item.CountLines).HasForeignKey(item => item.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LegacyStockSnapshotConfiguration : IEntityTypeConfiguration<LegacyStockSnapshot>
{
    public void Configure(EntityTypeBuilder<LegacyStockSnapshot> builder)
    {
        builder.ToTable("legacy_stock_snapshots", table => table.HasCheckConstraint("ck_legacy_stock_snapshots_source_non_empty", "btrim(source_system) <> '' AND btrim(source_table) <> '' AND btrim(source_record_id) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.SourceSystem).HasColumnName("source_system").HasMaxLength(100).IsRequired();
        builder.Property(item => item.SourceTable).HasColumnName("source_table").HasMaxLength(100).IsRequired();
        builder.Property(item => item.SourceRecordId).HasColumnName("source_record_id").HasMaxLength(120).IsRequired();
        builder.Property(item => item.LegacyStoreId).HasColumnName("legacy_store_id");
        builder.Property(item => item.LegacyProductId).HasColumnName("legacy_product_id");
        builder.Property(item => item.LegacyCounterId).HasColumnName("legacy_counter_id");
        builder.Property(item => item.RawQuantityText).HasColumnName("raw_quantity_text").HasMaxLength(120).IsRequired();
        builder.Property(item => item.RawExpiryText).HasColumnName("raw_expiry_text").HasMaxLength(120);
        builder.Property(item => item.RawBuyPriceText).HasColumnName("raw_buy_price_text").HasMaxLength(120);
        builder.Property(item => item.RawSellPriceText).HasColumnName("raw_sell_price_text").HasMaxLength(120);
        builder.Property(item => item.RawTaxPriceText).HasColumnName("raw_tax_price_text").HasMaxLength(120);
        builder.Property(item => item.LegacyVendorId).HasColumnName("legacy_vendor_id");
        builder.Property(item => item.ParsedQuantity).HasColumnName("parsed_quantity").HasPrecision(38, 18);
        builder.Property(item => item.ParsedExpiryDate).HasColumnName("parsed_expiry_date");
        builder.Property(item => item.MappingVersion).HasColumnName("mapping_version").HasMaxLength(100).IsRequired();
        builder.Property(item => item.ReconciliationStatus).HasColumnName("reconciliation_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.RejectReason).HasColumnName("reject_reason").HasMaxLength(500);
        builder.Property(item => item.TargetStoreLocationId).HasColumnName("target_store_location_id");
        builder.Property(item => item.TargetStockIdentityId).HasColumnName("target_stock_identity_id");
        builder.Property(item => item.SourceObservedAtUtc).HasColumnName("source_observed_at_utc");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => new { item.SourceSystem, item.SourceTable, item.SourceRecordId, item.MappingVersion }).IsUnique();
        builder.HasIndex(item => new { item.LegacyStoreId, item.LegacyProductId });
        builder.HasIndex(item => new { item.TargetStoreLocationId, item.TargetStockIdentityId });
        builder.HasOne<StoreLocation>().WithMany().HasForeignKey(item => item.TargetStoreLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockIdentity>().WithMany().HasForeignKey(item => item.TargetStockIdentityId).OnDelete(DeleteBehavior.Restrict);
    }
}
