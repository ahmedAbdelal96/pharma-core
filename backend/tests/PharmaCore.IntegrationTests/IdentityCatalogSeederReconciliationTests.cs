using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>
/// The catalog seeder must reconcile existing databases, not only add to them:
/// a permission withdrawn from a system role (sales.return.others from
/// MANAGER) or from the catalog entirely must stop granting access after the
/// next seed/migration run, and a disabled role must grant nothing.
/// Runs only against a verified disposable pharmacore_test_* database.
/// </summary>
public sealed class IdentityCatalogSeederReconciliationTests
{
    [Fact]
    public async Task Seeder_removes_withdrawn_role_permission_and_deactivates_stale_permission()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")))
        {
            throw Xunit.Sdk.SkipException.ForSkip("Set PHARMACORE_TEST_CONNECTION_STRING to run the PostgreSQL integration test.");
        }

        // Direct DbContext (no web host): this test exercises the seeder and
        // permission resolver against real PostgreSQL only.
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!.TrimEnd(';')
            + ";Application Name=PharmaCoreIntegrationTests";
        var options = new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options;
        await using var db = new PharmaCoreDbContext(options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        var seeder = new IdentityCatalogSeeder(db);
        await seeder.SeedAsync();

        var manager = await db.Roles.SingleAsync(item => item.Code == "MANAGER");
        var returnOthers = await db.Permissions.SingleAsync(item => item.Code == "sales.return.others");
        Assert.False(await db.RolePermissions.AnyAsync(item => item.RoleId == manager.Id && item.PermissionId == returnOthers.Id));

        // Simulate a database seeded before the catalog withdrew the grant,
        // plus a permission that no longer exists in the catalog at all.
        var now = DateTimeOffset.UtcNow;
        var stale = new Permission
        {
            Id = Guid.NewGuid(),
            Code = "legacy.withdrawn.permission",
            NameEn = "legacy.withdrawn.permission",
            NameAr = "صلاحية مسحوبة",
            Module = "legacy",
            Sensitivity = PermissionSensitivity.High,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Permissions.Add(stale);
        db.RolePermissions.Add(new RolePermission { RoleId = manager.Id, PermissionId = returnOthers.Id, GrantedAtUtc = now });
        db.RolePermissions.Add(new RolePermission { RoleId = manager.Id, PermissionId = stale.Id, GrantedAtUtc = now });
        var username = $"seeder-reconcile-{Guid.NewGuid():N}";
        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Username = username,
            NormalizedUsername = username.ToUpperInvariant(),
            DisplayName = "مستخدم اختبار مطابقة الكتالوج",
            Status = AccountStatus.Active,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.UserAccounts.Add(user);
        db.UserRoles.Add(new UserRole { UserAccountId = user.Id, RoleId = manager.Id, AssignedAtUtc = now });
        await db.SaveChangesAsync();

        var permissionService = new PermissionService(db);
        var before = await permissionService.ResolveEffectivePermissionsAsync(user.Id);
        Assert.Contains("sales.return.others", before);
        Assert.Contains("legacy.withdrawn.permission", before);

        await seeder.SeedAsync();
        db.ChangeTracker.Clear();

        Assert.False(await db.RolePermissions.AnyAsync(item => item.RoleId == manager.Id && item.PermissionId == returnOthers.Id));
        Assert.False(await db.RolePermissions.AnyAsync(item => item.RoleId == manager.Id && item.PermissionId == stale.Id));
        Assert.False((await db.Permissions.SingleAsync(item => item.Id == stale.Id)).IsActive);
        var after = await permissionService.ResolveEffectivePermissionsAsync(user.Id);
        Assert.DoesNotContain("sales.return.others", after);
        Assert.DoesNotContain("legacy.withdrawn.permission", after);
        Assert.Contains("sales.return", after);

        // A disabled role grants nothing, even though its links still exist.
        var trackedManager = await db.Roles.SingleAsync(item => item.Code == "MANAGER");
        trackedManager.IsActive = false;
        await db.SaveChangesAsync();
        var disabled = await permissionService.ResolveEffectivePermissionsAsync(user.Id);
        Assert.DoesNotContain("sales.return", disabled);

        // Restore catalog state for any later test sharing this database.
        await seeder.SeedAsync();
    }
}
