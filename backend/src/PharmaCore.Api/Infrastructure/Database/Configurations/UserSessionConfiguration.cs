using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("user_sessions");
        builder.HasKey(session => session.Id);
        builder.Property(session => session.Id).HasColumnName("id");
        builder.Property(session => session.UserAccountId).HasColumnName("user_account_id");
        builder.Property(session => session.SessionTokenHash).HasColumnName("session_token_hash").HasMaxLength(128).IsRequired();
        builder.Property(session => session.WorkstationName).HasColumnName("workstation_name").HasMaxLength(100);
        builder.Property(session => session.IpAddress).HasColumnName("ip_address").HasMaxLength(50);
        builder.Property(session => session.CreatedAtUtc).HasColumnName("created_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(session => session.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();
        builder.Property(session => session.LastSeenAtUtc).HasColumnName("last_seen_at_utc").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        builder.Property(session => session.RevokedAtUtc).HasColumnName("revoked_at_utc");
        builder.Property(session => session.RevocationReason).HasColumnName("revocation_reason").HasMaxLength(200);
        builder.HasIndex(session => session.SessionTokenHash).IsUnique();
        builder.HasIndex(session => new { session.UserAccountId, session.ExpiresAtUtc });
        builder.HasOne(session => session.UserAccount).WithMany(account => account.Sessions).HasForeignKey(session => session.UserAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}
