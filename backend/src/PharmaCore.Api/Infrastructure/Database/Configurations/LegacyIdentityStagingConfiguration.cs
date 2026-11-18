using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class LegacyIdentityStagingConfiguration : IEntityTypeConfiguration<LegacyIdentityStaging>
{
    public void Configure(EntityTypeBuilder<LegacyIdentityStaging> builder)
    {
        builder.ToTable("legacy_identity_staging", table => table.HasCheckConstraint("ck_legacy_identity_staging_status_valid", "migration_status IN ('PENDING', 'MAPPED', 'REJECTED', 'DEFERRED')"));
        builder.HasKey(item => item.LegacyEmployeeId);
        builder.Property(item => item.LegacyEmployeeId).HasColumnName("legacy_employee_id").ValueGeneratedNever();
        builder.Property(item => item.LegacyUsernamePresent).HasColumnName("legacy_username_present").HasDefaultValue(false).IsRequired();
        builder.Property(item => item.LegacyFlagsJson).HasColumnName("legacy_flags").HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
        builder.Property(item => item.SessionCount).HasColumnName("session_count").HasDefaultValue(0L).IsRequired();
        builder.Property(item => item.FirstSessionAtUtc).HasColumnName("first_session_at_utc");
        builder.Property(item => item.LastSessionAtUtc).HasColumnName("last_session_at_utc");
        builder.Property(item => item.TargetEmployeeId).HasColumnName("target_employee_id");
        builder.Property(item => item.MigrationStatus).HasColumnName("migration_status").HasMaxLength(20).HasDefaultValue("PENDING").IsRequired();
        builder.Property(item => item.MigrationNotes).HasColumnName("migration_notes");
        builder.HasOne<Employee>().WithMany().HasForeignKey(item => item.TargetEmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
