using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Reports.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class UserReportPreferencesConfiguration : IEntityTypeConfiguration<UserReportPreferences>
{
    public void Configure(EntityTypeBuilder<UserReportPreferences> builder)
    {
        builder.ToTable("report_user_preferences");
        builder.HasKey(item => item.UserId);
        builder.Property(item => item.UserId).HasColumnName("user_id");
        builder.Property(item => item.PreferencesJson).HasColumnName("preferences_json").HasColumnType("jsonb").IsRequired();
        builder.Property(item => item.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Property<uint>("xmin").IsRowVersion().ValueGeneratedOnAddOrUpdate();
    }
}
