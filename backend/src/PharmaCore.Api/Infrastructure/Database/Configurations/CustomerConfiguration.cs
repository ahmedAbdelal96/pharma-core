using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Customers.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", table => table.HasCheckConstraint("ck_customers_name_non_empty", "btrim(name_ar) <> ''"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(50).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(50);
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(x => x.Mobile).HasColumnName("mobile").HasMaxLength(50);
        builder.Property(x => x.Telephone).HasColumnName("telephone").HasMaxLength(50);
        builder.Property(x => x.Address).HasColumnName("address").HasMaxLength(500);
        builder.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();
        builder.Property(x => x.CreditEligible).HasColumnName("credit_eligible").IsRequired();
        builder.Property(x => x.CreditLimit).HasColumnName("credit_limit").HasPrecision(20, 4);
        builder.Property(x => x.LegacySourceSystem).HasColumnName("legacy_source_system").HasMaxLength(120);
        builder.Property(x => x.LegacySourceTable).HasColumnName("legacy_source_table").HasMaxLength(120);
        builder.Property(x => x.LegacySourceId).HasColumnName("legacy_source_id").HasMaxLength(120);
        builder.Property(x => x.LegacySourceFingerprint).HasColumnName("legacy_source_fingerprint").HasMaxLength(64);
        builder.Property(x => x.LegacyActiveRaw).HasColumnName("legacy_active_raw").HasMaxLength(50);
        builder.Property(x => x.LegacyDeletedRaw).HasColumnName("legacy_deleted_raw").HasMaxLength(50);
        builder.Property(x => x.LegacyLifecycleReviewRequired).HasColumnName("legacy_lifecycle_review_required").IsRequired();
        builder.Property(x => x.LegacyImportedProfileJson).HasColumnName("legacy_imported_profile_json").HasColumnType("jsonb");
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.LegacySourceSystem, x.LegacySourceTable, x.LegacySourceId }).IsUnique().HasFilter("legacy_source_system IS NOT NULL AND legacy_source_table IS NOT NULL AND legacy_source_id IS NOT NULL");
        builder.HasIndex(x => new { x.IsActive, x.NameAr });
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
