using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.Platform.Entities;

namespace PharmaCore.Api.Infrastructure.Database;

public sealed class PharmaCoreDbContext(DbContextOptions<PharmaCoreDbContext> options) : DbContext(options)
{
    public DbSet<PlatformInstallation> PlatformInstallations => Set<PlatformInstallation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PharmaCoreDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
