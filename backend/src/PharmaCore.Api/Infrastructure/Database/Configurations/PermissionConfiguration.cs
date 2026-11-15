using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permissions", table =>
        {
            table.HasCheckConstraint("ck_permissions_code_non_empty", "btrim(code) <> ''");
            table.HasCheckConstraint("ck_permissions_name_non_empty", "btrim(name) <> ''");
        });

        builder.HasKey(permission => permission.Id);
        builder.Property(permission => permission.Id).HasColumnName("id");
        builder.Property(permission => permission.Code).HasColumnName("code").HasMaxLength(150).IsRequired();
        builder.Property(permission => permission.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(permission => permission.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(permission => permission.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(permission => permission.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(permission => permission.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();

        builder.HasIndex(permission => permission.Code).IsUnique();
    }
}
