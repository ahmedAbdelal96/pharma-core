using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace PharmaCore.Api.Infrastructure.Database;

public sealed class PharmaCoreDbContextFactory : IDesignTimeDbContextFactory<PharmaCoreDbContext>
{
    public PharmaCoreDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_MIGRATION_CONNECTION_STRING")
            ?? LoadDevelopmentConnectionString();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "A PostgreSQL connection is required. Configure ConnectionStrings:PharmaCore in appsettings.Development.json or set PHARMACORE_MIGRATION_CONNECTION_STRING.");
        }
        var options = new DbContextOptionsBuilder<PharmaCoreDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(PharmaCoreDbContext).Assembly.FullName))
            .Options;
        return new PharmaCoreDbContext(options);
    }

    private static string? LoadDevelopmentConnectionString()
    {
        var candidates = new[]
        {
            Directory.GetCurrentDirectory(),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "backend", "src", "PharmaCore.Api")),
            AppContext.BaseDirectory
        };

        var basePath = candidates.FirstOrDefault(path => File.Exists(Path.Combine(path, "appsettings.json")));
        if (basePath is null) return null;

        return new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build()
            .GetConnectionString("PharmaCore");
    }
}
