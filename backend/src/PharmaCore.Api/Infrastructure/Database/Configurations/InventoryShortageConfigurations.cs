using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class ProductStoreMinimumStockConfiguration : IEntityTypeConfiguration<ProductStoreMinimumStock>
{
    public void Configure(EntityTypeBuilder<ProductStoreMinimumStock> builder)
    {
        builder.ToTable("product_store_minimum_stocks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id").IsRequired();
        builder.Property(x => x.StoreId).HasColumnName("store_id").IsRequired();
        builder.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(x => x.MinimumNumerator).HasColumnName("minimum_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.MinimumDenominator).HasColumnName("minimum_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.TargetNumerator).HasColumnName("target_numerator").HasMaxLength(200);
        builder.Property(x => x.TargetDenominator).HasColumnName("target_denominator").HasMaxLength(200);
        builder.Property(x => x.UpdatedByUserId).HasColumnName("updated_by_user_id").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.HasIndex(x => new { x.ProductId, x.StoreId }).IsUnique();
        builder.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryShortageConfiguration : IEntityTypeConfiguration<InventoryShortage>
{
    public void Configure(EntityTypeBuilder<InventoryShortage> builder)
    {
        builder.ToTable("inventory_shortages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id").IsRequired();
        builder.Property(x => x.StoreId).HasColumnName("store_id").IsRequired();
        builder.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(x => x.RequestedNumerator).HasColumnName("requested_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.RequestedDenominator).HasColumnName("requested_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.PreferredSupplierId).HasColumnName("preferred_supplier_id");
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(1000);
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Source).HasColumnName("source").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ResolutionReason).HasColumnName("resolution_reason").HasMaxLength(1000);
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(x => x.ResolvedByUserId).HasColumnName("resolved_by_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.Property(x => x.ResolvedAtUtc).HasColumnName("resolved_at_utc");
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.ProductId, x.StoreId, x.UnitDefinitionId }).HasFilter("status = 'Pending'").IsUnique();
        builder.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        builder.HasOne<CatalogProduct>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoreLocation>().WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(x => x.PreferredSupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryShortagePurchaseLinkConfiguration : IEntityTypeConfiguration<InventoryShortagePurchaseLink>
{
    public void Configure(EntityTypeBuilder<InventoryShortagePurchaseLink> builder)
    {
        builder.ToTable("inventory_shortage_purchase_links");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ShortageId).HasColumnName("shortage_id").IsRequired();
        builder.Property(x => x.PurchaseDocumentId).HasColumnName("purchase_document_id").IsRequired();
        builder.Property(x => x.PurchaseLineId).HasColumnName("purchase_line_id").IsRequired();
        builder.Property(x => x.PreparedQuantityNumerator).HasColumnName("prepared_quantity_numerator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.PreparedQuantityDenominator).HasColumnName("prepared_quantity_denominator").HasMaxLength(200).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.HasIndex(x => new { x.ShortageId, x.PurchaseDocumentId, x.PurchaseLineId }).IsUnique();
        builder.HasOne<InventoryShortage>().WithMany().HasForeignKey(x => x.ShortageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PurchaseDocument>().WithMany().HasForeignKey(x => x.PurchaseDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PurchaseLine>().WithMany().HasForeignKey(x => x.PurchaseLineId).OnDelete(DeleteBehavior.Restrict);
    }
}
