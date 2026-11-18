using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles", table =>
        {
            table.HasCheckConstraint("ck_roles_code_non_empty", "btrim(code) <> ''");
            table.HasCheckConstraint("ck_roles_name_non_empty", "btrim(name_en) <> ''");
            table.HasCheckConstraint("ck_roles_name_ar_non_empty", "btrim(name_ar) <> ''");
        });

        builder.HasKey(role => role.Id);
        builder.Property(role => role.Id).HasColumnName("id");
        builder.Property(role => role.Code).HasColumnName("code").HasMaxLength(100).IsRequired();
        builder.Property(role => role.NameEn).HasColumnName("name_en").HasMaxLength(200).IsRequired();
        builder.Property(role => role.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(role => role.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(role => role.IsSystemRole).HasColumnName("is_system_role").HasDefaultValue(false).IsRequired();
        builder.Property(role => role.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(role => role.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(role => role.UpdatedAtUtc).HasColumnName("updated_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();

        builder.HasIndex(role => role.Code).IsUnique();
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
