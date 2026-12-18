using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Services;

namespace PharmaCore.Api.Infrastructure.Bootstrap;

/// <summary>Repairs only the permission catalog and owner assignment on an explicitly disposable browser-test database.</summary>
public static class DisposableTestProvisioningCommand
{
    public static bool IsRequested(string[] args) => args.Any(value => string.Equals(value, "--provision-disposable-test-owner", StringComparison.OrdinalIgnoreCase));
    public static bool IsMigrationRequested(string[] args) => args.Any(value => string.Equals(value, "--migrate-disposable-test-db", StringComparison.OrdinalIgnoreCase));

    public static async Task MigrateAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        EnsureDisposableTarget(db);
        await db.Database.MigrateAsync();
        Console.WriteLine("DISPOSABLE_TEST_MIGRATIONS=READY");
    }

    public static async Task ExecuteAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        EnsureDisposableTarget(db);
        await db.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentityCatalogSeeder>().SeedAsync();
        var owner = await db.UserAccounts.SingleOrDefaultAsync(item => item.NormalizedUsername == "OWNER" && item.Status == AccountStatus.Active)
            ?? throw new InvalidOperationException("An active owner account is required; bootstrap it on this disposable test database first.");
        var ownerRole = await db.Roles.SingleAsync(item => item.Code == "OWNER" && item.IsActive);
        if (!await db.UserRoles.AnyAsync(item => item.UserAccountId == owner.Id && item.RoleId == ownerRole.Id))
            db.UserRoles.Add(new UserRole { UserAccountId = owner.Id, RoleId = ownerRole.Id, AssignedAtUtc = DateTimeOffset.UtcNow, AssignedByUserId = owner.Id });
        var costReview = await db.Permissions.SingleAsync(item => item.Code == "inventory.cost.review" && item.IsActive);
        if (!await db.RolePermissions.AnyAsync(item => item.RoleId == ownerRole.Id && item.PermissionId == costReview.Id))
            throw new InvalidOperationException("The OWNER role is missing inventory.cost.review after catalog provisioning.");
        await db.SaveChangesAsync();
        Console.WriteLine("DISPOSABLE_TEST_OWNER=READY");
    }

    private static void EnsureDisposableTarget(PharmaCoreDbContext db)
    {
        var connectionString = db.Database.GetConnectionString() ?? throw new InvalidOperationException("PharmaCore connection is not configured.");
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.Database) || !builder.Database.StartsWith("pharmacore_test_", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Disposable test setup is restricted to pharmacore_test_* databases.");
    }
}
