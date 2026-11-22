using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.SystemSettings.Entities;

namespace PharmaCore.IntegrationTests;

public sealed class DatabaseFoundationTests
{
    [Fact]
    public async Task Database_foundation_migrates_without_recreating_platform_installation()
    {
        await using var factory = await CreateMigratedFactoryAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();

        Assert.Single(await dbContext.PlatformInstallations.ToListAsync());
        Assert.Empty(await dbContext.Database.GetPendingMigrationsAsync());
        Assert.NotNull(dbContext.Model.FindEntityType(typeof(PharmacyProfile)));
        Assert.NotNull(dbContext.Model.FindEntityType(typeof(UserAccount)));
        Assert.NotNull(dbContext.Model.FindEntityType(typeof(Employee)));
    }

    [Fact]
    public async Task Foundation_relationships_and_assignments_are_persisted()
    {
        await using var factory = await CreateMigratedFactoryAsync();
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            dbContext.UserAccounts.Add(new UserAccount
            {
                Id = userId,
                Username = $"integration-{userId:N}",
                NormalizedUsername = $"INTEGRATION-{userId:N}".ToUpperInvariant(),
                DisplayName = "Integration User"
            });
            dbContext.Roles.Add(new Role
            {
                Id = roleId,
                Code = $"integration-role-{roleId:N}",
                NameEn = "Integration Role",
                NameAr = "دور اختبار"
            });
            dbContext.Permissions.Add(new Permission
            {
                Id = permissionId,
                Code = $"integration.permission.{permissionId:N}",
                NameEn = "Integration Permission",
                NameAr = "صلاحية اختبار",
                Module = "integration"
            });
            dbContext.Employees.Add(new Employee
            {
                Id = employeeId,
                EmployeeCode = $"INT-{employeeId:N}",
                LegacyEmployeeId = 1001,
                NameAr = "موظف الاختبار",
                NameEn = "Integration Employee",
                UserAccountId = userId
            });
            dbContext.UserRoles.Add(new UserRole { UserAccountId = userId, RoleId = roleId });
            dbContext.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = permissionId });

            await dbContext.SaveChangesAsync();

            Assert.Equal(userId, await dbContext.Employees.Where(employee => employee.Id == employeeId).Select(employee => employee.UserAccountId).SingleAsync());
            var persistedEmployee = await dbContext.Employees.SingleAsync(employee => employee.Id == employeeId);
            Assert.Equal(1001, persistedEmployee.LegacyEmployeeId);
            Assert.Equal("موظف الاختبار", persistedEmployee.NameAr);
            Assert.Equal("Integration Employee", persistedEmployee.NameEn);
            Assert.True(await dbContext.UserRoles.AnyAsync(item => item.UserAccountId == userId && item.RoleId == roleId));
            Assert.True(await dbContext.RolePermissions.AnyAsync(item => item.RoleId == roleId && item.PermissionId == permissionId));
        }
        finally
        {
            await DeleteFoundationRowsAsync(factory, userId, roleId, permissionId, employeeId);
        }
    }

    [Fact]
    public async Task Usernames_and_employee_codes_are_database_unique()
    {
        await using var factory = await CreateMigratedFactoryAsync();
        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();
        var normalizedUsername = $"DUPLICATE-{firstUserId:N}";
        var firstEmployeeId = Guid.NewGuid();
        var secondEmployeeId = Guid.NewGuid();
        var employeeCode = $"DUP-{firstEmployeeId:N}";
        const long legacyEmployeeId = 987654;

        try
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                dbContext.UserAccounts.AddRange(
                    new UserAccount
                    {
                        Id = firstUserId,
                        Username = normalizedUsername.ToLowerInvariant(),
                        NormalizedUsername = normalizedUsername,
                        DisplayName = "First User"
                    },
                    new UserAccount
                    {
                        Id = secondUserId,
                        Username = normalizedUsername.ToLowerInvariant(),
                        NormalizedUsername = normalizedUsername,
                        DisplayName = "Second User"
                    });

                await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
            }

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                dbContext.Employees.AddRange(
                    new Employee { Id = firstEmployeeId, EmployeeCode = employeeCode, NameAr = "الموظف الأول" },
                    new Employee { Id = secondEmployeeId, EmployeeCode = employeeCode, NameAr = "الموظف الثاني" });

                await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
            }

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                dbContext.Employees.AddRange(
                    new Employee { Id = Guid.NewGuid(), LegacyEmployeeId = legacyEmployeeId, EmployeeCode = $"LEGACY-{firstEmployeeId:N}", NameAr = "موظف قديم أول" },
                    new Employee { Id = Guid.NewGuid(), LegacyEmployeeId = legacyEmployeeId, EmployeeCode = $"LEGACY-{secondEmployeeId:N}", NameAr = "موظف قديم ثان" });

                await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
            }
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await dbContext.Employees.Where(employee => employee.Id == firstEmployeeId || employee.Id == secondEmployeeId).ExecuteDeleteAsync();
            await dbContext.UserAccounts.Where(account => account.Id == firstUserId || account.Id == secondUserId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Pharmacy_profile_requires_an_existing_installation_and_is_one_per_installation()
    {
        await using var factory = await CreateMigratedFactoryAsync();
        var installationId = Guid.Parse("7bc503d5-85c7-4f3f-b7a4-2d8159b37e4d");
        var profileId = Guid.NewGuid();
        var duplicateProfileId = Guid.NewGuid();

        try
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                await dbContext.ReceiptPrintConfigs.ExecuteDeleteAsync();
                await dbContext.BarcodeLabelConfigs.ExecuteDeleteAsync();
                await dbContext.PharmacyProfiles.ExecuteDeleteAsync();
                dbContext.PharmacyProfiles.Add(new PharmacyProfile
                {
                    Id = profileId,
                    PlatformInstallationId = installationId,
                    NameAr = "صيدلية الاختبار"
                });
                await dbContext.SaveChangesAsync();
            }

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                dbContext.PharmacyProfiles.Add(new PharmacyProfile
                {
                    Id = duplicateProfileId,
                    PlatformInstallationId = installationId,
                    NameAr = "صيدلية مكررة"
                });
                await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
            }
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await dbContext.PharmacyProfiles.Where(profile => profile.Id == profileId || profile.Id == duplicateProfileId).ExecuteDeleteAsync();
        }
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateMigratedFactoryAsync()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")))
        {
            throw Xunit.Sdk.SkipException.ForSkip("Set PHARMACORE_TEST_CONNECTION_STRING to run the PostgreSQL integration test.");
        }

        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await dbContext.Database.MigrateAsync();
        return factory;
    }

    private static async Task DeleteFoundationRowsAsync(
        PharmaCoreWebApplicationFactory factory,
        Guid userId,
        Guid roleId,
        Guid permissionId,
        Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await dbContext.RolePermissions.Where(item => item.RoleId == roleId && item.PermissionId == permissionId).ExecuteDeleteAsync();
        await dbContext.UserRoles.Where(item => item.UserAccountId == userId && item.RoleId == roleId).ExecuteDeleteAsync();
        await dbContext.Employees.Where(employee => employee.Id == employeeId).ExecuteDeleteAsync();
        await dbContext.Permissions.Where(permission => permission.Id == permissionId).ExecuteDeleteAsync();
        await dbContext.Roles.Where(role => role.Id == roleId).ExecuteDeleteAsync();
        await dbContext.UserAccounts.Where(account => account.Id == userId).ExecuteDeleteAsync();
    }
}
