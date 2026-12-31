using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class InventoryCostLayerConfiguration : IEntityTypeConfiguration<InventoryCostLayer>
{
    public void Configure(EntityTypeBuilder<InventoryCostLayer> builder)
    {
        builder.ToTable("inventory_cost_layers", table =>
        {
            table.HasCheckConstraint("ck_inventory_cost_layer_quantity_denominators", "original_quantity_denominator <> '0' AND remaining_quantity_denominator <> '0'");
            table.HasCheckConstraint("ck_inventory_cost_layer_value", "(status IN ('Verified', 'VerifiedZero') AND source_amount IS NOT NULL AND original_value IS NOT NULL AND remaining_value IS NOT NULL) OR (status IN ('Partial', 'Unknown', 'Unavailable') AND source_amount IS NULL AND original_value IS NULL AND remaining_value IS NULL)");
            table.HasCheckConstraint("ck_inventory_cost_layer_source_identity", "(source_stock_movement_id IS NOT NULL) <> (source_opening_baseline_id IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        builder.Property(x => x.SourceStockMovementId).HasColumnName("source_stock_movement_id");
        builder.Property(x => x.SourceOpeningBaselineId).HasColumnName("source_opening_baseline_id");
        builder.Property(x => x.ParentCostLayerId).HasColumnName("parent_cost_layer_id");
        builder.Property(x => x.SourceDocumentId).HasColumnName("source_document_id").HasMaxLength(160).IsRequired();
        builder.Property(x => x.SourceLineId).HasColumnName("source_line_id").HasMaxLength(160);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
        builder.Property(x => x.SourceAmount).HasColumnName("source_amount").HasPrecision(20, 4);
        builder.Property(x => x.OriginalValue).HasColumnName("original_value").HasPrecision(20, 4);
        builder.Property(x => x.RemainingValue).HasColumnName("remaining_value").HasPrecision(20, 4);
        builder.Property(x => x.UnitCostScale12).HasColumnName("unit_cost_scale12").HasPrecision(38, 12);
        builder.Property(x => x.OriginalQuantityNumerator).HasColumnName("original_quantity_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.OriginalQuantityDenominator).HasColumnName("original_quantity_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.RemainingQuantityNumerator).HasColumnName("remaining_quantity_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.RemainingQuantityDenominator).HasColumnName("remaining_quantity_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.EffectiveAtUtc).HasColumnName("effective_at_utc").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(x => x.SourceStockMovementId).IsUnique().HasFilter("parent_cost_layer_id IS NULL");
        builder.HasIndex(x => x.SourceOpeningBaselineId).IsUnique().HasFilter("parent_cost_layer_id IS NULL AND source_opening_baseline_id IS NOT NULL");
        builder.HasIndex(x => new { x.SourceStockMovementId, x.ParentCostLayerId }).IsUnique().HasFilter("parent_cost_layer_id IS NOT NULL");
        builder.HasIndex(x => new { x.StockIdentityId, x.EffectiveAtUtc, x.Id });
        builder.HasIndex(x => x.SourceDocumentId).HasDatabaseName("ix_inventory_cost_layers_source_document");
        builder.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.SourceStockMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OpeningStockBaseline>().WithMany().HasForeignKey(x => x.SourceOpeningBaselineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryCostLayer>().WithMany().HasForeignKey(x => x.ParentCostLayerId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}

public sealed class InventoryCostMovementConfiguration : IEntityTypeConfiguration<InventoryCostMovement>
{
    public void Configure(EntityTypeBuilder<InventoryCostMovement> builder)
    {
        builder.ToTable("inventory_cost_movements", table =>
        {
            table.HasCheckConstraint("ck_inventory_cost_movement_quantity_denominator", "quantity_denominator <> '0'");
            table.HasCheckConstraint("ck_inventory_cost_movement_status_amount", "(status IN ('Verified', 'VerifiedZero') AND amount IS NOT NULL) OR (status IN ('Partial', 'Unknown', 'Unavailable') AND amount IS NULL)");
            table.HasCheckConstraint("ck_inventory_cost_movement_source_identity", "(stock_movement_id IS NOT NULL) <> (source_opening_baseline_id IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.StockMovementId).HasColumnName("stock_movement_id");
        builder.Property(x => x.SourceOpeningBaselineId).HasColumnName("source_opening_baseline_id");
        builder.Property(x => x.StockIdentityId).HasColumnName("stock_identity_id").IsRequired();
        builder.Property(x => x.CostLayerId).HasColumnName("cost_layer_id").IsRequired();
        builder.Property(x => x.OriginalCostMovementId).HasColumnName("original_cost_movement_id");
        builder.Property(x => x.AllocationOrder).HasColumnName("allocation_order").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.QuantityNumerator).HasColumnName("quantity_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.QuantityDenominator).HasColumnName("quantity_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4);
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.SourceEvidenceReference).HasColumnName("source_evidence_reference").HasMaxLength(200);
        builder.Property(x => x.EffectiveAtUtc).HasColumnName("effective_at_utc").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.CostLayerId, x.EffectiveAtUtc, x.Id });
        builder.HasIndex(x => new { x.StockIdentityId, x.EffectiveAtUtc });
        builder.HasIndex(x => new { x.Kind, x.EffectiveAtUtc, x.Id }).HasDatabaseName("ix_inventory_cost_movements_kind_effective");
        builder.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.StockMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OpeningStockBaseline>().WithMany().HasForeignKey(x => x.SourceOpeningBaselineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockIdentity>().WithMany().HasForeignKey(x => x.StockIdentityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryCostLayer>().WithMany().HasForeignKey(x => x.CostLayerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryCostMovement>().WithMany().HasForeignKey(x => x.OriginalCostMovementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.Identity.Entities.UserAccount>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryCostLayerSnapshotConfiguration : IEntityTypeConfiguration<InventoryCostLayerSnapshot>
{
    public void Configure(EntityTypeBuilder<InventoryCostLayerSnapshot> builder)
    {
        builder.ToTable("inventory_cost_layer_snapshots", table =>
        {
            table.HasCheckConstraint("ck_inventory_cost_layer_snapshot_quantity_denominators", "remaining_quantity_denominator <> '0'");
            table.HasCheckConstraint("ck_inventory_cost_layer_snapshot_value", "(status IN ('Verified', 'VerifiedZero') AND remaining_value IS NOT NULL) OR (status IN ('Partial', 'Unknown', 'Unavailable') AND remaining_value IS NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CostLayerId).HasColumnName("cost_layer_id").IsRequired();
        builder.Property(x => x.CostMovementId).HasColumnName("cost_movement_id").IsRequired();
        builder.Property(x => x.Sequence).HasColumnName("sequence").IsRequired();
        builder.Property(x => x.CapturedAtUtc).HasColumnName("captured_at_utc").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.RemainingQuantityNumerator).HasColumnName("remaining_quantity_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.RemainingQuantityDenominator).HasColumnName("remaining_quantity_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.RemainingValue).HasColumnName("remaining_value").HasPrecision(20, 4);
        builder.HasIndex(x => x.CostMovementId).IsUnique();
        builder.HasIndex(x => new { x.CostLayerId, x.Sequence }).IsUnique();
        builder.HasIndex(x => new { x.CostLayerId, x.CapturedAtUtc, x.Id });
        builder.HasOne<InventoryCostLayer>().WithMany().HasForeignKey(x => x.CostLayerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryCostMovement>().WithMany().HasForeignKey(x => x.CostMovementId).OnDelete(DeleteBehavior.Restrict);
    }
}
