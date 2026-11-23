using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class EmployeesAcceptanceTests
{
    [Fact]
    public async Task Employee_list_and_detail_return_real_xmin_and_edit_preserves_omitted_fields()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var create = await client.PostAsJsonAsync("/api/employees", new
        {
            nameAr = "موظف اختبار الترحيل",
            employeeCode = "INT-EMP-001",
            phoneNumber = "01012345678",
            hiredOn = "2024-05-12"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var employeeId = created.GetProperty("id").GetGuid();
        var token = created.GetProperty("concurrencyToken").GetUInt32();
        Assert.True(token > 0);
        Assert.Equal("Modern", created.GetProperty("statusSource").GetString());

        var list = await client.GetFromJsonAsync<JsonElement>("/api/employees?page=1&pageSize=25");
        var listed = list.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == employeeId);
        Assert.True(listed.GetProperty("concurrencyToken").GetUInt32() > 0);

        var update = await client.PutAsJsonAsync($"/api/employees/{employeeId}", new
        {
            nameAr = "موظف اختبار الترحيل بعد التعديل",
            employeeCode = "INT-EMP-001",
            concurrencyToken = token
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("01012345678", updated.GetProperty("phoneNumber").GetString());
        Assert.Equal("2024-05-12", updated.GetProperty("hiredOn").GetString());

        var clearPhone = await client.PutAsJsonAsync($"/api/employees/{employeeId}", new
        {
            nameAr = "موظف اختبار الترحيل بعد المسح",
            employeeCode = "INT-EMP-001",
            phoneNumber = (string?)null,
            concurrencyToken = updated.GetProperty("concurrencyToken").GetUInt32()
        });
        Assert.Equal(HttpStatusCode.OK, clearPhone.StatusCode);
        var cleared = await clearPhone.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("phoneNumber").ValueKind);
    }

    [Fact]
    public async Task Stale_employee_update_is_rejected_and_account_lookup_is_bounded()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/employees", new { nameAr = "موظف اختبار التعارض", employeeCode = "INT-EMP-002" });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        var token = created.GetProperty("concurrencyToken").GetUInt32();

        var first = await client.PutAsJsonAsync($"/api/employees/{id}", new { nameAr = "التعديل الأول", employeeCode = "INT-EMP-002", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var current = await first.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await client.PutAsJsonAsync($"/api/employees/{id}", new { nameAr = "تعديل قديم", employeeCode = "INT-EMP-002", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.True(current.GetProperty("concurrencyToken").GetUInt32() > token);

        var accounts = await client.GetFromJsonAsync<JsonElement>("/api/employees/accounts?page=1&pageSize=1");
        Assert.True(accounts.GetProperty("items").GetArrayLength() <= 1);
        Assert.Equal(1, accounts.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Suspending_an_employee_cannot_remove_the_last_owner_account()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/employees", new { nameAr = "موظف مالك الاختبار", employeeCode = "INT-EMP-003" });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var employeeId = created.GetProperty("id").GetGuid();
        var ownerId = await GetOwnerIdAsync(factory);

        var missingReason = await client.PostAsJsonAsync($"/api/employees/{employeeId}/account", new { userAccountId = ownerId, reason = "" });
        Assert.Equal(HttpStatusCode.BadRequest, missingReason.StatusCode);
        var link = await client.PostAsJsonAsync($"/api/employees/{employeeId}/account", new { userAccountId = ownerId, reason = "اختبار ربط حساب المالك" });
        Assert.Equal(HttpStatusCode.NoContent, link.StatusCode);
        var repeatedLink = await client.PostAsJsonAsync($"/api/employees/{employeeId}/account", new { userAccountId = ownerId, reason = "اختبار إعادة ربط الحساب نفسه" });
        Assert.Equal(HttpStatusCode.NoContent, repeatedLink.StatusCode);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/employees/{employeeId}");
        var suspend = await client.PostAsJsonAsync($"/api/employees/{employeeId}/status", new { status = "Suspended", concurrencyToken = detail.GetProperty("concurrencyToken").GetUInt32(), reason = "اختبار حماية آخر مالك" });
        Assert.Equal(HttpStatusCode.Conflict, suspend.StatusCode);

        var account = await GetOwnerAccountAsync(factory);
        Assert.Equal("Active", account.Status.ToString());
        var after = await client.GetFromJsonAsync<JsonElement>($"/api/employees/{employeeId}");
        Assert.Equal("Active", after.GetProperty("status").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "EMPLOYEE_ACCOUNT_LINKED" && item.EmployeeId == employeeId));
        Assert.DoesNotContain(await db.SecurityAuditLogs.Select(item => new { item.BeforeJson, item.AfterJson }).ToListAsync(), item => (item.BeforeJson?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false) || (item.AfterJson?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false));
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار الموظفين", "Owner1234!"));
        return factory;
    }

    private static HttpClient CreateClient(PharmaCoreWebApplicationFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        return client;
    }

    private static async Task LoginAndChangePasswordAsync(HttpClient client)
    {
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!", "Owner1234!New", "Owner1234!New"))).StatusCode);
    }

    private static async Task<Guid> GetOwnerIdAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>().UserAccounts.Select(item => item.Id).SingleAsync();
    }

    private static async Task<PharmaCore.Api.Modules.Identity.Entities.UserAccount> GetOwnerAccountAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>().UserAccounts.AsNoTracking().SingleAsync();
    }
}
