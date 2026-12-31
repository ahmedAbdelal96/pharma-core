using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class SecurityAuditLogConfiguration : IEntityTypeConfiguration<SecurityAuditLog>
{
    public void Configure(EntityTypeBuilder<SecurityAuditLog> builder)
    {
        builder.ToTable("security_audit_log");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id).HasColumnName("id");
        builder.Property(log => log.EventType).HasColumnName("event_type").HasMaxLength(80).IsRequired();
        builder.Property(log => log.Module).HasColumnName("module").HasMaxLength(50).IsRequired();
        builder.Property(log => log.Action).HasColumnName("action").HasMaxLength(100).IsRequired();
        builder.Property(log => log.ResourceType).HasColumnName("resource_type").HasMaxLength(100);
        builder.Property(log => log.ResourceId).HasColumnName("resource_id").HasMaxLength(150);
        builder.Property(log => log.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(log => log.TargetUserId).HasColumnName("target_user_id");
        builder.Property(log => log.EmployeeId).HasColumnName("employee_id");
        builder.Property(log => log.LegacyEmployeeId).HasColumnName("legacy_employee_id");
        builder.Property(log => log.StoreScopeId).HasColumnName("store_scope_id");
        builder.Property(log => log.SessionId).HasColumnName("session_id");
        builder.Property(log => log.WorkstationName).HasColumnName("workstation_name").HasMaxLength(100);
        builder.Property(log => log.IpAddress).HasColumnName("ip_address").HasMaxLength(50);
        builder.Property(log => log.Result).HasColumnName("result").HasMaxLength(30).IsRequired();
        builder.Property(log => log.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(log => log.BeforeJson).HasColumnName("before_json").HasColumnType("jsonb");
        builder.Property(log => log.AfterJson).HasColumnName("after_json").HasColumnType("jsonb");
        builder.Property(log => log.CorrelationId).HasColumnName("correlation_id").HasMaxLength(100);
        builder.Property(log => log.SourceReference).HasColumnName("source_reference").HasMaxLength(200);
        builder.Property(log => log.SchemaVersion).HasColumnName("schema_version").HasMaxLength(20).HasDefaultValue("1").IsRequired();
        builder.Property(log => log.OccurredAtUtc).HasColumnName("occurred_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.HasIndex(log => log.OccurredAtUtc);
        builder.HasIndex(log => new { log.EventType, log.OccurredAtUtc });
        builder.HasIndex(log => log.ActorUserId);
        builder.HasIndex(log => log.TargetUserId);
        builder.HasIndex(log => new { log.ResourceType, log.ResourceId, log.OccurredAtUtc }).HasDatabaseName("ix_security_audit_logs_resource_occurred");
        builder.HasIndex(log => new { log.Result, log.OccurredAtUtc }).HasDatabaseName("ix_security_audit_logs_result_occurred_r16");
        builder.HasIndex(log => new { log.Module, log.Action, log.OccurredAtUtc }).HasDatabaseName("ix_security_audit_logs_module_action_occurred_r16");
        builder.HasIndex(log => new { log.ActorUserId, log.OccurredAtUtc }).HasDatabaseName("ix_security_audit_logs_actor_occurred_r16");
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(log => log.ActorUserId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(log => log.TargetUserId).OnDelete(DeleteBehavior.SetNull);
    }
}
