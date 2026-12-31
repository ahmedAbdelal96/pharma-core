using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class ProductSalePriceConfiguration : IEntityTypeConfiguration<ProductSalePrice>
{
    public void Configure(EntityTypeBuilder<ProductSalePrice> builder)
    {
        builder.ToTable("product_sale_prices", table =>
        {
            table.HasCheckConstraint("ck_product_sale_prices_price_positive", "price > 0");
            table.HasCheckConstraint("ck_product_sale_prices_currency", "currency = 'EGP'");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        builder.Property(x => x.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(x => x.Price).HasColumnName("price").HasPrecision(20, 4).IsRequired();
        builder.Property(x => x.PriceKind).HasColumnName("price_kind").HasConversion<string>().HasMaxLength(20).HasDefaultValue(SalePriceKind.ManualFixed).IsRequired();
        builder.Property(x => x.BaseUnitDefinitionId).HasColumnName("base_unit_definition_id");
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.EffectiveFromUtc).HasColumnName("effective_from_utc").IsRequired();
        builder.Property(x => x.EffectiveToUtc).HasColumnName("effective_to_utc");
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(x => new { x.CatalogProductId, x.UnitDefinitionId, x.Status, x.EffectiveFromUtc });
        builder.HasIndex(x => x.EffectiveFromUtc).HasDatabaseName("ix_product_sale_prices_effective_from");
        builder.HasIndex(x => new { x.CatalogProductId, x.UnitDefinitionId }).IsUnique().HasFilter("status = 'Active' AND effective_to_utc IS NULL");
        builder.HasOne(x => x.CatalogProduct).WithMany().HasForeignKey(x => x.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.UnitDefinition).WithMany().HasForeignKey(x => x.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UnitDefinition>().WithMany().HasForeignKey(x => x.BaseUnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
