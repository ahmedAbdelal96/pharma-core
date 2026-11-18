using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UserPermissionOverrideConfiguration : IEntityTypeConfiguration<UserPermissionOverride>
{
    public void Configure(EntityTypeBuilder<UserPermissionOverride> builder)
    {
        builder.ToTable("user_permission_overrides", table =>
        {
            table.HasCheckConstraint("ck_user_permission_overrides_reason_non_empty", "reason IS NULL OR btrim(reason) <> ''");
            table.HasCheckConstraint("ck_user_permission_overrides_scope_not_configured", "scope_store_id IS NULL");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id");
        builder.Property(item => item.UserAccountId).HasColumnName("user_account_id");
        builder.Property(item => item.PermissionId).HasColumnName("permission_id");
        builder.Property(item => item.IsGranted).HasColumnName("is_granted").IsRequired();
        builder.Property(item => item.ScopeStoreId).HasColumnName("scope_store_id");
        builder.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(item => item.GrantedAtUtc).HasColumnName("granted_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(item => item.GrantedByUserId).HasColumnName("granted_by_user_id");
        builder.HasIndex(item => new { item.UserAccountId, item.PermissionId }).IsUnique();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(item => item.UserAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Permission>().WithMany().HasForeignKey(item => item.PermissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(item => item.GrantedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
