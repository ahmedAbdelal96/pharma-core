using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UserCredentialConfiguration : IEntityTypeConfiguration<UserCredential>
{
    public void Configure(EntityTypeBuilder<UserCredential> builder)
    {
        builder.ToTable("user_credentials", table => table.HasCheckConstraint("ck_user_credentials_algorithm_non_empty", "btrim(algorithm) <> ''"));
        builder.HasKey(credential => credential.Id);
        builder.Property(credential => credential.Id).HasColumnName("id");
        builder.Property(credential => credential.UserAccountId).HasColumnName("user_account_id");
        builder.Property(credential => credential.PasswordHash).HasColumnName("password_hash").HasMaxLength(500).IsRequired();
        builder.Property(credential => credential.Algorithm).HasColumnName("algorithm").HasMaxLength(100).IsRequired();
        builder.Property(credential => credential.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(credential => credential.LastChangedAtUtc).HasColumnName("last_changed_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(credential => credential.MustChangeOnNextLogin).HasColumnName("must_change_on_next_login").HasDefaultValue(false).IsRequired();
        builder.HasIndex(credential => credential.UserAccountId).IsUnique();
        builder.HasOne(credential => credential.UserAccount).WithOne(account => account.Credential).HasForeignKey<UserCredential>(credential => credential.UserAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}
