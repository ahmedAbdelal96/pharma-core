using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class ProductPackagingDefinitionConfiguration : IEntityTypeConfiguration<ProductPackagingDefinition>
{
    public void Configure(EntityTypeBuilder<ProductPackagingDefinition> builder)
    {
        builder.ToTable("product_packaging_definitions", table =>
        {
            table.HasCheckConstraint("ck_packaging_definition_version_positive", "version_number > 0");
            table.HasCheckConstraint("ck_packaging_definition_status_valid", "status IN ('Draft', 'Approved', 'Superseded', 'Rejected')");
            table.HasCheckConstraint("ck_packaging_definition_validation_valid", "validation_status IN ('Unresolved', 'Valid', 'Invalid', 'Exception')");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        builder.Property(item => item.VersionNumber).HasColumnName("version_number").IsRequired();
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.ValidationStatus).HasColumnName("validation_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.Provenance).HasColumnName("provenance").HasMaxLength(30).IsRequired();
        builder.Property(item => item.EffectiveFromUtc).HasColumnName("effective_from_utc");
        builder.Property(item => item.EffectiveToUtc).HasColumnName("effective_to_utc");
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.ApprovedByUserId).HasColumnName("approved_by_user_id");
        builder.Property(item => item.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.ApprovalReason).HasColumnName("approval_reason").HasMaxLength(500);
        builder.HasIndex(item => new { item.CatalogProductId, item.VersionNumber }).IsUnique();
        builder.HasIndex(item => new { item.CatalogProductId, item.Status });
        builder.HasIndex(item => item.CatalogProductId).HasFilter("status = 'Approved'").IsUnique();
        builder.HasOne(item => item.CatalogProduct).WithMany(item => item.PackagingDefinitions).HasForeignKey(item => item.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
