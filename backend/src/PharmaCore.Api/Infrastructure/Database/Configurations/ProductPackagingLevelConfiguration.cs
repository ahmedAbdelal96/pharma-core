using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class ProductPackagingLevelConfiguration : IEntityTypeConfiguration<ProductPackagingLevel>
{
    public void Configure(EntityTypeBuilder<ProductPackagingLevel> builder)
    {
        builder.ToTable("product_packaging_levels", table =>
        {
            table.HasCheckConstraint("ck_packaging_level_order_valid", "level_order BETWEEN 1 AND 3");
            table.HasCheckConstraint("ck_packaging_level_factor_positive", "units_per_reference_unit > 0");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.ProductPackagingDefinitionId).HasColumnName("product_packaging_definition_id").IsRequired();
        builder.Property(item => item.UnitDefinitionId).HasColumnName("unit_definition_id").IsRequired();
        builder.Property(item => item.LevelOrder).HasColumnName("level_order").IsRequired();
        builder.Property(item => item.UnitsPerReferenceUnit).HasColumnName("units_per_reference_unit").HasPrecision(38, 12).IsRequired();
        builder.Property(item => item.Sellable).HasColumnName("sellable").IsRequired();
        builder.Property(item => item.Purchasable).HasColumnName("purchasable").IsRequired();
        builder.Property(item => item.SourceEvidenceStatus).HasColumnName("source_evidence_status").HasMaxLength(30);
        builder.HasIndex(item => new { item.ProductPackagingDefinitionId, item.LevelOrder }).IsUnique();
        builder.HasIndex(item => item.UnitDefinitionId);
        builder.HasOne(item => item.ProductPackagingDefinition).WithMany(item => item.Levels).HasForeignKey(item => item.ProductPackagingDefinitionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(item => item.UnitDefinition).WithMany(item => item.PackagingLevels).HasForeignKey(item => item.UnitDefinitionId).OnDelete(DeleteBehavior.Restrict);
    }
}
