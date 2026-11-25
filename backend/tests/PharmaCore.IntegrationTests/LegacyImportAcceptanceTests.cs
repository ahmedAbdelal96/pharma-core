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
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class LegacyImportAcceptanceTests
{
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

            var first = await RefreshAsync(client, "snapshot-a.bak");
            Assert.False(first.GetProperty("alreadyProcessed").GetBoolean());
            Assert.Equal(2, first.GetProperty("productRowCount").GetInt32());
            Assert.Equal(1, first.GetProperty("inventoryRowCount").GetInt32());
            Assert.True(first.GetProperty("reviewCount").GetInt32() >= 1);

            var replay = await RefreshAsync(client, "snapshot-a.bak");
            Assert.True(replay.GetProperty("alreadyProcessed").GetBoolean());
            Assert.Equal(first.GetProperty("id").GetGuid(), replay.GetProperty("id").GetGuid());
            var mappingConflict = await client.PostAsJsonAsync("/api/legacy-import/refresh", new { backupFileName = "snapshot-a.bak", mappingVersion = "fixture-v2" });
            Assert.Equal(HttpStatusCode.Conflict, mappingConflict.StatusCode);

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
            Assert.Equal(3, await db.LegacyImportRuns.CountAsync());
            Assert.Equal(3, await db.LegacyImportSourceSnapshots.CountAsync());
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

    private static async Task<JsonElement> RefreshAsync(HttpClient client, string fileName)
    {
        var response = await client.PostAsJsonAsync("/api/legacy-import/refresh", new { backupFileName = fileName, mappingVersion = "fixture-v1" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ResetAsync(LegacyImportFixtureFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE legacy_inventory_observations, legacy_product_observations, legacy_import_changes, legacy_product_mappings, legacy_import_source_snapshots, legacy_import_runs, stock_movements, stock_balances, catalog_products, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك استيراد الاختبار", "Owner1234!"));
    }
}

public sealed class LegacyImportFixtureFactory(string backupDirectory) : PharmaCoreWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("LegacyImport:BackupDirectory", backupDirectory);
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
        IReadOnlyList<LegacyProductSourceRow> products = fileName switch
        {
            "snapshot-b.bak" => new List<LegacyProductSourceRow> { Product("1", "صنف اتغير", "2001", "fp-product-1-b"), Product("3", null, "1001", "fp-product-3-b") },
            _ => new List<LegacyProductSourceRow> { Product("1", "صنف ثابت", "1001", $"fp-product-1-{fileName}"), Product("2", "باركود مكرر", "1001", $"fp-product-2-{fileName}") }
        };
        IReadOnlyList<LegacyInventorySourceRow> inventory = fileName == "snapshot-b.bak"
            ? new List<LegacyInventorySourceRow>()
            : new List<LegacyInventorySourceRow> { new("10", "{\"store_id\":1,\"product_id\":1,\"counter_id\":1}", $"fp-inventory-{fileName}", 1, 1, 1, null, "10", "12.50", "15.00", null, null, null, null) };
        return Task.FromResult(new LegacySourceSnapshotData("fixture-lineage", "SanitizedLegacy", fileName, fingerprint, "fixture-analysis", "fixture-schema-v1", true, null, products, inventory));
    }

    private static LegacyProductSourceRow Product(string id, string? name, string barcode, string fingerprint) => new(id, $"{{\"product_id\":{id}}}", fingerprint, name, null, null, $"P-{id}", null, null, barcode, null, null, null, null, "علبة", "شريط", "قرص", "3", "30", null, "15.00", "10.00", null, "1", "0", "1");
}
