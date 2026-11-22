using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class ProductIdentifierConfiguration : IEntityTypeConfiguration<ProductIdentifier>
{
    public void Configure(EntityTypeBuilder<ProductIdentifier> builder)
    {
        builder.ToTable("product_identifiers", table =>
        {
            table.HasCheckConstraint("ck_product_identifiers_kind_valid", "kind IN ('ProductCode', 'FastCode', 'InternalCode', 'PrintBarcode', 'Other')");
            table.HasCheckConstraint("ck_product_identifiers_value_non_empty", "btrim(raw_value) <> '' AND btrim(normalized_value) <> ''");
            table.HasCheckConstraint("ck_product_identifiers_review_state_valid", "review_state IN ('APPROVED', 'UNREVIEWED', 'COLLISION', 'REJECTED')");
        });

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.CatalogProductId).HasColumnName("catalog_product_id").IsRequired();
        builder.Property(item => item.Kind).HasColumnName("kind").HasMaxLength(30).IsRequired();
        builder.Property(item => item.RawValue).HasColumnName("raw_value").HasMaxLength(120).IsRequired();
        builder.Property(item => item.NormalizedValue).HasColumnName("normalized_value").HasMaxLength(120).IsRequired();
        builder.Property(item => item.SourceField).HasColumnName("source_field").HasMaxLength(100);
        builder.Property(item => item.Provenance).HasColumnName("provenance").HasMaxLength(30).IsRequired();
        builder.Property(item => item.ReviewState).HasColumnName("review_state").HasMaxLength(20).IsRequired();
        builder.Property(item => item.LegacySourceSystem).HasColumnName("legacy_source_system").HasMaxLength(100);
        builder.Property(item => item.LegacySourceTable).HasColumnName("legacy_source_table").HasMaxLength(100);
        builder.Property(item => item.LegacySourceId).HasColumnName("legacy_source_id").HasMaxLength(100);
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();

        builder.HasIndex(item => new { item.NormalizedValue, item.Kind });
        builder.HasIndex(item => item.CatalogProductId);
        builder.HasOne(item => item.CatalogProduct).WithMany(item => item.Identifiers).HasForeignKey(item => item.CatalogProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
