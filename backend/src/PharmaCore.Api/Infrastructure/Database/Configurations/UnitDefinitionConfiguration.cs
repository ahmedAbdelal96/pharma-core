using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UnitDefinitionConfiguration : IEntityTypeConfiguration<UnitDefinition>
{
    public void Configure(EntityTypeBuilder<UnitDefinition> builder)
    {
        builder.ToTable("unit_definitions", table => table.HasCheckConstraint("ck_unit_definitions_name_ar_non_empty", "btrim(name_ar) <> ''"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(120).IsRequired();
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(120);
        builder.Property(item => item.Code).HasColumnName("code").HasMaxLength(50);
        builder.Property(item => item.Lifecycle).HasColumnName("lifecycle").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(item => item.Provenance).HasColumnName("provenance").HasMaxLength(30).IsRequired();
        builder.Property(item => item.LegacySourceSystem).HasColumnName("legacy_source_system").HasMaxLength(100);
        builder.Property(item => item.LegacySourceTable).HasColumnName("legacy_source_table").HasMaxLength(100);
        builder.Property(item => item.LegacySourceId).HasColumnName("legacy_source_id").HasMaxLength(100);
        builder.Property(item => item.LegacyDeletedRaw).HasColumnName("legacy_deleted_raw").HasMaxLength(50);
        builder.Property(item => item.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(item => item.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(item => new { item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId }).IsUnique().HasFilter("legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");
        builder.HasIndex(item => item.Code).HasFilter("code IS NOT NULL");
        builder.HasIndex(item => item.Lifecycle);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
