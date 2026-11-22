using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class PharmacyProfileConfiguration : IEntityTypeConfiguration<PharmacyProfile>
{
    public void Configure(EntityTypeBuilder<PharmacyProfile> builder)
    {
        builder.ToTable("pharmacy_profiles", table =>
        {
            table.HasCheckConstraint("ck_pharmacy_profiles_name_ar_non_empty", "btrim(name_ar) <> ''");
        });

        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Id).HasColumnName("id");
        builder.Property(profile => profile.PlatformInstallationId).HasColumnName("platform_installation_id").IsRequired();
        builder.Property(profile => profile.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(profile => profile.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(profile => profile.OwnerName).HasColumnName("owner_name").HasMaxLength(200);
        builder.Property(profile => profile.ManagerName).HasColumnName("manager_name").HasMaxLength(200);
        builder.Property(profile => profile.Phone).HasColumnName("phone").HasMaxLength(50);
        builder.Property(profile => profile.Address).HasColumnName("address").HasMaxLength(500);
        builder.Property(profile => profile.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(profile => profile.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(profile => profile.PlatformInstallationId).IsUnique();
        builder.HasOne<PharmaCore.Api.Modules.Platform.Entities.PlatformInstallation>()
            .WithOne()
            .HasForeignKey<PharmacyProfile>(profile => profile.PlatformInstallationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
