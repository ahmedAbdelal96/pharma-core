using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Services;

namespace PharmaCore.Api.Infrastructure.Bootstrap;

public static class DatabaseMigrationCommand
{
    public static bool IsRequested(string[] args) => args.Any(item =>
        string.Equals(item, "--apply-migrations", StringComparison.OrdinalIgnoreCase));

    public static async Task ExecuteAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.identity_catalog_seed', 0));", cancellationToken);
            await scope.ServiceProvider.GetRequiredService<IdentityCatalogSeeder>().SeedAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        Console.WriteLine("PharmaCore database setup completed.");
    }
}
