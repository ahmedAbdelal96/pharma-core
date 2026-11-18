using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("user_roles");
        builder.HasKey(userRole => new { userRole.UserAccountId, userRole.RoleId });
        builder.Property(userRole => userRole.UserAccountId).HasColumnName("user_account_id");
        builder.Property(userRole => userRole.RoleId).HasColumnName("role_id");
        builder.Property(userRole => userRole.AssignedAtUtc).HasColumnName("assigned_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(userRole => userRole.AssignedByUserId).HasColumnName("assigned_by_user_id");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(userRole => userRole.UserAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Role>().WithMany().HasForeignKey(userRole => userRole.RoleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(userRole => userRole.AssignedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}
