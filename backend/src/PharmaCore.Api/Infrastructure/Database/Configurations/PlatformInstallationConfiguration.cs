using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PharmaCore.Api.Modules.Platform.Entities;

namespace PharmaCore.Api.Infrastructure.Database.Configurations;

public sealed class PlatformInstallationConfiguration : IEntityTypeConfiguration<PlatformInstallation>
{
    public void Configure(EntityTypeBuilder<PlatformInstallation> builder)
    {
        builder.ToTable("platform_installations");
        builder.HasKey(installation => installation.Id);
        builder.Property(installation => installation.ProductName).HasMaxLength(100).IsRequired();
        builder.Property(installation => installation.EnvironmentName).HasMaxLength(50).IsRequired();
        builder.Property(installation => installation.CreatedAtUtc).IsRequired();
        builder.HasData(new PlatformInstallation
        {
            Id = Guid.Parse("7bc503d5-85c7-4f3f-b7a4-2d8159b37e4d"),
            ProductName = "PharmaCore",
            EnvironmentName = "Development",
            CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        });
    }
}
