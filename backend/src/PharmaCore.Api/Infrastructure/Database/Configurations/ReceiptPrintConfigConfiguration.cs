using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class ReceiptPrintConfigConfiguration : IEntityTypeConfiguration<ReceiptPrintConfig>
{
    public void Configure(EntityTypeBuilder<ReceiptPrintConfig> builder)
    {
        builder.ToTable("receipt_print_configs", table =>
        {
            table.HasCheckConstraint("ck_receipt_print_configs_copies_range", "copies_per_transaction BETWEEN 1 AND 5");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.PlatformInstallationId).HasColumnName("platform_installation_id").IsRequired();
        builder.Property(item => item.ReceiptPharmacyName).HasColumnName("receipt_pharmacy_name").HasMaxLength(200);
        builder.Property(item => item.ReceiptPharmacyPhone).HasColumnName("receipt_pharmacy_phone").HasMaxLength(50);
        builder.Property(item => item.HeaderText).HasColumnName("header_text").HasMaxLength(200);
        builder.Property(item => item.FooterText).HasColumnName("footer_text").HasMaxLength(200);
        builder.Property(item => item.CopiesPerTransaction).HasColumnName("copies_per_transaction").HasDefaultValue(1).IsRequired();
        builder.Property(item => item.PrintSalesInvoices).HasColumnName("print_sales_invoices").HasDefaultValue(false).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
        builder.HasIndex(item => item.PlatformInstallationId).IsUnique();
        builder.HasOne<PharmaCore.Api.Modules.Platform.Entities.PlatformInstallation>()
            .WithOne()
            .HasForeignKey<ReceiptPrintConfig>(item => item.PlatformInstallationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
