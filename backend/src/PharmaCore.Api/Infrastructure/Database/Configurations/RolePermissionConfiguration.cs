using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions");
        builder.HasKey(rolePermission => new { rolePermission.RoleId, rolePermission.PermissionId });
        builder.Property(rolePermission => rolePermission.RoleId).HasColumnName("role_id");
        builder.Property(rolePermission => rolePermission.PermissionId).HasColumnName("permission_id");
        builder.Property(rolePermission => rolePermission.GrantedAtUtc).HasColumnName("granted_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(rolePermission => rolePermission.GrantedByUserId).HasColumnName("granted_by_user_id");

        builder.HasOne<Role>().WithMany().HasForeignKey(rolePermission => rolePermission.RoleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Permission>().WithMany().HasForeignKey(rolePermission => rolePermission.PermissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(rolePermission => rolePermission.GrantedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}
