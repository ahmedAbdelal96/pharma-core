using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Employees.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.ToTable("employee_jobs", table =>
        {
            table.HasCheckConstraint("ck_employee_jobs_code_non_empty", "btrim(code) <> ''");
            table.HasCheckConstraint("ck_employee_jobs_name_ar_non_empty", "name_ar IS NULL OR btrim(name_ar) <> ''");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.LegacyJobId).HasColumnName("legacy_job_id");
        builder.Property(item => item.Code).HasColumnName("code").HasMaxLength(50).IsRequired();
        builder.Property(item => item.NameAr).HasColumnName("name_ar").HasMaxLength(200);
        builder.Property(item => item.NameEn).HasColumnName("name_en").HasMaxLength(200);
        builder.Property(item => item.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
        builder.HasIndex(item => item.Code).IsUnique();
        builder.HasIndex(item => item.LegacyJobId).IsUnique().HasFilter("legacy_job_id IS NOT NULL");
    }
}
