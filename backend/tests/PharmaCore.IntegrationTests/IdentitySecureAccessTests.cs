using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class IdentitySecureAccessTests
{
    [Fact]
    public async Task Bootstrap_login_password_change_direct_override_and_logout_are_enforced()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")))
        {
            throw Xunit.Sdk.SkipException.ForSkip("Set PHARMACORE_TEST_CONNECTION_STRING to run the PostgreSQL integration test.");
        }

        await using var factory = new PharmaCoreWebApplicationFactory();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await db.Database.MigrateAsync();
            await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        }

        const string ownerPassword = "Owner1234!";
        Guid ownerId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var bootstrap = scope.ServiceProvider.GetRequiredService<IBootstrapService>();
            var result = await bootstrap.BootstrapAsync(new BootstrapRequest("owner", "مالك الاختبار", ownerPassword));
            ownerId = result.UserId;
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var bootstrap = scope.ServiceProvider.GetRequiredService<IBootstrapService>();
            await Assert.ThrowsAsync<ApplicationConflictException>(() => bootstrap.BootstrapAsync(new BootstrapRequest("second", "محاولة ثانية", "Second1234!")));
        }

        using var ownerClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var ownerLogin = await ownerClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", ownerPassword));
        Assert.True(ownerLogin.IsSuccessStatusCode, await ownerLogin.Content.ReadAsStringAsync());
        var ownerLoginPayload = await ownerLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(ownerLoginPayload);
        Assert.True(ownerLoginPayload.MustChangePassword);

        using (var blocked = await ownerClient.GetAsync("/api/users"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        }

        using (var changed = await ownerClient.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(ownerPassword, "Owner1234!New", "Owner1234!New")))
        {
            Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());
        }

        var create = await ownerClient.PostAsJsonAsync("/api/users", new CreateUserRequest("cashier", "كاشير الاختبار"));
        Assert.True(create.StatusCode == HttpStatusCode.Created, await create.Content.ReadAsStringAsync());
        var created = await create.Content.ReadFromJsonAsync<CreateUserResult>();
        Assert.NotNull(created);

        var catalog = await ownerClient.GetFromJsonAsync<IReadOnlyList<PermissionResponse>>("/api/roles/permissions");
        var viewUsersPermission = Assert.Single(catalog!, item => item.Code == "identity.users.view");
        var grant = await ownerClient.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(true, "اختبار منح مباشر"));
        Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);

        using var cashierClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var cashierLogin = await cashierClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("cashier", created.TemporaryPassword));
        Assert.Equal(HttpStatusCode.OK, cashierLogin.StatusCode);
        var cashierChange = await cashierClient.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(created.TemporaryPassword, "Cashier1234!New", "Cashier1234!New"));
        Assert.Equal(HttpStatusCode.OK, cashierChange.StatusCode);

        using (var allowed = await cashierClient.GetAsync("/api/users"))
        {
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        var deny = await ownerClient.PutAsJsonAsync($"/api/users/{created.User.Id}/permissions/{viewUsersPermission.Id}", new SetPermissionOverrideRequest(false, "اختبار منع مباشر"));
        Assert.Equal(HttpStatusCode.NoContent, deny.StatusCode);
        using (var denied = await cashierClient.GetAsync("/api/users"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        var logout = await cashierClient.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using (var replay = await cashierClient.GetAsync("/api/auth/me"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "LOGIN_SUCCESS" && item.TargetUserId == null));
            Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "PASSWORD_CHANGED" && item.ActorUserId == ownerId));
            Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "PERMISSION_CHANGED" && item.TargetUserId == created!.User.Id));
            Assert.DoesNotContain(await db.SecurityAuditLogs.Select(item => item.BeforeJson).ToListAsync(), value => value != null && value.Contains("Password", StringComparison.OrdinalIgnoreCase));
        }
    }
}
