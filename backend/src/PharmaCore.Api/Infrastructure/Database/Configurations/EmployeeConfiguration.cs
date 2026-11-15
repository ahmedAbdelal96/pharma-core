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
        });

        builder.HasKey(employee => employee.Id);
        builder.Property(employee => employee.Id).HasColumnName("id");
        builder.Property(employee => employee.LegacyEmployeeId).HasColumnName("legacy_employee_id");
        builder.Property(employee => employee.EmployeeCode).HasColumnName("employee_code").HasMaxLength(50);
        builder.Property(employee => employee.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(employee => employee.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(employee => employee.PhoneNumber).HasColumnName("phone_number").HasMaxLength(50);
        builder.Property(employee => employee.HiredOn).HasColumnName("hired_on");
        builder.Property(employee => employee.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(employee => employee.UserAccountId).HasColumnName("user_account_id");
        builder.Property(employee => employee.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(employee => employee.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();

        builder.HasIndex(employee => employee.EmployeeCode).IsUnique();
        builder.HasIndex(employee => employee.LegacyEmployeeId).IsUnique().HasFilter("legacy_employee_id IS NOT NULL");
        builder.HasIndex(employee => employee.UserAccountId).IsUnique().HasFilter("user_account_id IS NOT NULL");
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(employee => employee.UserAccountId).OnDelete(DeleteBehavior.SetNull);
    }
}
