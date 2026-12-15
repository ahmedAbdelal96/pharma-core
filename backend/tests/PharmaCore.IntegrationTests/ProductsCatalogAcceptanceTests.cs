using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class ProductsCatalogAcceptanceTests
{
    [Fact]
    public async Task Product_create_search_edit_preserves_identifier_identity_without_physical_xmin()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var create = await client.PostAsJsonAsync("/api/products", new
        {
            nameAr = "باراسيتامول اختبار",
            nameEn = "Paracetamol Test",
            scientificNameCandidate = "Paracetamol",
            notes = "مرشح مادة فعالة؛ ليس قرار تكافؤ علاجي.",
            identifiers = new[] { new { kind = "PrintBarcode", rawValue = "000123", sourceField = "product_print_barcode" } }
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var productId = created.GetProperty("id").GetGuid();
        Assert.True(created.GetProperty("concurrencyToken").GetUInt32() > 0);
        Assert.Equal("Unresolved", created.GetProperty("unitEvidence").GetProperty("status").GetString());
        Assert.Equal("000123", created.GetProperty("identifiers")[0].GetProperty("rawValue").GetString());
        var identifierId = created.GetProperty("identifiers")[0].GetProperty("id").GetGuid();
        var search = await client.GetFromJsonAsync<JsonElement>("/api/products?page=1&pageSize=25&search=000123");
        Assert.Contains(search.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == productId);

        var update = await client.PutAsJsonAsync($"/api/products/{productId}", new
        {
            nameAr = "باراسيتامول اختبار بعد التعديل",
            nameEn = "Paracetamol Test Updated",
            scientificNameCandidate = "Paracetamol",
            notes = "تعديل موثق.",
            identifiers = new[] { new { id = identifierId, kind = "PrintBarcode", rawValue = "000123", sourceField = "product_print_barcode" } },
            concurrencyToken = created.GetProperty("concurrencyToken").GetUInt32()
        });
        var updateBody = await update.Content.ReadAsStringAsync();
        Assert.True(update.StatusCode == HttpStatusCode.OK, updateBody);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("باراسيتامول اختبار بعد التعديل", updated.GetProperty("nameAr").GetString());
        Assert.Equal("000123", updated.GetProperty("identifiers")[0].GetProperty("rawValue").GetString());
        Assert.Equal(identifierId, updated.GetProperty("identifiers")[0].GetProperty("id").GetGuid());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var physicalXmin = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name IN ('catalog_products', 'product_identifiers') AND column_name = 'xmin'").SingleAsync();
        Assert.Equal(0, physicalXmin);
        Assert.Contains(await db.SecurityAuditLogs.Where(item => item.Module == "products" && item.ResourceId == productId.ToString()).Select(item => item.EventType).ToListAsync(), eventType => eventType == "PRODUCT_CREATED");
    }

    [Fact]
    public async Task Manual_product_workflows_cannot_change_lifecycle_or_legacy_source_identity()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/products", new { nameAr = "مصدر محمي" });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var productId = created.GetProperty("id").GetGuid();
        var token = created.GetProperty("concurrencyToken").GetUInt32();

        var lifecycle = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "مصدر محمي", lifecycle = "Retired", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.Forbidden, lifecycle.StatusCode);

        var source = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "مصدر محمي", legacySourceSystem = "LegacySqlServer", legacySourceTable = "Products", legacySourceId = "33001", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.Forbidden, source.StatusCode);
    }

    [Fact]
    public async Task Legacy_identifier_provenance_is_preserved_and_cannot_be_removed_by_manual_edit()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/products", new { nameAr = "معرّف قديم", identifiers = new[] { new { kind = "PrintBarcode", rawValue = "000777" } } });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var productId = created.GetProperty("id").GetGuid();
        var identifierId = created.GetProperty("identifiers")[0].GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var identifier = await db.ProductIdentifiers.SingleAsync(item => item.Id == identifierId);
            identifier.Provenance = "LEGACY";
            identifier.ReviewState = "UNREVIEWED";
            identifier.LegacySourceSystem = "LegacySqlServer";
            identifier.LegacySourceTable = "Products";
            identifier.LegacySourceId = "33002";
            var product = await db.CatalogProducts.SingleAsync(item => item.Id == productId);
            product.LegacySourceSystem = "LegacySqlServer";
            product.LegacySourceTable = "Products";
            product.LegacySourceId = "33002";
            await db.SaveChangesAsync();
        }

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/products/{productId}");
        var token = detail.GetProperty("concurrencyToken").GetUInt32();
        var preserved = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "معرّف قديم بعد تعديل", identifiers = new[] { new { id = identifierId, kind = "PrintBarcode", rawValue = "000777" } }, concurrencyToken = token });
        Assert.Equal(HttpStatusCode.OK, preserved.StatusCode);
        var preservedBody = await preserved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("LEGACY", preservedBody.GetProperty("identifiers")[0].GetProperty("provenance").GetString());
        Assert.Equal("33002", preservedBody.GetProperty("identifiers")[0].GetProperty("legacySourceId").GetString());

        var latestToken = preservedBody.GetProperty("concurrencyToken").GetUInt32();
        var removed = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "محاولة حذف دليل", identifiers = Array.Empty<object>(), concurrencyToken = latestToken });
        Assert.Equal(HttpStatusCode.Conflict, removed.StatusCode);
    }

    [Fact]
    public async Task Ambiguous_identifier_resolution_and_duplicate_review_are_explicit()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        foreach (var name in new[] { "أموكسيسيلين متكرر أ", "أموكسيسيلين متكرر ب" })
        {
            var response = await client.PostAsJsonAsync("/api/products", new { nameAr = name, identifiers = new[] { new { kind = "PrintBarcode", rawValue = "001111" } } });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var resolution = await client.GetFromJsonAsync<JsonElement>("/api/products/resolve?value=001111&kind=PrintBarcode");
        Assert.Equal("AMBIGUOUS_MATCHES", resolution.GetProperty("outcome").GetString());
        Assert.Equal(2, resolution.GetProperty("matches").GetArrayLength());

        var duplicates = await client.GetFromJsonAsync<JsonElement>("/api/products/duplicates?nameAr=%D8%A3%D9%85%D9%88%D9%83%D8%B3%D9%8A%D8%B3%D9%8A%D9%84%D9%8A%D9%86%20%D9%85%D8%AA%D9%83%D8%B1%D8%B1%20%D8%A3");
        Assert.Equal(1, duplicates.GetArrayLength());
        Assert.Equal("EXACT_ARABIC_NAME", duplicates[0].GetProperty("matchKind").GetString());
    }

    [Fact]
    public async Task Stale_update_lifecycle_and_identifier_permission_are_enforced()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/products", new { nameAr = "إيبوبروفين اختبار", identifiers = new[] { new { kind = "ProductCode", rawValue = "IBU-1" } } });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var productId = created.GetProperty("id").GetGuid();
        var token = created.GetProperty("concurrencyToken").GetUInt32();

        var first = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "إيبوبروفين بعد تعديل", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var current = await first.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "تعديل قديم", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var retire = await client.PostAsJsonAsync($"/api/products/{productId}/retire", new { concurrencyToken = current.GetProperty("concurrencyToken").GetUInt32(), reason = "الصنف متوقف للمراجعة" });
        Assert.Equal(HttpStatusCode.OK, retire.StatusCode);
        var retired = await retire.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Retired", retired.GetProperty("lifecycle").GetString());
        var restore = await client.PostAsJsonAsync($"/api/products/{productId}/restore", new { concurrencyToken = retired.GetProperty("concurrencyToken").GetUInt32(), reason = "انتهت المراجعة" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, restore.StatusCode);
        Assert.Equal("Retired", (await client.GetFromJsonAsync<JsonElement>($"/api/products/{productId}")).GetProperty("lifecycle").GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var ownerId = await db.UserAccounts.Select(item => item.Id).SingleAsync();
        var permissionId = await db.Permissions.Where(item => item.Code == "products.barcode.manage").Select(item => item.Id).SingleAsync();
        db.UserPermissionOverrides.Add(new PharmaCore.Api.Modules.Identity.Entities.UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = ownerId, PermissionId = permissionId, IsGranted = false, Reason = "اختبار منع إدارة المعرّفات", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = ownerId });
        await db.SaveChangesAsync();

        var forbiddenIdentifierUpdate = await client.PutAsJsonAsync($"/api/products/{productId}", new { nameAr = "إيبوبروفين بعد تعديل", identifiers = new[] { new { kind = "ProductCode", rawValue = "IBU-2" } }, concurrencyToken = (await client.GetFromJsonAsync<JsonElement>($"/api/products/{productId}")).GetProperty("concurrencyToken").GetUInt32() });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenIdentifierUpdate.StatusCode);
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE product_identifiers, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار الأصناف", "Owner1234!"));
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
