using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using Xunit.Abstractions;

namespace PharmaCore.IntegrationTests;

public sealed class LegacyImportAcceptanceTests
{
    private readonly ITestOutputHelper output;

    public LegacyImportAcceptanceTests(ITestOutputHelper output) => this.output = output;

    [Fact]
    public async Task Refresh_is_repeatable_preserves_snapshots_and_never_promotes_operational_rows()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            foreach (var name in new[] { "snapshot-a.bak", "snapshot-b.bak", "snapshot-concurrent.bak" })
                await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), $"sanitized fixture {name}");

            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!", "Owner1234!New", "Owner1234!New"))).StatusCode);

            var backups = await client.GetFromJsonAsync<JsonElement>("/api/legacy-import/backups");
            Assert.Equal(3, backups.GetArrayLength());

            using var uploadContent = new MultipartFormDataContent();
            uploadContent.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("sanitized uploaded backup placeholder")), "file", "owner supplied.bak");
            var uploadResponse = await client.PostAsync("/api/legacy-import/upload", uploadContent);
            Assert.Equal(HttpStatusCode.OK, uploadResponse.StatusCode);
            var uploaded = await uploadResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("owner supplied.bak", uploaded.GetProperty("originalFileName").GetString());
            var uploadedFileName = uploaded.GetProperty("fileName").GetString()!;
            Assert.NotEqual("owner supplied.bak", uploadedFileName);
            Assert.True(File.Exists(Path.Combine(factory.BackupDirectory, uploadedFileName)));

            var first = await RefreshAsync(client, "snapshot-a.bak");
            Assert.False(first.GetProperty("alreadyProcessed").GetBoolean());
            Assert.Equal(2, first.GetProperty("productRowCount").GetInt32());
            Assert.Equal(1, first.GetProperty("inventoryRowCount").GetInt32());
            Assert.True(first.GetProperty("reviewCount").GetInt32() >= 1);

            var replay = await RefreshAsync(client, "snapshot-a.bak");
            Assert.True(replay.GetProperty("alreadyProcessed").GetBoolean());
            Assert.Equal(first.GetProperty("id").GetGuid(), replay.GetProperty("id").GetGuid());
            var mappingUpgrade = await client.PostAsJsonAsync("/api/legacy-import/refresh", new { backupFileName = "snapshot-a.bak", mappingVersion = "fixture-v2" });
            Assert.Equal(HttpStatusCode.OK, mappingUpgrade.StatusCode);
            var upgradedRun = await mappingUpgrade.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("fixture-v2", upgradedRun.GetProperty("mappingVersion").GetString());
            Assert.NotEqual(first.GetProperty("id").GetGuid(), upgradedRun.GetProperty("id").GetGuid());

            var changed = await RefreshAsync(client, "snapshot-b.bak");
            Assert.False(changed.GetProperty("alreadyProcessed").GetBoolean());
            Assert.True(changed.GetProperty("changedCount").GetInt32() >= 1);
            Assert.True(changed.GetProperty("missingCount").GetInt32() >= 1);

            var concurrent = await Task.WhenAll(
                RefreshAsync(client, "snapshot-concurrent.bak"),
                RefreshAsync(client, "snapshot-concurrent.bak"));
            Assert.Equal(concurrent[0].GetProperty("id").GetGuid(), concurrent[1].GetProperty("id").GetGuid());
            Assert.Equal(1, concurrent.Count(item => !item.GetProperty("alreadyProcessed").GetBoolean()));
            Assert.Equal(1, concurrent.Count(item => item.GetProperty("alreadyProcessed").GetBoolean()));

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(4, await db.LegacyImportRuns.CountAsync());
            Assert.Equal(4, await db.LegacyImportSourceSnapshots.CountAsync());
            Assert.Equal(0, await db.CatalogProducts.CountAsync());
            Assert.Equal(0, await db.StockBalances.CountAsync());
            Assert.Equal(0, await db.StockMovements.CountAsync());
            Assert.Equal(3, await db.LegacyImportSourceSnapshots.Select(item => item.BackupFingerprint).Distinct().CountAsync());
        }
        finally
        {
            if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Product_promotion_activates_verified_primary_package_without_treating_print_flags_as_barcodes()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-promotion-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-a.bak"), "sanitized fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var run = await RefreshAsync(client, "snapshot-a.bak");
            var runId = run.GetProperty("id").GetGuid();
            var firstResponse = await client.PostAsync($"/api/legacy-import/runs/{runId}/products", null);
            Assert.True(firstResponse.StatusCode == HttpStatusCode.OK, await firstResponse.Content.ReadAsStringAsync());
            var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, first.GetProperty("importedCount").GetInt32());
            Assert.Equal(2, first.GetProperty("sourceProductCount").GetInt32());
            Assert.Equal(2, first.GetProperty("identifierCollisionCount").GetInt32());
            Assert.Equal(2, first.GetProperty("packagingDefinitionCount").GetInt32());
            Assert.Equal(2, first.GetProperty("activePriceCount").GetInt32());

            var ambiguous = await client.GetFromJsonAsync<JsonElement>("/api/products/resolve?value=1001&kind=InternalCode");
            Assert.Equal("AMBIGUOUS_MATCHES", ambiguous.GetProperty("outcome").GetString());
            Assert.Equal(2, ambiguous.GetProperty("matches").GetArrayLength());
            var posCollisionSearch = await client.GetFromJsonAsync<JsonElement>("/api/products?search=1001&identifierKind=InternalCode&lifecycle=Active");
            Assert.Equal(0, posCollisionSearch.GetProperty("totalCount").GetInt32());
            var primaryCodeSearch = await client.GetFromJsonAsync<JsonElement>("/api/products?search=P-1&identifierKind=ProductCode&lifecycle=Active");
            Assert.Equal(1, primaryCodeSearch.GetProperty("totalCount").GetInt32());

            var replayResponse = await client.PostAsync($"/api/legacy-import/runs/{runId}/products", null);
            Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
            var replay = await replayResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(replay.GetProperty("alreadyProcessed").GetBoolean());
            Assert.Equal(0, replay.GetProperty("importedCount").GetInt32());

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(2, await db.CatalogProducts.CountAsync());
            Assert.All(await db.CatalogProducts.ToListAsync(), item =>
            {
                Assert.Equal(PharmaCore.Api.Modules.ProductsCatalog.Entities.ProductLifecycle.Active, item.Lifecycle);
                Assert.Equal(PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitEvidenceStatus.Approved, item.UnitEvidenceStatus);
                Assert.Equal("READY", item.LegacyOperationalStatus);
                Assert.Equal("15.00", item.LegacySellPriceCandidate);
                Assert.Null(item.UpdatedByUserId);
            });
            Assert.Equal(4, await db.ProductIdentifiers.CountAsync());
            Assert.Equal(0, await db.ProductIdentifiers.CountAsync(item => item.Kind == "PrintBarcode"));
            Assert.Equal(2, await db.ProductIdentifiers.CountAsync(item => item.Kind == "InternalCode" && item.ReviewState == "COLLISION"));
            Assert.Equal(2, await db.ProductPackagingDefinitions.CountAsync());
            Assert.Equal(2, await db.ProductSalePrices.CountAsync());
            Assert.Equal(0, await db.StockBalances.CountAsync());
            Assert.Equal(0, await db.StockMovements.CountAsync());
        }
        finally
        {
            if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Imported_opening_stock_is_available_to_pos_and_checkout_posts_a_sale_movement()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-stock-pos-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-a.bak"), "sanitized stock fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var run = await RefreshAsync(client, "snapshot-a.bak");
            var runId = run.GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/legacy-import/runs/{runId}/products", null)).StatusCode);
            using var importResponse = await client.PostAsync($"/api/legacy-import/runs/{runId}/inventory", null);
            Assert.True(importResponse.StatusCode == HttpStatusCode.OK, await importResponse.Content.ReadAsStringAsync());
            var imported = await importResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, imported.GetProperty("sourceRows").GetInt32());
            Assert.Equal(1, imported.GetProperty("importedRows").GetInt32());
            Assert.Equal(0, imported.GetProperty("exceptionRows").GetInt32());

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var product = await db.CatalogProducts.SingleAsync(p => p.LegacySourceId == "1");
            var store = await db.StoreLocations.SingleAsync(s => s.LegacySourceId == "1" && s.LegacySourceTable == "Stores");
            var owner = await db.UserAccounts.SingleAsync(u => u.Username == "owner");
            db.FinancialAccounts.Add(new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = "Legacy POS test drawer", IsDefault = true, IsActive = true, Currency = "EGP", CreatedByUserId = owner.Id, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            Assert.True(store.IsPrimary);
            var identity = await db.StockIdentities.SingleAsync(i => i.CatalogProductId == product.Id);
            var unit = identity.UnitDefinitionId;
            var pos = await client.GetAsync($"/api/sales/pos/products?productId={product.Id}&storeLocationId={store.Id}");
            Assert.Equal(HttpStatusCode.OK, pos.StatusCode);
            var posPayload = await pos.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("AVAILABLE", posPayload.GetProperty("items")[0].GetProperty("stock").GetProperty("item").GetProperty("stockStatus").GetString());

            using var checkout = await client.PostAsJsonAsync("/api/sales/checkout", new { storeLocationId = store.Id, idempotencyKey = "legacy-import-pos-sale", lines = new[] { new { productId = product.Id, unitDefinitionId = unit, stockIdentityId = identity.Id, quantityText = "1" } } });
            Assert.True(checkout.StatusCode == HttpStatusCode.OK, await checkout.Content.ReadAsStringAsync());
            var after = await db.StockBalances.SingleAsync(b => b.StockIdentityId == identity.Id);
            Assert.Equal("9", after.ExactQuantityNumerator);
            Assert.Equal("1", after.ExactQuantityDenominator);
            Assert.Equal(1, await db.StockMovements.CountAsync(m => m.StockIdentityId == identity.Id && m.MovementType == StockMovementType.Sale && m.State == StockMovementState.Posted));
            using var refresh = await client.PostAsync($"/api/legacy-import/runs/{runId}/inventory", null);
            Assert.True(refresh.StatusCode == HttpStatusCode.OK, await refresh.Content.ReadAsStringAsync());
            var protectedRefresh = await refresh.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(0, protectedRefresh.GetProperty("importedRows").GetInt32());
            Assert.Equal(1, protectedRefresh.GetProperty("movementProtectedPositions").GetInt32());
            Assert.Equal("9", (await db.StockBalances.SingleAsync(b => b.StockIdentityId == identity.Id)).ExactQuantityNumerator);
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Refresh_uses_source_backup_time_and_serializes_different_fingerprints()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-import-chronology-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            foreach (var name in new[] { "snapshot-old.bak", "snapshot-new.bak", "snapshot-equal.bak", "snapshot-concurrent-old.bak", "snapshot-concurrent-new.bak" })
                await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), name);

            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var old = await RefreshAsync(client, "snapshot-old.bak");
            Assert.True(old.GetProperty("isCurrentBaseline").GetBoolean());
            var newer = await RefreshAsync(client, "snapshot-new.bak");
            Assert.True(newer.GetProperty("isCurrentBaseline").GetBoolean());

            var equalTimestamp = await client.PostAsJsonAsync("/api/legacy-import/refresh", new { backupFileName = "snapshot-equal.bak", mappingVersion = "fixture-v1" });
            Assert.Equal(HttpStatusCode.Conflict, equalTimestamp.StatusCode);

            var concurrent = await Task.WhenAll(
                RefreshAsync(client, "snapshot-concurrent-old.bak"),
                RefreshAsync(client, "snapshot-concurrent-new.bak"));
            Assert.Equal(2, concurrent.Select(item => item.GetProperty("id").GetGuid()).Distinct().Count());

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var snapshots = await db.LegacyImportSourceSnapshots.AsNoTracking().OrderBy(item => item.BackupStartedAtUtc).ToListAsync();
            Assert.Equal(4, snapshots.Count);
            Assert.Single(snapshots, item => item.IsCurrentBaseline);
            Assert.Equal(new DateTimeOffset(2026, 1, 4, 0, 0, 0, TimeSpan.Zero), snapshots.Single(item => item.IsCurrentBaseline).BackupStartedAtUtc!.Value);
        }
        finally
        {
            if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task Refresh_representative_33551_products_and_9692_inventory_rows_stays_staged()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-import-performance-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-performance.bak"), "performance fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var result = await RefreshAsync(client, "snapshot-performance.bak");
            stopwatch.Stop();

            Assert.Equal(33551, result.GetProperty("productRowCount").GetInt32());
            Assert.Equal(9692, result.GetProperty("inventoryRowCount").GetInt32());
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.CatalogProducts.CountAsync());
            Assert.Equal(0, await db.StockBalances.CountAsync());
            Assert.Equal(33551, await db.LegacyProductObservations.CountAsync());
            Assert.Equal(9692, await db.LegacyInventoryObservations.CountAsync());
            output.WriteLine($"Representative LegacyImport refresh: products=33551, inventory=9692, elapsed={stopwatch.Elapsed}");
        }
        finally
        {
            if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true);
        }
    }

    private static async Task<JsonElement> RefreshAsync(HttpClient client, string fileName)
    {
        var response = await client.PostAsJsonAsync("/api/legacy-import/refresh", new { backupFileName = fileName, mappingVersion = "fixture-v1" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task LoginAsync(HttpClient client)
    {
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!", "Owner1234!New", "Owner1234!New"))).StatusCode);
    }

    private static async Task ResetAsync(LegacyImportFixtureFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE legacy_stock_snapshots, opening_stock_baselines, legacy_store_observations, legacy_inventory_observations, legacy_product_observations, legacy_import_changes, legacy_product_mappings, legacy_import_source_snapshots, legacy_import_runs, stock_movements, stock_balances, stock_identities, store_locations, product_sale_prices, product_packaging_levels, product_packaging_definitions, product_identifiers, catalog_products, unit_definitions, financial_accounts, sale_documents, sale_lines, sale_payment_allocations, sale_print_attempts, sale_checkout_attempts, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك استيراد الاختبار", "Owner1234!"));
    }
}

public sealed class LegacyImportFixtureFactory : PharmaCoreWebApplicationFactory
{
    public LegacyImportFixtureFactory(string backupDirectory) => BackupDirectory = backupDirectory;

    public string BackupDirectory { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("LegacyImport:BackupDirectory", BackupDirectory);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILegacySourceReader>();
            services.AddSingleton<ILegacySourceReader, DeterministicLegacySourceReader>();
        });
    }
}

public sealed class DeterministicLegacySourceReader : ILegacySourceReader
{
    public Task<LegacySourceSnapshotData> ReadBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        var fileName = Path.GetFileName(backupFilePath);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fileName))).ToLowerInvariant();
        DateTimeOffset? backupStartedAtUtc = fileName switch
        {
            "snapshot-old.bak" => new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            "snapshot-new.bak" or "snapshot-equal.bak" => new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
            "snapshot-concurrent-old.bak" => new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero),
            "snapshot-concurrent-new.bak" => new DateTimeOffset(2026, 1, 4, 0, 0, 0, TimeSpan.Zero),
            _ => null
        };
        IReadOnlyList<LegacyProductSourceRow> products = fileName switch
        {
            "snapshot-b.bak" => new List<LegacyProductSourceRow> { Product("1", "صنف اتغير", "2001", "fp-product-1-b"), Product("3", null, "1001", "fp-product-3-b") },
            "snapshot-performance.bak" => Enumerable.Range(1, 33551).Select(id => Product(id.ToString(), $"صنف أداء {id}", $"PERF-{id}", $"fp-performance-product-{id}")).ToList(),
            _ => new List<LegacyProductSourceRow> { Product("1", "صنف ثابت", "1001", $"fp-product-1-{fileName}"), Product("2", "باركود مكرر", "1001", $"fp-product-2-{fileName}") }
        };
        IReadOnlyList<LegacyInventorySourceRow> inventory = fileName == "snapshot-b.bak"
            ? new List<LegacyInventorySourceRow>()
            : fileName == "snapshot-performance.bak"
                ? Enumerable.Range(1, 9692).Select(id => new LegacyInventorySourceRow(id.ToString(), $"{{\"store_id\":1,\"product_id\":{id},\"counter_id\":1}}", $"fp-performance-inventory-{id}", 1, id, 1, null, "10", "12.50", "15.00", null, null, null, null)).ToList()
            : new List<LegacyInventorySourceRow> { new("10", "{\"store_id\":1,\"product_id\":1,\"counter_id\":1}", $"fp-inventory-{fileName}", 1, 1, 1, null, "10", "12.50", "15.00", null, "2028-01-01", null, null) };
        var units = new List<LegacyUnitSourceRow> { new("1", "علبة", null, "1"), new("2", "شريط", null, "1"), new("3", "قرص", null, "1") };
        var stores = new[] { new LegacyStoreSourceRow("1", "1", "صيدلية اختبار", null, "1", inventory.Count, 1, 1) };
        return Task.FromResult(new LegacySourceSnapshotData("fixture-lineage", "SanitizedLegacy", fileName, fingerprint, "fixture-analysis", "fixture-schema-v1", true, 2, backupStartedAtUtc, products, inventory, units, stores));
    }

    private static LegacyProductSourceRow Product(string id, string? name, string internalCode, string fingerprint) => new(id, $"{{\"product_id\":{id}}}", fingerprint, name, null, null, $"P-{id}", null, internalCode, "1", null, null, null, null, "1", "2", "3", "3", "30", null, "15.00", "10.00", null, "1", "1", "1");
}
