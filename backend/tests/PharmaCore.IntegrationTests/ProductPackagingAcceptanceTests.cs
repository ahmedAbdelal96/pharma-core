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
    public async Task Unit_definitions_can_be_renamed_and_removed_from_new_choices_without_deleting_them()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var create = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "وحدة قديمة", nameEn = "Old unit" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var unit = await create.Content.ReadFromJsonAsync<JsonElement>();
        var unitId = unit.GetProperty("id").GetGuid();
        var token = unit.GetProperty("concurrencyToken").GetUInt32();

        var rename = await client.PutAsJsonAsync($"/api/products/units/{unitId}", new { nameAr = "قرص", nameEn = "Tablet", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        var renamed = await rename.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("قرص", renamed.GetProperty("nameAr").GetString());
        Assert.Equal("Tablet", renamed.GetProperty("nameEn").GetString());

        var deactivate = await client.DeleteAsync($"/api/products/units/{unitId}?concurrencyToken={renamed.GetProperty("concurrencyToken").GetUInt32()}");
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        var hidden = await deactivate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Inactive", hidden.GetProperty("lifecycle").GetString());
        Assert.Equal(unitId, hidden.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Unit_used_by_approved_packaging_cannot_be_removed_from_choices()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var unitId = await CreateUnitAsync(client, "علبة مستخدمة");
        var productResponse = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف بوحدة مستخدمة" });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await CreateAndApproveAsync(client, productId, unitId, await CreateUnitAsync(client, "قرص مرتبط"), 12m, "اعتماد عبوة للاختبار");
        var units = await client.GetFromJsonAsync<JsonElement>($"/api/products/units?page=1&pageSize=25&search={Uri.EscapeDataString("علبة مستخدمة")}");
        var token = units.GetProperty("items")[0].GetProperty("concurrencyToken").GetUInt32();

        var response = await client.DeleteAsync($"/api/products/units/{unitId}?concurrencyToken={token}");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var stillActive = await client.GetFromJsonAsync<JsonElement>($"/api/products/units?page=1&pageSize=25&search={Uri.EscapeDataString("علبة مستخدمة")}");
        Assert.Equal("Active", stillActive.GetProperty("items")[0].GetProperty("lifecycle").GetString());
    }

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

        var previewResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/preview", new { definitionId = draft.GetProperty("id").GetGuid(), fromLevel = 2, toLevel = 3, quantity = "1" });
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EXACT_RATIONAL", preview.GetProperty("outcome").GetString());
        Assert.Equal("7", preview.GetProperty("exactNumerator").GetString());
        Assert.Equal("3", preview.GetProperty("exactDenominator").GetString());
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
    public async Task Approved_box_strip_tablet_definition_matches_independent_business_examples()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var box = await CreateUnitAsync(client, "علبة تحويل");
        var strip = await CreateUnitAsync(client, "شريط تحويل");
        var tablet = await CreateUnitAsync(client, "قرص تحويل");
        var productResponse = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف تحويلات مستقل" });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await CreateAndApproveThreeLevelAsync(client, productId, box, strip, tablet, "اعتماد أمثلة التحويل");

        await AssertExactAsync(client, productId, 1, 2, "1", "3", "3");
        await AssertExactAsync(client, productId, 1, 3, "1", "30", "30");
        await AssertExactAsync(client, productId, 2, 3, "1", "10", "10");
        await AssertExactAsync(client, productId, 3, 2, "10", "1", "1");
        await AssertRationalAsync(client, productId, 2, 1, "1", "1", "3");
        await AssertRationalAsync(client, productId, 3, 1, "1", "1", "30");
        await AssertExactAsync(client, productId, 2, 2, "2", "2", "2");
        await AssertExactAsync(client, productId, 1, 3, "0.5", "15", "15");
        await AssertExactAsync(client, productId, 1, 3, "1000000000000000000000000000", "30000000000000000000000000000", "30000000000000000000000000000");

        var zero = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/preview", new { fromLevel = 1, toLevel = 2, quantity = "0" });
        var negative = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/preview", new { fromLevel = 1, toLevel = 2, quantity = "-1" });
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
    }

    [Fact]
    public async Task Non_divisible_factor_relationship_returns_the_correct_exact_rational_direction()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var box = await CreateUnitAsync(client, "علبة كسر");
        var strip = await CreateUnitAsync(client, "شريط كسر");
        var tablet = await CreateUnitAsync(client, "قرص كسر");
        var productResponse = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف كسر دقيق" });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await CreateAndApproveThreeLevelAsync(client, productId, box, strip, tablet, "اعتماد علاقة غير قابلة للقسمة", thirdFactor: 7m);
        await AssertRationalAsync(client, productId, 2, 3, "1", "7", "3");
        await AssertRationalAsync(client, productId, 3, 2, "1", "3", "7");
    }

    [Fact]
    public async Task Concurrent_approvals_allow_one_winner_and_preserve_approval_authority()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var unitA = await CreateUnitAsync(client, "علبة تنافس");
        var unitB = await CreateUnitAsync(client, "شريط تنافس");
        var product = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف اعتماد متزامن" });
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitA, unitsPerReferenceUnit = "1", sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = unitB, unitsPerReferenceUnit = "3", sellable = true, purchasable = true } } });
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        var draftId = draft.GetProperty("id").GetGuid();
        var token = draft.GetProperty("concurrencyToken").GetUInt32();
        var approvals = await Task.WhenAll(
            client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draftId}/approve", new { concurrencyToken = token, reason = "اعتماد متزامن أ" }),
            client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draftId}/approve", new { concurrencyToken = token, reason = "اعتماد متزامن ب" }));
        Assert.Single(approvals, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(approvals, response => response.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Direct_deny_blocks_unauthorized_approval()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var unitA = await CreateUnitAsync(client, "علبة منع");
        var unitB = await CreateUnitAsync(client, "شريط منع");
        var product = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف منع اعتماد" });
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitA, unitsPerReferenceUnit = "1", sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = unitB, unitsPerReferenceUnit = "3", sellable = true, purchasable = true } } });
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await db.UserAccounts.Select(item => item.Id).SingleAsync();
            var permissionId = await db.Permissions.Where(item => item.Code == "products.packaging.approve").Select(item => item.Id).SingleAsync();
            db.UserPermissionOverrides.Add(new PharmaCore.Api.Modules.Identity.Entities.UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = ownerId, PermissionId = permissionId, IsGranted = false, Reason = "اختبار منع اعتماد العبوة", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = ownerId });
            await db.SaveChangesAsync();
        }
        var response = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draft.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(), reason = "محاولة غير مصرح بها" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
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

    private static async Task CreateAndApproveThreeLevelAsync(HttpClient client, Guid productId, Guid box, Guid strip, Guid tablet, string reason, decimal thirdFactor = 30m)
    {
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = box, unitsPerReferenceUnit = "1", sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = strip, unitsPerReferenceUnit = "3", sellable = true, purchasable = true }, new { levelOrder = 3, unitDefinitionId = tablet, unitsPerReferenceUnit = thirdFactor.ToString(System.Globalization.CultureInfo.InvariantCulture), sellable = true, purchasable = false } } });
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        var approval = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draft.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(), reason });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
    }

    private static async Task AssertExactAsync(HttpClient client, Guid productId, int fromLevel, int toLevel, string quantity, string numerator, string decimalQuantity)
    {
        var response = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/preview", new { fromLevel, toLevel, quantity });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EXACT", result.GetProperty("outcome").GetString());
        Assert.Equal(numerator, result.GetProperty("exactNumerator").GetString());
        Assert.Equal(decimalQuantity, result.GetProperty("decimalQuantity").GetString());
        Assert.False(result.GetProperty("requiresRounding").GetBoolean());
    }

    private static async Task AssertRationalAsync(HttpClient client, Guid productId, int fromLevel, int toLevel, string quantity, string numerator, string denominator)
    {
        var response = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/preview", new { fromLevel, toLevel, quantity });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EXACT_RATIONAL", result.GetProperty("outcome").GetString());
        Assert.Equal(numerator, result.GetProperty("exactNumerator").GetString());
        Assert.Equal(denominator, result.GetProperty("exactDenominator").GetString());
        Assert.Null(result.GetProperty("decimalQuantity").GetString());
        Assert.True(result.GetProperty("requiresRounding").GetBoolean());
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
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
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
