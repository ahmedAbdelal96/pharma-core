using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class CashierShiftConfiguration : IEntityTypeConfiguration<CashierShift>
{
    public void Configure(EntityTypeBuilder<CashierShift> b)
    {
        b.ToTable("cashier_shifts", t =>
        {
            t.HasCheckConstraint("ck_cashier_shifts_opening_count", "opening_count >= 0 AND opening_count = round(opening_count, 4)");
            t.HasCheckConstraint("ck_cashier_shifts_close_values", "(counted_closing IS NULL AND expected_closing IS NULL AND variance IS NULL) OR (counted_closing >= 0 AND expected_closing IS NOT NULL AND variance = counted_closing - expected_closing)");
            t.HasCheckConstraint("ck_cashier_shifts_status", "status IN ('Open','Closed','NeedsReview','Reviewed','ClosedWithoutCount')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.AccountId).HasColumnName("account_id").IsRequired();
        b.Property(x => x.CashierUserId).HasColumnName("cashier_user_id").IsRequired();
        b.Property(x => x.BusinessDate).HasColumnName("business_date").IsRequired();
        b.Property(x => x.OpeningCount).HasColumnName("opening_count").HasPrecision(20, 4).IsRequired();
        b.Property(x => x.OpeningCountText).HasColumnName("opening_count_text").HasMaxLength(40).IsRequired();
        b.Property(x => x.ExpectedClosing).HasColumnName("expected_closing").HasPrecision(20, 4);
        b.Property(x => x.ExpectedClosingText).HasColumnName("expected_closing_text").HasMaxLength(40);
        b.Property(x => x.CountedClosing).HasColumnName("counted_closing").HasPrecision(20, 4);
        b.Property(x => x.CountedClosingText).HasColumnName("counted_closing_text").HasMaxLength(40);
        b.Property(x => x.Variance).HasColumnName("variance").HasPrecision(20, 4);
        b.Property(x => x.VarianceText).HasColumnName("variance_text").HasMaxLength(40);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.CloseReason).HasColumnName("close_reason").HasMaxLength(500);
        b.Property(x => x.ClosedWithoutCount).HasColumnName("closed_without_count").HasDefaultValue(false).IsRequired();
        b.Property(x => x.ReviewNote).HasColumnName("review_note").HasMaxLength(500);
        b.Property(x => x.ClosedByUserId).HasColumnName("closed_by_user_id");
        b.Property(x => x.ReviewedByUserId).HasColumnName("reviewed_by_user_id");
        b.Property(x => x.HandedOverToUserId).HasColumnName("handed_over_to_user_id");
        b.Property(x => x.OpenedAtUtc).HasColumnName("opened_at_utc").IsRequired();
        b.Property(x => x.ClosedAtUtc).HasColumnName("closed_at_utc");
        b.Property(x => x.ReviewedAtUtc).HasColumnName("reviewed_at_utc");
        b.HasIndex(x => x.AccountId).IsUnique().HasFilter("status = 'Open'");
        b.HasIndex(x => new { x.CashierUserId, x.BusinessDate, x.OpenedAtUtc });
        b.HasIndex(x => new { x.AccountId, x.OpenedAtUtc }).HasDatabaseName("ix_cashier_shifts_account_opened");
        b.HasIndex(x => new { x.BusinessDate, x.Status }).HasDatabaseName("ix_cashier_shifts_business_date_status");
        b.HasOne<FinancialAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PharmaCore.Api.Modules.Identity.Entities.UserAccount>().WithMany().HasForeignKey(x => x.CashierUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
