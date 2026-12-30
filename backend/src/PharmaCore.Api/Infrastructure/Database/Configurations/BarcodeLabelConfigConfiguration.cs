using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class BarcodeLabelConfigConfiguration : IEntityTypeConfiguration<BarcodeLabelConfig>
{
    public void Configure(EntityTypeBuilder<BarcodeLabelConfig> builder)
    {
        builder.ToTable("barcode_label_configs", table =>
        {
            table.HasCheckConstraint("ck_barcode_label_width", "label_width_mm BETWEEN 20 AND 60");
            table.HasCheckConstraint("ck_barcode_label_height", "label_height_mm BETWEEN 15 AND 100");
            table.HasCheckConstraint("ck_barcode_label_font_scale", "font_scale_percent BETWEEN 70 AND 160");
            table.HasCheckConstraint("ck_barcode_label_barcode_height", "barcode_height_mm BETWEEN 5 AND 40 AND barcode_height_mm < label_height_mm");
            table.HasCheckConstraint("ck_barcode_label_name_language", "medicine_name_language IN ('Arabic','English','Both')");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.PlatformInstallationId).HasColumnName("platform_installation_id").IsRequired();
        builder.Property(item => item.LabelPharmacyName).HasColumnName("label_pharmacy_name").HasMaxLength(200);
        builder.Property(item => item.LabelPharmacyPhone).HasColumnName("label_pharmacy_phone").HasMaxLength(50);
        builder.Property(item => item.LabelWidthMm).HasColumnName("label_width_mm").HasDefaultValue(58).IsRequired();
        builder.Property(item => item.LabelHeightMm).HasColumnName("label_height_mm").HasDefaultValue(25).IsRequired();
        builder.Property(item => item.FontScalePercent).HasColumnName("font_scale_percent").HasDefaultValue(100).IsRequired();
        builder.Property(item => item.BarcodeHeightMm).HasColumnName("barcode_height_mm").HasDefaultValue(10).IsRequired();
        builder.Property(item => item.MedicineNameLanguage).HasColumnName("medicine_name_language").HasMaxLength(20).HasDefaultValue("Arabic").IsRequired();
        builder.Property(item => item.LayoutFieldsJson).HasColumnName("layout_fields_json");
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
