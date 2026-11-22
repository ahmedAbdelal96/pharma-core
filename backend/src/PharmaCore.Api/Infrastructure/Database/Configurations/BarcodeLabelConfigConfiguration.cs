using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class BarcodeLabelConfigConfiguration : IEntityTypeConfiguration<BarcodeLabelConfig>
{
    public void Configure(EntityTypeBuilder<BarcodeLabelConfig> builder)
    {
        builder.ToTable("barcode_label_configs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.PlatformInstallationId).HasColumnName("platform_installation_id").IsRequired();
        builder.Property(item => item.LabelPharmacyName).HasColumnName("label_pharmacy_name").HasMaxLength(200);
        builder.Property(item => item.LabelPharmacyPhone).HasColumnName("label_pharmacy_phone").HasMaxLength(50);
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
        builder.HasIndex(item => item.PlatformInstallationId).IsUnique();
        builder.HasOne<PharmaCore.Api.Modules.Platform.Entities.PlatformInstallation>()
            .WithOne()
            .HasForeignKey<BarcodeLabelConfig>(item => item.PlatformInstallationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
