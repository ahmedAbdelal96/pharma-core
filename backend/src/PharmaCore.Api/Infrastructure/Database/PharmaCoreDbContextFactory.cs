using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PharmaCore.Api.Infrastructure.Database;

public sealed class PharmaCoreDbContextFactory : IDesignTimeDbContextFactory<PharmaCoreDbContext>
{
    public PharmaCoreDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_MIGRATION_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=pharmacore_design;Username=postgres;Password=design-time-only";
        var options = new DbContextOptionsBuilder<PharmaCoreDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(PharmaCoreDbContext).Assembly.FullName))
            .Options;
        return new PharmaCoreDbContext(options);
    }
}
