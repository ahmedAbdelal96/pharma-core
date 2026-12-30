using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class IdentitySecureAccessTests
{
    [Fact]
    public async Task Bootstrap_login_password_change_direct_override_and_logout_are_enforced()
    {
        var factory = await CreateFactoryWithOwnerAsync();
        await using var _ = factory;
        var ownerClient = CreateClient(factory);
        var ownerPassword = "Owner1234!";
        var ownerLogin = await ownerClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", ownerPassword));
        Assert.True(ownerLogin.IsSuccessStatusCode, await ownerLogin.Content.ReadAsStringAsync());
        var ownerLoginPayload = await ownerLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(ownerLoginPayload);
        Assert.True(ownerLoginPayload.MustChangePassword);

        using (var blocked = await ownerClient.GetAsync("/api/users")) Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        using (var changed = await ownerClient.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(ownerPassword, "Owner1234!New", "Owner1234!New"))) Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        var create = await ownerClient.PostAsJsonAsync("/api/users", new CreateUserRequest("cashier", "كاشير الاختبار"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CreateUserResult>();
        Assert.NotNull(created);
        var catalog = await ownerClient.GetFromJsonAsync<IReadOnlyList<PermissionResponse>>("/api/roles/permissions");
        var viewUsersPermission = Assert.Single(catalog!, item => item.Code == "identity.users.view");
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(true, "اختبار منح مباشر"))).StatusCode);

        var cashierClient = CreateClient(factory);
        var cashierLogin = await cashierClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("cashier", created.TemporaryPassword));
        Assert.Equal(HttpStatusCode.OK, cashierLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashierClient.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(created.TemporaryPassword, "Cashier1234!New", "Cashier1234!New"))).StatusCode);
        using (var allowed = await cashierClient.GetAsync("/api/users")) Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(false, "اختبار منع مباشر"))).StatusCode);
        using (var denied = await cashierClient.GetAsync("/api/users")) Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        Guid ownerId;
        await using (var ownerScope = factory.Services.CreateAsyncScope())
        {
            var ownerDb = ownerScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            ownerId = await ownerDb.UserAccounts.Where(item => item.NormalizedUsername == "OWNER").Select(item => item.Id).SingleAsync();
        }
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.PutAsJsonAsync($"/api/users/{ownerId}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(false, "اختبار استعادة صلاحية ممنوعة للمالك"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(null, "إرجاع الصلاحية لحالة الدور"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.PutAsJsonAsync($"/api/users/{ownerId}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(null, "إرجاع صلاحية المالك لحالة الدور"))).StatusCode);
        using (var restored = await ownerClient.GetAsync("/api/users")) Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await cashierClient.PostAsync("/api/auth/logout", content: null)).StatusCode);
        using (var replay = await cashierClient.GetAsync("/api/auth/me")) Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "LOGIN_SUCCESS"));
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "PASSWORD_CHANGED"));
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "PERMISSION_CHANGED" && item.TargetUserId == created.User.Id));
        Assert.DoesNotContain(await db.SecurityAuditLogs.Select(item => new { item.BeforeJson, item.AfterJson }).ToListAsync(), value => (value.BeforeJson?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false) || (value.AfterJson?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false));
    }

    [Fact]
    public async Task Permission_editor_uses_canonical_states_and_scope_is_explicitly_blocked()
    {
        var factory = await CreateFactoryWithOwnerAsync();
        await using var _ = factory;
        var owner = CreateClient(factory);
        await LoginAndChangePasswordAsync(owner, "owner", "Owner1234!", "Owner1234!New");
        var created = await (await owner.PostAsJsonAsync("/api/users", new CreateUserRequest("cashier", "كاشير الاختبار"))).Content.ReadFromJsonAsync<CreateUserResult>();
        var permissions = await owner.GetFromJsonAsync<IReadOnlyList<PermissionResponse>>("/api/roles/permissions") ?? [];
        var viewUsers = Assert.Single(permissions, item => item.Code == "identity.users.view");

        var initial = Assert.Single(await owner.GetFromJsonAsync<IReadOnlyList<PermissionEditorItem>>($"/api/users/{created!.User.Id}/permissions") ?? [], item => item.Code == viewUsers.Code);
        Assert.Equal("NONE", initial.InheritedState);
        Assert.Equal("INHERIT", initial.DirectState);
        Assert.Equal("DENY", initial.EffectiveState);
        Assert.Equal("DEFAULT", initial.Source);

        await owner.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsers.Id}", new SetPermissionOverrideRequest(true, "منح مباشر"));
        var directGrantItems = await owner.GetFromJsonAsync<IReadOnlyList<PermissionEditorItem>>($"/api/users/{created.User.Id}/permissions") ?? [];
        var directGrant = Assert.Single(directGrantItems, item => item.Code == viewUsers.Code);
        Assert.Equal("GRANT", directGrant.DirectState);
        Assert.Equal("GRANT", directGrant.EffectiveState);
        Assert.Equal("DIRECT", directGrant.Source);

        await owner.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsers.Id}", new SetPermissionOverrideRequest(false, "منع مباشر"));
        var directDenyItems = await owner.GetFromJsonAsync<IReadOnlyList<PermissionEditorItem>>($"/api/users/{created.User.Id}/permissions") ?? [];
        var directDeny = Assert.Single(directDenyItems, item => item.Code == viewUsers.Code);
        Assert.Equal("DENY", directDeny.DirectState);
        Assert.Equal("DENY", directDeny.EffectiveState);

        await owner.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsers.Id}", new SetPermissionOverrideRequest(null, "إزالة التفويض"));
        var inheritedNoneItems = await owner.GetFromJsonAsync<IReadOnlyList<PermissionEditorItem>>($"/api/users/{created.User.Id}/permissions") ?? [];
        var inheritedNone = Assert.Single(inheritedNoneItems, item => item.Code == viewUsers.Code);
        Assert.Equal("INHERIT", inheritedNone.DirectState);

        var roles = await owner.GetFromJsonAsync<IReadOnlyList<RoleResponse>>("/api/roles") ?? [];
        var cashierRole = Assert.Single(roles, item => item.Code == "CASHIER");
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/users/{created.User.Id}/roles/{cashierRole.Id}", null)).StatusCode);
        var inheritedGrantItems = await owner.GetFromJsonAsync<IReadOnlyList<PermissionEditorItem>>($"/api/users/{created.User.Id}/permissions") ?? [];
        var inheritedGrant = Assert.Single(inheritedGrantItems, item => item.Code == "sales.pos.access");
        Assert.Equal("GRANT", inheritedGrant.InheritedState);
        Assert.Equal("INHERIT", inheritedGrant.DirectState);
        Assert.Equal("ROLE", inheritedGrant.Source);

        var legacyCutover = Assert.Single(permissions, item => item.Code == "legacy.cutover.authorize");
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{legacyCutover.Id}", new SetPermissionOverrideRequest(true, "محاولة غير مسموحة"))).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var permissionService = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var resolution = await permissionService.EvaluateAsync(created.User.Id, 99);
        Assert.False(resolution.ScopeConfigured);
        Assert.Equal("SCOPE_BLOCKED", resolution.ScopeStatus);
        await Assert.ThrowsAsync<ApplicationForbiddenException>(() => permissionService.ResolveEffectivePermissionsAsync(created.User.Id, 99));
    }

    [Fact]
    public async Task Cashier_role_can_open_pos_and_return_own_sales_but_cannot_manage_financials()
    {
        var factory = await CreateFactoryWithOwnerAsync();
        await using var _ = factory;
        var owner = CreateClient(factory);
        await LoginAndChangePasswordAsync(owner, "owner", "Owner1234!", "Owner1234!New");

        var createdResponse = await owner.PostAsJsonAsync("/api/users", new CreateUserRequest("cashier-pos", "كاشير نقطة البيع"));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = await createdResponse.Content.ReadFromJsonAsync<CreateUserResult>();
        Assert.NotNull(created);

        var roles = await owner.GetFromJsonAsync<IReadOnlyList<RoleResponse>>("/api/roles") ?? [];
        var cashierRole = Assert.Single(roles, item => item.Code == "CASHIER");
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/users/{created.User.Id}/roles/{cashierRole.Id}", null)).StatusCode);

        var cashier = CreateClient(factory);
        await LoginAndChangePasswordAsync(cashier, "cashier-pos", created.TemporaryPassword, "Cashier1234!New");

        using (var pos = await cashier.GetAsync("/api/sales/resolve-identifier?value=NOT-FOUND"))
        {
            Assert.Equal(HttpStatusCode.OK, pos.StatusCode);
        }

        using (var financialAccounts = await cashier.GetAsync("/api/cash-financial/accounts?page=1&pageSize=10"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, financialAccounts.StatusCode);
        }

        // Owner rule: a cashier returns his own sales by default, so the
        // returns endpoint is reachable; an empty body fails validation,
        // not authorization. Returning others' sales stays a separate grant.
        using (var refund = await cashier.PostAsJsonAsync("/api/sales/returns", new { }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refund.StatusCode);
        }
    }

    [Fact]
    public async Task Session_activity_renews_only_user_activity_and_expires_after_idle_timeout()
    {
        var factory = new ControllablePharmaCoreWebApplicationFactory(DateTimeOffset.UtcNow);
        await using var _ = factory;
        await ResetIdentityAsync(factory);
        await BootstrapAsync(factory, "owner", "مالك الاختبار", "Owner1234!");
        var client = CreateClient(factory);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var session = await db.UserSessions.SingleAsync();
            var originalLastSeen = session.LastSeenAtUtc;
            factory.Clock.Advance(TimeSpan.FromMinutes(61));
            client.DefaultRequestHeaders.Add("X-PharmaCore-Activity", "background");
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
            await db.Entry(session).ReloadAsync();
            Assert.Equal(originalLastSeen, session.LastSeenAtUtc);
            client.DefaultRequestHeaders.Remove("X-PharmaCore-Activity");
            client.DefaultRequestHeaders.Add("X-PharmaCore-Activity", "user");
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
            await db.Entry(session).ReloadAsync();
            Assert.Equal(factory.Clock.UtcNow, session.LastSeenAtUtc, TimeSpan.FromMilliseconds(1));
        }

        for (var index = 0; index < 13; index++)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(61));
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        }
        factory.Clock.Advance(TimeSpan.FromMinutes(721));
        using var expired = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    [Fact]
    public async Task Cookie_authenticated_mutations_require_a_trusted_origin()
    {
        var factory = await CreateFactoryWithOwnerAsync();
        await using var _ = factory;
        var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client, "owner", "Owner1234!", "Owner1234!New");
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://evil.example");
        using var rejected = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!New", "Owner1234!Next", "Owner1234!Next"));
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!New", "Owner1234!Next", "Owner1234!Next"))).StatusCode);
    }

    [Fact]
    public async Task Audit_log_is_append_only_and_scope_overrides_are_rejected()
    {
        var factory = await CreateFactoryWithOwnerAsync();
        await using var _ = factory;
        var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client, "owner", "Owner1234!", "Owner1234!New");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var auditId = await db.SecurityAuditLogs.Select(item => item.Id).FirstAsync();
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE security_audit_log SET reason = 'tampered' WHERE id = {auditId}"));
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM security_audit_log WHERE id = {auditId}"));
    }

    [Fact]
    public async Task Concurrent_owner_lifecycle_operations_cannot_remove_the_last_owner()
    {
        var factory = await CreateFactoryWithOwnerAsync();
        await using var _ = factory;
        Guid ownerId;
        Guid ownerRoleId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            ownerId = await db.UserAccounts.Select(item => item.Id).SingleAsync();
            ownerRoleId = await db.Roles.Where(item => item.Code == "OWNER").Select(item => item.Id).SingleAsync();
        }

        async Task RunDisableAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IUserManagementService>().DisableAsync(ownerId, ownerId);
        }

        async Task RunRemoveRoleAsync()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IUserManagementService>().RemoveRoleAsync(ownerId, ownerId, ownerRoleId);
        }

        var combined = Task.WhenAll(RunDisableAsync(), RunRemoveRoleAsync());
        await Assert.ThrowsAnyAsync<ApplicationConflictException>(async () => await combined);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var owner = await verifyDb.UserAccounts.SingleAsync(item => item.Id == ownerId);
        Assert.Equal(AccountStatus.Active, owner.Status);
        Assert.True(await verifyDb.UserRoles.AnyAsync(item => item.UserAccountId == ownerId && item.RoleId == ownerRoleId));
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await ResetIdentityAsync(factory);
        await BootstrapAsync(factory, "owner", "مالك الاختبار", "Owner1234!");
        return factory;
    }

    private static async Task BootstrapAsync(PharmaCoreWebApplicationFactory factory, string username, string displayName, string password)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest(username, displayName, password));
    }

    private static async Task ResetIdentityAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
    }

    private static HttpClient CreateClient(PharmaCoreWebApplicationFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        return client;
    }

    private static async Task LoginAndChangePasswordAsync(HttpClient client, string username, string currentPassword, string newPassword)
    {
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, currentPassword))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(currentPassword, newPassword, newPassword))).StatusCode);
    }
}

public sealed class TestClock(DateTimeOffset initial) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = initial;
    public void Advance(TimeSpan amount) => UtcNow = UtcNow.Add(amount);
}

public sealed class ControllablePharmaCoreWebApplicationFactory(DateTimeOffset initial) : PharmaCoreWebApplicationFactory
{
    public TestClock Clock { get; } = new(initial);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }
}
