using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class InventoryAcceptanceTests
{
    [Fact]
    public async Task Stock_read_flow_returns_explicit_unestablished_state_without_fabricating_zero()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/products", new { nameAr = "مخزون غير مثبت", identifiers = new[] { new { kind = "ProductCode", rawValue = "INV-001" } } });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var productId = created.GetProperty("id").GetGuid();

        var list = await client.GetFromJsonAsync<JsonElement>("/api/inventory/stock?search=INV-001&page=1&pageSize=25");
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(productId, item.GetProperty("productId").GetGuid());
        Assert.Equal("NOT_ESTABLISHED", item.GetProperty("stockStatus").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("quantity").ValueKind);
        Assert.Contains("INVENTORY_BASELINE_NOT_APPROVED", item.GetProperty("unresolvedReasons").EnumerateArray().Select(value => value.GetString()));

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock/{productId}");
        Assert.Equal("NOT_ESTABLISHED", detail.GetProperty("item").GetProperty("stockStatus").GetString());
        Assert.Equal("NOT_ESTABLISHED", detail.GetProperty("historyStatus").GetString());
    }

    [Fact]
    public async Task Stock_read_flow_requires_inventory_view_permission()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var ownerId = await db.UserAccounts.Select(item => item.Id).SingleAsync();
        var permissionId = await db.Permissions.Where(item => item.Code == "inventory.stock.view").Select(item => item.Id).SingleAsync();
        db.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = ownerId, PermissionId = permissionId, IsGranted = false, Reason = "اختبار منع عرض المخزون", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = ownerId });
        await db.SaveChangesAsync();

        var response = await client.GetAsync("/api/inventory/stock?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE product_identifiers, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار المخزون", "Owner1234!"));
        return factory;
    }

    private static HttpClient CreateClient(PharmaCoreWebApplicationFactory factory)
    {
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        return client;
    }

    private static async Task LoginAndChangePasswordAsync(HttpClient client)
    {
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!", "Owner1234!New", "Owner1234!New"))).StatusCode);
    }
}
