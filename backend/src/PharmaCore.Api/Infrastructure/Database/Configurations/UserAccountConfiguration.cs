using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("user_accounts", table =>
        {
            table.HasCheckConstraint("ck_user_accounts_username_non_empty", "btrim(username) <> ''");
            table.HasCheckConstraint("ck_user_accounts_normalized_username_non_empty", "btrim(normalized_username) <> ''");
            table.HasCheckConstraint("ck_user_accounts_display_name_non_empty", "btrim(display_name) <> ''");
            table.HasCheckConstraint("ck_user_accounts_failed_login_count_non_negative", "failed_login_count >= 0");
            table.HasCheckConstraint("ck_user_accounts_status_valid", "status IN ('Active', 'Suspended', 'Deactivated')");
        });

        builder.HasKey(account => account.Id);
        builder.Property(account => account.Id).HasColumnName("id");
        builder.Property(account => account.Username).HasColumnName("username").HasMaxLength(100).IsRequired();
        builder.Property(account => account.NormalizedUsername).HasColumnName("normalized_username").HasMaxLength(100).IsRequired();
        builder.Property(account => account.DisplayName).HasColumnName("display_name").HasMaxLength(200).IsRequired();
        builder.Property(account => account.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(AccountStatus.Active).IsRequired();
        builder.Property(account => account.FailedLoginCount).HasColumnName("failed_login_count").HasDefaultValue(0).IsRequired();
        builder.Property(account => account.MaxSalesDiscountPercent).HasColumnName("max_sales_discount_percent").HasPrecision(9, 4);
        builder.Property(account => account.MaxSalesDiscountAmount).HasColumnName("max_sales_discount_amount").HasPrecision(20, 4);
        builder.Property(account => account.LockedUntilUtc).HasColumnName("locked_until_utc");
        builder.Property(account => account.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(account => account.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(account => account.LastAuthenticatedAtUtc).HasColumnName("last_authenticated_at_utc");

        builder.HasIndex(account => account.NormalizedUsername).IsUnique();
        builder.HasIndex(account => account.Status);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
