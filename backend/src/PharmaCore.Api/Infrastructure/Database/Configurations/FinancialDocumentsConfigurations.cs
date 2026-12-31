using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class FinancialCategoryConfiguration : IEntityTypeConfiguration<FinancialCategory>
{
    public void Configure(EntityTypeBuilder<FinancialCategory> b)
    {
        b.ToTable("financial_categories", t => t.HasCheckConstraint("ck_financial_categories_code", "btrim(code) <> '' AND btrim(name_ar) <> ''"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(80).IsRequired();
        b.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(120).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();
        b.Property(x => x.IsSystem).HasColumnName("is_system").IsRequired();
        b.Property(x => x.IsOperatingResult).HasColumnName("is_operating_result").IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => new { x.Kind, x.Code }).IsUnique();
        b.HasIndex(x => new { x.Kind, x.IsActive, x.SortOrder });
    }
}

public sealed class FinancialDocumentConfiguration : IEntityTypeConfiguration<FinancialDocument>
{
    public void Configure(EntityTypeBuilder<FinancialDocument> b)
    {
        b.ToTable("financial_documents", t =>
        {
            t.HasCheckConstraint("ck_financial_documents_amount", "amount > 0 AND amount = round(amount, 4)");
            t.HasCheckConstraint("ck_financial_documents_text", "btrim(document_number) <> '' AND btrim(amount_text) <> '' AND btrim(description) <> '' AND btrim(idempotency_key) <> ''");
            t.HasCheckConstraint("ck_financial_documents_posting", "(status = 'Draft' AND movement_id IS NULL AND posted_at_utc IS NULL) OR (status IN ('Posted','Reversed') AND movement_id IS NOT NULL AND posted_at_utc IS NOT NULL)");
            t.HasCheckConstraint("ck_financial_documents_reversal", "(status = 'Reversed' AND reversal_movement_id IS NOT NULL AND reversal_idempotency_key IS NOT NULL AND reversal_reason IS NOT NULL) OR (status <> 'Reversed' AND reversal_movement_id IS NULL AND reversal_idempotency_key IS NULL AND reversal_reason IS NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.DocumentNumber).HasColumnName("document_number").HasMaxLength(24).IsRequired();
        b.Property(x => x.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.CategoryId).HasColumnName("category_id").IsRequired();
        b.Property(x => x.AccountId).HasColumnName("account_id").IsRequired();
        b.Property(x => x.BusinessDate).HasColumnName("business_date").IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(20, 4).IsRequired();
        b.Property(x => x.AmountText).HasColumnName("amount_text").HasMaxLength(40).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000).IsRequired();
        b.Property(x => x.Beneficiary).HasColumnName("beneficiary").HasMaxLength(200);
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.SupportingDocumentReference).HasColumnName("supporting_document_reference").HasMaxLength(240);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.MovementId).HasColumnName("movement_id");
        b.Property(x => x.ReversalMovementId).HasColumnName("reversal_movement_id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        b.Property(x => x.ReversalIdempotencyKey).HasColumnName("reversal_idempotency_key").HasMaxLength(500);
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.PostedByUserId).HasColumnName("posted_by_user_id");
        b.Property(x => x.ReversedByUserId).HasColumnName("reversed_by_user_id");
        b.Property(x => x.ReversalReason).HasColumnName("reversal_reason").HasMaxLength(500);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.PostedAtUtc).HasColumnName("posted_at_utc");
        b.Property(x => x.ReversedAtUtc).HasColumnName("reversed_at_utc");
        b.HasIndex(x => x.DocumentNumber).IsUnique();
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => new { x.Kind, x.BusinessDate, x.Status });
        b.HasIndex(x => new { x.CategoryId, x.BusinessDate });
        b.HasIndex(x => new { x.AccountId, x.BusinessDate });
        b.HasIndex(x => new { x.EmployeeId, x.BusinessDate }).HasDatabaseName("ix_financial_documents_employee_business_date");
        b.HasIndex(x => new { x.BusinessDate, x.Status, x.Kind }).HasDatabaseName("ix_financial_documents_business_date_status_kind");
        b.HasIndex(x => x.MovementId).IsUnique().HasFilter("movement_id IS NOT NULL");
        b.HasIndex(x => x.ReversalMovementId).IsUnique().HasFilter("reversal_movement_id IS NOT NULL");
        b.HasOne<FinancialCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FinancialAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AccountMovement>().WithMany().HasForeignKey(x => x.MovementId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AccountMovement>().WithMany().HasForeignKey(x => x.ReversalMovementId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PharmaCore.Api.Modules.Employees.Entities.Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringExpenseDefinitionConfiguration : IEntityTypeConfiguration<RecurringExpenseDefinition>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseDefinition> b)
    {
        b.ToTable("recurring_expense_definitions", t =>
        {
            t.HasCheckConstraint("ck_recurring_expense_definitions_amount", "(expected_amount IS NULL AND expected_amount_text IS NULL) OR (expected_amount > 0 AND expected_amount = round(expected_amount, 4) AND expected_amount_text <> '')");
            t.HasCheckConstraint("ck_recurring_expense_definitions_dates", "ends_on IS NULL OR ends_on >= starts_on");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.CategoryId).HasColumnName("category_id").IsRequired();
        b.Property(x => x.SuggestedAccountId).HasColumnName("suggested_account_id");
        b.Property(x => x.ExpectedAmount).HasColumnName("expected_amount").HasPrecision(20, 4);
        b.Property(x => x.ExpectedAmountText).HasColumnName("expected_amount_text").HasMaxLength(40);
        b.Property(x => x.Cadence).HasColumnName("cadence").HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.DueDay).HasColumnName("due_day").IsRequired();
        b.Property(x => x.StartsOn).HasColumnName("starts_on").IsRequired();
        b.Property(x => x.EndsOn).HasColumnName("ends_on");
        b.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();
        b.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        b.HasIndex(x => new { x.IsActive, x.StartsOn, x.EndsOn });
        b.HasOne<FinancialCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FinancialAccount>().WithMany().HasForeignKey(x => x.SuggestedAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringExpenseOccurrenceConfiguration : IEntityTypeConfiguration<RecurringExpenseOccurrence>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseOccurrence> b)
    {
        b.ToTable("recurring_expense_occurrences");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.DefinitionId).HasColumnName("definition_id").IsRequired();
        b.Property(x => x.PeriodKey).HasColumnName("period_key").HasMaxLength(16).IsRequired();
        b.Property(x => x.DueDate).HasColumnName("due_date").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.FinancialDocumentId).HasColumnName("financial_document_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        b.HasIndex(x => new { x.DefinitionId, x.PeriodKey }).IsUnique();
        b.HasIndex(x => new { x.Status, x.DueDate });
        b.HasIndex(x => x.FinancialDocumentId).IsUnique().HasFilter("financial_document_id IS NOT NULL");
        b.HasOne<RecurringExpenseDefinition>().WithMany().HasForeignKey(x => x.DefinitionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FinancialDocument>().WithMany().HasForeignKey(x => x.FinancialDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}
