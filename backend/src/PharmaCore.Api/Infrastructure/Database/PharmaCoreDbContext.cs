using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Platform.Entities;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.Api.Infrastructure.Database;

public sealed class PharmaCoreDbContext(DbContextOptions<PharmaCoreDbContext> options) : DbContext(options)
{
    public DbSet<PlatformInstallation> PlatformInstallations => Set<PlatformInstallation>();

    public DbSet<PharmacyProfile> PharmacyProfiles => Set<PharmacyProfile>();

    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<Employee> Employees => Set<Employee>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PharmaCoreDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
