using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Services;
using Xunit;

namespace PharmaCore.IntegrationTests;

public sealed class ProductPackagingAcceptanceTests
{
    [Fact]
    public async Task Packaging_versions_convert_exactly_and_inventory_reads_approved_snapshot_without_stock()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var units = new List<Guid>();
        foreach (var name in new[] { "علبة اختبار", "شريط اختبار", "قطعة اختبار" })
        {
            var response = await client.PostAsJsonAsync("/api/products/units", new { nameAr = name });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            units.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        }

        var productResponse = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف عبوات اختبار" });
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new
        {
            reason = "تعريف أولي للمراجعة",
            levels = new[]
            {
                new { levelOrder = 1, unitDefinitionId = units[0], unitsPerReferenceUnit = 1m, sellable = true, purchasable = true },
                new { levelOrder = 2, unitDefinitionId = units[1], unitsPerReferenceUnit = 3m, sellable = true, purchasable = true },
                new { levelOrder = 3, unitDefinitionId = units[2], unitsPerReferenceUnit = 7m, sellable = true, purchasable = false }
            }
        });
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", draft.GetProperty("status").GetString());
        Assert.Equal("Valid", draft.GetProperty("validationStatus").GetString());

        var previewResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/preview", new { definitionId = draft.GetProperty("id").GetGuid(), fromLevel = 2, toLevel = 3, quantity = 1m });
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EXACT_RATIONAL", preview.GetProperty("outcome").GetString());
        Assert.Equal("3", preview.GetProperty("exactNumerator").GetString());
        Assert.Equal("7", preview.GetProperty("exactDenominator").GetString());
        Assert.True(preview.GetProperty("requiresRounding").GetBoolean());

        var approveResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draft.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(), reason = "تمت مراجعة تعريف الوحدات" });
        Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);
        var approved = await approveResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Approved", approved.GetProperty("status").GetString());

        var inventory = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock/{productId}");
        Assert.Equal("NOT_ESTABLISHED", inventory.GetProperty("item").GetProperty("stockStatus").GetString());
        Assert.Equal(3, inventory.GetProperty("approvedPackaging").GetProperty("levels").GetArrayLength());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var physicalXmin = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name IN ('unit_definitions', 'product_packaging_definitions', 'product_packaging_levels') AND column_name = 'xmin'").SingleAsync();
        Assert.Equal(0, physicalXmin);
        var events = await db.SecurityAuditLogs.Where(item => item.Module == "products" && item.ResourceId == draft.GetProperty("id").GetGuid().ToString()).Select(item => item.EventType).ToListAsync();
        Assert.Contains("PRODUCT_PACKAGING_DRAFT_CREATED", events);
        Assert.Contains("PRODUCT_PACKAGING_APPROVED", events);
    }

    [Fact]
    public async Task Approving_a_new_version_supersedes_the_previous_approved_version()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var unitA = await CreateUnitAsync(client, "علبة إصدار");
        var unitB = await CreateUnitAsync(client, "شريط إصدار");
        var product = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف إصدارات العبوة" });
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var first = await CreateAndApproveAsync(client, productId, unitA, unitB, 3m, "اعتماد الإصدار الأول");
        var secondDraftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitA, unitsPerReferenceUnit = 1m, sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = unitB, unitsPerReferenceUnit = 4m, sellable = true, purchasable = true } } });
        var secondDraft = await secondDraftResponse.Content.ReadFromJsonAsync<JsonElement>();
        var secondApproval = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{secondDraft.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = secondDraft.GetProperty("concurrencyToken").GetUInt32(), reason = "تحديث معامل التحويل" });
        Assert.Equal(HttpStatusCode.OK, secondApproval.StatusCode);

        var history = await client.GetFromJsonAsync<JsonElement>($"/api/products/{productId}/packaging/history?page=1&pageSize=25");
        Assert.Equal(2, history.GetProperty("totalCount").GetInt32());
        Assert.Contains(history.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == first && item.GetProperty("status").GetString() == "Superseded");
    }

    private static async Task<Guid> CreateUnitAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/products/units", new { nameAr = name });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateAndApproveAsync(HttpClient client, Guid productId, Guid unitA, Guid unitB, decimal factor, string reason)
    {
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitA, unitsPerReferenceUnit = 1m, sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = unitB, unitsPerReferenceUnit = factor, sellable = true, purchasable = true } } });
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = draft.GetProperty("id").GetGuid();
        var approval = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{id}/approve", new { concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(), reason });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        return id;
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE product_packaging_levels, product_packaging_definitions, unit_definitions, product_identifiers, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار العبوات", "Owner1234!"));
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
