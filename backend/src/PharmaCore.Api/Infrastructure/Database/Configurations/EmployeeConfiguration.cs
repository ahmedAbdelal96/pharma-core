using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("employees", table =>
        {
            table.HasCheckConstraint("ck_employees_employee_code_non_empty", "employee_code IS NULL OR btrim(employee_code) <> ''");
            table.HasCheckConstraint("ck_employees_name_ar_non_empty", "btrim(name_ar) <> ''");
            table.HasCheckConstraint("ck_employees_name_en_non_empty", "name_en IS NULL OR btrim(name_en) <> ''");
            table.HasCheckConstraint("ck_employees_monthly_salary_positive", "monthly_salary IS NULL OR monthly_salary > 0");
            table.HasCheckConstraint("ck_employees_employment_status_valid", "employment_status IN ('Active', 'Suspended', 'Retired', 'Deactivated')");
            table.HasCheckConstraint("ck_employees_employment_status_source_valid", "employment_status_source IN ('Unknown', 'Modern', 'VerifiedLegacy')");
        });

        builder.HasKey(employee => employee.Id);
        builder.Property(employee => employee.Id).HasColumnName("id");
        builder.Property(employee => employee.LegacyEmployeeId).HasColumnName("legacy_employee_id");
        builder.Property(employee => employee.EmployeeCode).HasColumnName("employee_code").HasMaxLength(50);
        builder.Property(employee => employee.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(employee => employee.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(employee => employee.PhoneNumber).HasColumnName("phone_number").HasMaxLength(50);
        builder.Property(employee => employee.HiredOn).HasColumnName("hired_on");
        builder.Property(employee => employee.MonthlySalary).HasColumnName("monthly_salary").HasPrecision(18, 4);
        builder.Property(employee => employee.Status).HasColumnName("employment_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(EmploymentStatus.Active).IsRequired();
        builder.Property(employee => employee.StatusSource).HasColumnName("employment_status_source").HasConversion<string>().HasMaxLength(20).HasDefaultValue(EmploymentStatusSource.Unknown).IsRequired();
        builder.Property(employee => employee.LegacyIsActive).HasColumnName("legacy_is_active").IsRequired();
        builder.Property(employee => employee.JobId).HasColumnName("job_id");
        builder.Property(employee => employee.UserAccountId).HasColumnName("user_account_id");
        builder.Property(employee => employee.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(employee => employee.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();

        builder.HasIndex(employee => employee.EmployeeCode).IsUnique();
        builder.HasIndex(employee => employee.LegacyEmployeeId).IsUnique().HasFilter("legacy_employee_id IS NOT NULL");
        builder.HasIndex(employee => employee.UserAccountId).IsUnique().HasFilter("user_account_id IS NOT NULL");
        builder.HasIndex(employee => employee.JobId);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(employee => employee.UserAccountId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Job>().WithMany().HasForeignKey(employee => employee.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MonthlySalaryObligationConfiguration : IEntityTypeConfiguration<MonthlySalaryObligation>
{
    public void Configure(EntityTypeBuilder<MonthlySalaryObligation> builder)
    {
        builder.ToTable("monthly_salary_obligations", table =>
        {
            table.HasCheckConstraint("ck_monthly_salary_obligations_month", "month BETWEEN 1 AND 12");
            table.HasCheckConstraint("ck_monthly_salary_obligations_amount", "agreed_amount > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.EmployeeId).HasColumnName("employee_id");
        builder.Property(x => x.Year).HasColumnName("year");
        builder.Property(x => x.Month).HasColumnName("month");
        builder.Property(x => x.AgreedAmount).HasColumnName("agreed_amount").HasPrecision(18, 4);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.HasIndex(x => new { x.EmployeeId, x.Year, x.Month }).IsUnique();
        builder.HasIndex(x => new { x.Year, x.Month, x.EmployeeId }).HasDatabaseName("ix_monthly_salary_obligations_year_month_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalaryPaymentConfiguration : IEntityTypeConfiguration<SalaryPayment>
{
    public void Configure(EntityTypeBuilder<SalaryPayment> builder)
    {
        builder.ToTable("salary_payments", table => table.HasCheckConstraint("ck_salary_payments_amount", "amount > 0"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ObligationId).HasColumnName("obligation_id");
        builder.Property(x => x.FinancialDocumentId).HasColumnName("financial_document_id");
        builder.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 4);
        builder.Property(x => x.PaymentDate).HasColumnName("payment_date");
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(500).IsRequired();
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => x.FinancialDocumentId).IsUnique();
        builder.HasIndex(x => new { x.ObligationId, x.PaymentDate });
        builder.HasOne<MonthlySalaryObligation>().WithMany().HasForeignKey(x => x.ObligationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmaCore.Api.Modules.CashFinancial.Entities.FinancialDocument>().WithMany().HasForeignKey(x => x.FinancialDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}
