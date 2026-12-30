using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Services;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using Xunit.Abstractions;

namespace PharmaCore.IntegrationTests;

public sealed class LegacyImportAcceptanceTests
{
    private readonly ITestOutputHelper output;

    public LegacyImportAcceptanceTests(ITestOutputHelper output) => this.output = output;

    [Fact]
    public async Task Streamed_archive_is_saved_in_batches_and_repeat_refresh_reuses_rows()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-stream-fixture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-stream.bak"), "sanitized fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);
            using var first = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-stream.bak" });
            Assert.True(first.StatusCode == HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
            var firstResult = await first.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Completed", firstResult.GetProperty("status").GetString());
            var workflowId = firstResult.GetProperty("id").GetGuid();
            using var repeat = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-stream.bak" });
            Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
            Assert.Equal(workflowId, (await repeat.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(501, await db.LegacyArchiveRows.CountAsync(row => row.SourceTable == "FixtureStream"));
            Assert.Equal(501, (await db.LegacyArchiveTables.SingleAsync(row => row.SourceTable == "FixtureStream")).SourceRowCount);
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Streamed_archive_count_mismatch_rolls_back_all_staged_rows()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-stream-incomplete-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-stream-incomplete.bak"), "sanitized fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);
            using var response = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-stream-incomplete.bak" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Failed", result.GetProperty("status").GetString());
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.LegacyArchiveRows.CountAsync());
            Assert.Equal(0, await db.LegacyArchiveTables.CountAsync());
            Assert.Equal(0, await db.LegacyImportSourceSnapshots.CountAsync());
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [LegacyReadOnlyBackupFact]
    public async Task Real_backup_sets_refresh_older_to_newer_idempotently_and_persist_across_application_restart()
    {
        var sourcePath = Environment.GetEnvironmentVariable("PHARMACORE_LEGACY_BACKUP_PATH");
        Assert.False(string.IsNullOrWhiteSpace(sourcePath));
        var originalHash = await FingerprintAsync(sourcePath!);
        var root = Path.Combine(Path.GetTempPath(), $"pharmacore-r2-real-refresh-{Guid.NewGuid():N}");
        var backupDirectory = Path.Combine(root, "backups");
        var analysisDirectory = Path.Combine(root, "analysis");
        Directory.CreateDirectory(backupDirectory);
        Directory.CreateDirectory(analysisDirectory);
        var olderFile = Path.Combine(backupDirectory, "legacy-position-1.bak");
        var newerFile = Path.Combine(backupDirectory, "legacy-position-2.bak");
        File.Copy(sourcePath!, olderFile);
        File.Copy(sourcePath!, newerFile);
        var lineage = $"r2-real-backup-sets-{Guid.NewGuid():N}";
        try
        {
            await using (var factory = new LegacyImportFixtureFactory(backupDirectory, readRealBackupSets: true, analysisDirectory: analysisDirectory, sourceLineageId: lineage))
            {
                await ResetAsync(factory);
                using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
                client.Timeout = TimeSpan.FromMinutes(20);
                client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
                await LoginAsync(client);

                using var olderResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "legacy-position-1.bak" });
                Assert.Equal(HttpStatusCode.OK, olderResponse.StatusCode);
                var older = await olderResponse.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Completed", older.GetProperty("status").GetString());
                var olderRunId = older.GetProperty("legacyImportRunId").GetGuid();
                await using (var scope = factory.Services.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                    var olderRun = await db.LegacyImportRuns.Include(run => run.Snapshot).SingleAsync(run => run.Id == olderRunId);
                    Assert.Equal(1, olderRun.Snapshot.BackupSetPosition);
                    Assert.True(olderRun.Snapshot.IsReadOnlyVerified);
                    Assert.True(olderRun.Snapshot.IsCurrentBaseline);
                    Assert.Equal(25_857, await db.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == olderRun.Snapshot.Id && row.SourceTable == "Gedo_Financial"));
                    Assert.Equal(24_648, await db.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == olderRun.Snapshot.Id && row.SourceTable == "Sales_header"));
                    Assert.Equal(39_739, await db.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == olderRun.Snapshot.Id && row.SourceTable == "Sales_details"));
                    Assert.Equal(1_182, await db.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == olderRun.Snapshot.Id && row.SourceTable == "Back_sales_header"));
                    Assert.Equal(1_386, await db.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == olderRun.Snapshot.Id && row.SourceTable == "Back_Sales_details"));
                    // The 2026-11-14 backup used by this harness has 6,431 source rows.
                    // The later 2026-11-18 aggregate profile has 6,433; these are different snapshots.
                    Assert.Equal(6_431, await db.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == olderRun.Snapshot.Id && row.SourceTable == "Shortcoming"));
                    Assert.Equal(6_431, await db.LegacyImportChanges.CountAsync(row => row.RunId == olderRun.Id && row.Domain == "InventoryLegacyShortageEvidence"));
                    Assert.False(await db.ProductPackagingLevels.AsNoTracking().GroupBy(level => new { level.ProductPackagingDefinitionId, level.UnitDefinitionId }).AnyAsync(group => group.Count() > 1),
                        "Imported approved packaging must not duplicate a unit within one definition, because POS resolves the unit to one exact level.");
                }

                using var olderReplayResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "legacy-position-1.bak" });
                Assert.Equal(HttpStatusCode.OK, olderReplayResponse.StatusCode);
                var olderReplay = await olderReplayResponse.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(older.GetProperty("id").GetGuid(), olderReplay.GetProperty("id").GetGuid());
                Assert.Equal(olderRunId, olderReplay.GetProperty("legacyImportRunId").GetGuid());

                // Post modern financial activity through the application API between snapshots.
                // Legacy archive links remain historical evidence and must not become movements.
                var modernFinancialFingerprint = await EstablishModernFinancialActivityAsync(factory, client);

                using var newerResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "legacy-position-2.bak" });
                Assert.Equal(HttpStatusCode.OK, newerResponse.StatusCode);
                var newer = await newerResponse.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Completed", newer.GetProperty("status").GetString());
                var newerRunId = newer.GetProperty("legacyImportRunId").GetGuid();
                Assert.NotEqual(olderRunId, newerRunId);

                Assert.True(File.Exists(newerFile), $"The newer source file disappeared during refresh: {newerFile}");
                using var newerReplayResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "legacy-position-2.bak" });
                Assert.True(newerReplayResponse.StatusCode == HttpStatusCode.OK, $"Newer snapshot replay returned {(int)newerReplayResponse.StatusCode}: {await newerReplayResponse.Content.ReadAsStringAsync()}");
                var newerReplay = await newerReplayResponse.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(newer.GetProperty("id").GetGuid(), newerReplay.GetProperty("id").GetGuid());
                Assert.Equal(newerRunId, newerReplay.GetProperty("legacyImportRunId").GetGuid());

                using var conflict = await client.PostAsJsonAsync("/api/legacy-import/refresh", new { backupFileName = "legacy-position-2.bak", expectedSourceLineageId = "incompatible-lineage" });
                Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

                await using var finalScope = factory.Services.CreateAsyncScope();
                var finalDb = finalScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                var snapshots = await finalDb.LegacyImportSourceSnapshots.AsNoTracking().Where(item => item.SourceLineageId == lineage).OrderBy(item => item.BackupSetPosition).ToListAsync();
                Assert.Equal(2, snapshots.Count);
                Assert.Equal(new[] { 1, 2 }, snapshots.Select(item => item.BackupSetPosition).ToArray());
                Assert.False(snapshots[0].IsCurrentBaseline);
                Assert.True(snapshots[1].IsCurrentBaseline);
                Assert.Equal(25_866, await finalDb.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == snapshots[1].Id && row.SourceTable == "Gedo_Financial"));
                Assert.Equal(24_656, await finalDb.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == snapshots[1].Id && row.SourceTable == "Sales_header"));
                Assert.Equal(39_747, await finalDb.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == snapshots[1].Id && row.SourceTable == "Sales_details"));
                Assert.Equal(1_183, await finalDb.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == snapshots[1].Id && row.SourceTable == "Back_sales_header"));
                Assert.Equal(1_388, await finalDb.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == snapshots[1].Id && row.SourceTable == "Back_Sales_details"));
                Assert.Equal(6_433, await finalDb.LegacyBusinessObservations.CountAsync(row => row.SourceSnapshotId == snapshots[1].Id && row.SourceTable == "Shortcoming"));
                Assert.Equal(0, await finalDb.InventoryShortages.CountAsync());
                Assert.Equal(0, await finalDb.ProductStoreMinimumStocks.CountAsync());
                Assert.Equal(29_114, await finalDb.LegacyFinancialEvidenceLinks.CountAsync());
                Assert.Equal(1, await finalDb.SaleDocuments.CountAsync());
                Assert.Equal(1, await finalDb.SaleReturns.CountAsync());
                Assert.Equal(2, await finalDb.FinancialDocuments.CountAsync());
                Assert.Equal(9, await finalDb.AccountMovements.CountAsync());
                Assert.Equal(1, await finalDb.CashierShifts.CountAsync(shift => shift.Status == CashierShiftStatus.Reviewed));
                Assert.Equal(1, await finalDb.CashBalanceReconciliations.CountAsync());
                var modernStockIds = await finalDb.StockMovements.AsNoTracking().Where(movement => movement.State == StockMovementState.Posted).Select(movement => movement.StockIdentityId).Distinct().ToArrayAsync();
                Assert.NotEmpty(modernStockIds);
                Assert.All(await finalDb.OpeningStockBaselines.AsNoTracking().Where(baseline => modernStockIds.Contains(baseline.StockIdentityId)).ToListAsync(),
                    baseline => Assert.Equal(ReconciliationStatus.Discrepant, baseline.ReconciliationStatus));
                Assert.Equal(modernFinancialFingerprint, await CaptureModernFinancialFingerprintAsync(finalDb));
            }

            await using (var restarted = new LegacyImportFixtureFactory(backupDirectory, readRealBackupSets: true, analysisDirectory: analysisDirectory, sourceLineageId: lineage))
            {
                using var restartedClient = restarted.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
                restartedClient.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
                Assert.Equal(HttpStatusCode.OK, (await restartedClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!New"))).StatusCode);
                using var latest = await restartedClient.GetAsync("/api/legacy-import/workflows/latest");
                Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
                var latestExecution = await latest.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Completed", latestExecution.GetProperty("status").GetString());
                await using var scope = restarted.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                var persistedBaseline = await db.LegacyImportSourceSnapshots.AsNoTracking().SingleAsync(item => item.SourceLineageId == lineage && item.IsCurrentBaseline);
                Assert.Equal(2, persistedBaseline.BackupSetPosition);
            }

            Assert.Equal(originalHash, await FingerprintAsync(sourcePath!));
        }
        finally
        {
            var sourceFingerprint = Convert.ToHexString(originalHash).ToLowerInvariant();
            foreach (var position in new[] { 1, 2 })
            {
                var databaseName = $"PharmaCoreR2FinalCompatibility_{sourceFingerprint[..16]}_s{position}";
                await DropIsolatedLocalDbAnalysisDatabaseAsync(databaseName);
            }
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Legacy_refresh_preserves_modern_minimum_shortage_and_purchase_draft_link()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-r5-shortage-refresh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        File.WriteAllText(Path.Combine(backupDirectory, "snapshot-old.bak"), "isolated fixture only");
        File.WriteAllText(Path.Combine(backupDirectory, "snapshot-new.bak"), "isolated fixture only");
        try
        {
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "علبة اختبار حماية النقص" });
            Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
            var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            var productResponse = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف اختبار حماية النقص", identifiers = new[] { new { kind = "ProductCode", rawValue = "R5-KEEP-001" } } });
            Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
            var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            var packagingResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitId, unitsPerReferenceUnit = "1", sellable = true, purchasable = true } } });
            var packaging = await packagingResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(HttpStatusCode.Created, packagingResponse.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{packaging.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = packaging.GetProperty("concurrencyToken").GetUInt32(), reason = "وحدة اختبار حماية النقص" })).StatusCode);
            var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "R5-KEEP-STORE", nameAr = "مخزن اختبار حماية النقص" });
            var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
            var storeId = store.GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل اختبار حماية النقص" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/inventory/minimum-stock", new { productId, storeId, unitDefinitionId = unitId, minimumQuantityText = "2.5", targetQuantityText = "4" })).StatusCode);
            var shortageResponse = await client.PostAsJsonAsync("/api/inventory/shortages", new { productId, storeId, unitDefinitionId = unitId, requestedQuantityText = "3.5", idempotencyKey = "r5-refresh-keep-shortage" });
            Assert.Equal(HttpStatusCode.Created, shortageResponse.StatusCode);
            var shortageId = (await shortageResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("item").GetProperty("id").GetGuid();
            var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = "R5-KEEP-SUP", nameAr = "مورد اختبار حماية النقص" });
            Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
            var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            var purchaseResponse = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = "R5-KEEP-DRAFT", invoiceDate = "2026-12-21", idempotencyKey = "r5-refresh-keep-draft", lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "2", bonusQuantityText = "0", unitCost = 10m } } });
            Assert.Equal(HttpStatusCode.Created, purchaseResponse.StatusCode);
            var purchase = await purchaseResponse.Content.ReadFromJsonAsync<JsonElement>();
            var purchaseId = purchase.GetProperty("id").GetGuid();
            var purchaseLineId = purchase.GetProperty("lines")[0].GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/inventory/shortages/purchase-draft-links", new[] { new { shortageId, purchaseDocumentId = purchaseId, purchaseLineId, quantityText = "2" } })).StatusCode);

            Assert.Equal("Completed", (await RefreshAsync(client, "snapshot-old.bak")).GetProperty("status").GetString());
            Assert.Equal("Completed", (await RefreshAsync(client, "snapshot-new.bak")).GetProperty("status").GetString());
            await using var verificationScope = factory.Services.CreateAsyncScope();
            var db = verificationScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var preservedMinimum = await db.ProductStoreMinimumStocks.SingleAsync(row => row.ProductId == productId && row.StoreId == storeId);
            Assert.Equal("5", preservedMinimum.MinimumNumerator);
            Assert.Equal("2", preservedMinimum.MinimumDenominator);
            Assert.Equal("4", preservedMinimum.TargetNumerator);
            Assert.Equal("1", preservedMinimum.TargetDenominator);
            Assert.Equal(1, await db.InventoryShortages.CountAsync(row => row.Id == shortageId));
            Assert.Equal(1, await db.InventoryShortagePurchaseLinks.CountAsync(link => link.ShortageId == shortageId && link.PurchaseDocumentId == purchaseId && link.PurchaseLineId == purchaseLineId));
            Assert.Equal(0, await db.StockMovements.CountAsync());
            Assert.Equal(0, await db.AccountMovements.CountAsync());
        }
        finally
        {
            if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true);
        }
    }

    private static async Task<string> EstablishModernFinancialActivityAsync(LegacyImportFixtureFactory factory, HttpClient client)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var store = await db.StoreLocations.AsNoTracking().SingleAsync(item => item.LegacySourceId == "1");
        var accountResponse = await client.PostAsJsonAsync("/api/cash-financial/accounts", new
        {
            storeLocationId = store.Id, type = "CashDrawer", name = $"درج تحقق التحديث {Guid.NewGuid():N}"[..24],
            paymentFeeMode = "Fixed", paymentFeeValueText = "1.25", paymentFeeBearer = "Pharmacy", allowCustomerFee = false,
            requireCashierShift = true,
        });
        Assert.True(accountResponse.StatusCode == HttpStatusCode.OK, await accountResponse.Content.ReadAsStringAsync());
        var accountId = (await accountResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var shiftResponse = await client.PostAsJsonAsync("/api/cash-financial/shifts", new { accountId, openingCountText = "10" });
        Assert.Equal(HttpStatusCode.OK, shiftResponse.StatusCode);
        var shiftId = (await shiftResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var walletResponse = await client.PostAsJsonAsync("/api/cash-financial/accounts", new
        {
            storeLocationId = store.Id, type = "Wallet", name = $"محفظة رسوم تحديث {Guid.NewGuid():N}"[..24],
            paymentFeeMode = "Percentage", paymentFeeValueText = "2", paymentFeeBearer = "Customer", allowCustomerFee = true,
        });
        Assert.Equal(HttpStatusCode.OK, walletResponse.StatusCode);
        var walletId = (await walletResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var expenseCategories = await client.GetFromJsonAsync<JsonElement>("/api/cash-financial/categories?kind=Expense&search=OTHER&page=1&pageSize=20");
        var expenseCategoryId = expenseCategories.GetProperty("items").EnumerateArray().First().GetProperty("id").GetGuid();
        var businessTime = await client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!);
        var expenseResponse = await client.PostAsJsonAsync("/api/cash-financial/documents", new
        {
            kind = "Expense", categoryId = expenseCategoryId, accountId, businessDate, amountText = "12.75",
            description = "مصروف حديث لا يستبدله التحديث", idempotencyKey = $"r2-refresh-modern-expense-{Guid.NewGuid():N}",
        });
        Assert.True(expenseResponse.StatusCode == HttpStatusCode.OK, await expenseResponse.Content.ReadAsStringAsync());
        var expenseId = (await expenseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var posted = await client.PostAsync($"/api/cash-financial/documents/{expenseId}/post", null);
        Assert.True(posted.StatusCode == HttpStatusCode.OK, await posted.Content.ReadAsStringAsync());
        var reversed = await client.PostAsJsonAsync($"/api/cash-financial/documents/{expenseId}/reverse", new { reason = "عكس اختباري موثق", idempotencyKey = $"r2-refresh-modern-reversal-{Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.OK, reversed.StatusCode);

        var incomeCategories = await client.GetFromJsonAsync<JsonElement>("/api/cash-financial/categories?kind=OtherIncome&search=OPERATING_OTHER&page=1&pageSize=20");
        var incomeCategory = incomeCategories.GetProperty("items").EnumerateArray().First();
        var incomeResponse = await client.PostAsJsonAsync("/api/cash-financial/documents", new
        {
            kind = "OtherIncome", categoryId = incomeCategory.GetProperty("id").GetGuid(), accountId, businessDate,
            amountText = "4.25", description = "دخل تشغيلي حديث", idempotencyKey = $"r2-refresh-modern-income-{Guid.NewGuid():N}",
        });
        Assert.Equal(HttpStatusCode.OK, incomeResponse.StatusCode);
        var incomeId = (await incomeResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/cash-financial/documents/{incomeId}/post", null)).StatusCode);

        var saleCandidate = await (from product in db.CatalogProducts.AsNoTracking()
                                   join price in db.ProductSalePrices.AsNoTracking() on product.Id equals price.CatalogProductId
                                   join package in db.ProductPackagingDefinitions.AsNoTracking() on product.Id equals package.CatalogProductId
                                   join level in db.ProductPackagingLevels.AsNoTracking() on new { DefinitionId = package.Id, UnitId = price.UnitDefinitionId } equals new { DefinitionId = level.ProductPackagingDefinitionId, UnitId = level.UnitDefinitionId }
                                   join stock in db.StockIdentities.AsNoTracking() on product.Id equals stock.CatalogProductId
                                   join storageLevel in db.ProductPackagingLevels.AsNoTracking() on new { DefinitionId = package.Id, UnitId = stock.UnitDefinitionId } equals new { DefinitionId = storageLevel.ProductPackagingDefinitionId, UnitId = storageLevel.UnitDefinitionId }
                                   join balance in db.StockBalances.AsNoTracking() on stock.Id equals balance.StockIdentityId
                                   where product.Lifecycle == PharmaCore.Api.Modules.ProductsCatalog.Entities.ProductLifecycle.Active
                                         && product.UnitEvidenceStatus == PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitEvidenceStatus.Approved
                                         && product.LegacyOperationalStatus == "READY"
                                         && package.Status == PharmaCore.Api.Modules.ProductsCatalog.Entities.PackagingDefinitionStatus.Approved
                                         && price.Status == PharmaCore.Api.Modules.ProductsCatalog.Entities.SalePriceStatus.Active
                                         && price.EffectiveFromUtc <= DateTimeOffset.UtcNow
                                         && (price.EffectiveToUtc == null || price.EffectiveToUtc > DateTimeOffset.UtcNow)
                                         && stock.StoreLocationId == store.Id && balance.Quantity > 0
                                         && (stock.ExpiryDate == null || stock.ExpiryDate > businessDate)
                                         && stock.BatchIdentityStatus != BatchIdentityStatus.Unknown
                                   orderby product.Id
                                   select new { ProductId = product.Id, PriceId = price.Id, UnitDefinitionId = price.UnitDefinitionId, StockIdentityId = stock.Id, Price = price.Price }).FirstOrDefaultAsync();
        Assert.NotNull(saleCandidate);
        var saleTotalText = (saleCandidate.Price * 0.81m).ToString("0.####", CultureInfo.InvariantCulture);
        var saleResponse = await client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = store.Id,
            lines = new[] { new { productId = saleCandidate.ProductId, priceId = saleCandidate.PriceId, unitDefinitionId = saleCandidate.UnitDefinitionId, stockIdentityId = saleCandidate.StockIdentityId, quantityText = "1", discountKind = "Percentage", discountValueText = "10", discountReason = "خصم اختبار تحديث النسخة" } },
            invoiceDiscountKind = "Percentage", invoiceDiscountValueText = "10", invoiceDiscountReason = "خصم فاتورة اختبار تحديث النسخة",
            allocations = new[] { new { method = "Wallet", amountText = saleTotalText, accountId = walletId, acceptCustomerFee = true } },
            idempotencyKey = $"r2-refresh-discounted-sale-{Guid.NewGuid():N}",
        });
        Assert.True(saleResponse.StatusCode == HttpStatusCode.OK, await saleResponse.Content.ReadAsStringAsync());
        var postedSale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(decimal.Parse(postedSale.GetProperty("allocations")[0].GetProperty("customerFeeAmountText").GetString()!, CultureInfo.InvariantCulture) > 0m);
        var saleId = postedSale.GetProperty("id").GetGuid();
        var saleLineId = postedSale.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var saleReturn = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "رد كامل يعتمد على صافي البيع بعد الخصم", idempotencyKey = $"r2-refresh-return-{Guid.NewGuid():N}",
            refundMethod = "Wallet", refundAccountId = walletId,
            lines = new[] { new { originalSaleLineId = saleLineId, quantityText = "1", disposition = "Available", refundAmountText = saleTotalText, noRefund = false } },
        });
        Assert.Equal(HttpStatusCode.OK, saleReturn.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId, operation = "OwnerContribution", amountText = "100", reason = "رأس مال اختبار تحديث", idempotencyKey = $"r2-refresh-modern-capital-{Guid.NewGuid():N}" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId, operation = "OwnerWithdrawal", amountText = "5", reason = "سحب اختبار تحديث", idempotencyKey = $"r2-refresh-modern-withdrawal-{Guid.NewGuid():N}" })).StatusCode);
        var transferResponse = await client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId, destinationAccountId = walletId, operation = "Transfer", amountText = "3", reason = "تحويل بين حسابين لاختبار التحديث", idempotencyKey = $"r2-refresh-modern-transfer-{Guid.NewGuid():N}" });
        Assert.True(transferResponse.StatusCode == HttpStatusCode.OK, await transferResponse.Content.ReadAsStringAsync());

        var closedShiftResponse = await client.PostAsJsonAsync($"/api/cash-financial/shifts/{shiftId}/close", new { countedClosingText = "8", reason = "فرق نقدية موثق للاختبار" });
        Assert.Equal(HttpStatusCode.OK, closedShiftResponse.StatusCode);
        Assert.Equal("NeedsReview", (await closedShiftResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var reviewedShiftResponse = await client.PostAsJsonAsync($"/api/cash-financial/shifts/{shiftId}/review", new { reviewNote = "تمت مراجعة الفرق دون تعديل الرصيد" });
        Assert.Equal(HttpStatusCode.OK, reviewedShiftResponse.StatusCode);
        Assert.Equal("Reviewed", (await reviewedShiftResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        var reconciliation = await client.PostAsJsonAsync("/api/cash-financial/reconciliations", new { accountId, businessDate, countedBalanceText = "8", reason = "مطابقة درج بعد جرد اختبار" });
        Assert.Equal(HttpStatusCode.OK, reconciliation.StatusCode);

        var recurring = await client.PostAsJsonAsync("/api/cash-financial/recurring-expenses", new
        {
            name = "تعريف مصروف دوري للتحديث", categoryId = expenseCategoryId, suggestedAccountId = accountId,
            expectedAmountText = "80", cadence = "Monthly", dueDay = businessDate.Day, startsOn = businessDate,
        });
        Assert.Equal(HttpStatusCode.OK, recurring.StatusCode);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        return await CaptureModernFinancialFingerprintAsync(verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>());
    }

    private static async Task<string> CaptureModernFinancialFingerprintAsync(PharmaCoreDbContext db)
    {
        var accounts = await db.FinancialAccounts.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.StoreLocationId, row.Name, row.PaymentFeeMode, row.PaymentFeeValue, row.PaymentFeeBearer, row.IsActive, row.IsDefault }).ToListAsync();
        var documents = await db.FinancialDocuments.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.Kind, row.Status, row.Amount, row.MovementId, row.ReversalMovementId, row.IdempotencyKey }).ToListAsync();
        var movements = await db.AccountMovements.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.AccountId, row.MovementType, row.Amount, row.AmountText, row.IdempotencyKey, row.ReversesMovementId }).ToListAsync();
        var sales = await db.SaleDocuments.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.Total, row.Subtotal, row.InvoiceDiscountAmount, row.Status }).ToListAsync();
        var saleLines = await db.SaleLines.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.SaleDocumentId, row.QuantityText, row.ExactQuantityNumerator, row.ExactQuantityDenominator, row.GrossAmount, row.LineDiscountAmount, row.AllocatedInvoiceDiscountAmount, row.LineTotal, row.OriginalUnitPrice, row.UnitPrice }).ToListAsync();
        var allocations = await db.SalePaymentAllocations.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.SaleDocumentId, row.AccountId, row.Amount, row.CustomerFeeAmount, row.PharmacyFeeAmount, row.FeePolicySnapshot }).ToListAsync();
        var returns = await db.SaleReturns.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.OriginalSaleId, row.Status }).ToListAsync();
        // A newer legacy snapshot may legitimately refresh an untouched legacy-only opening position.
        // Fingerprint every stock balance that has modern posted movements, plus its opening baseline,
        // so the compatibility assertion protects live effects without rejecting source-owned changes.
        var modernStockIdentityIds = await db.StockMovements.AsNoTracking()
            .Where(row => row.State == StockMovementState.Posted)
            .Select(row => row.StockIdentityId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync();
        var stockBalances = await db.StockBalances.AsNoTracking().Where(row => modernStockIdentityIds.Contains(row.StockIdentityId)).OrderBy(row => row.Id).Select(row => new { row.Id, row.StockIdentityId, row.Quantity, row.ExactQuantityNumerator, row.ExactQuantityDenominator }).ToListAsync();
        var stockMovements = await db.StockMovements.AsNoTracking().Where(row => modernStockIdentityIds.Contains(row.StockIdentityId)).OrderBy(row => row.Id).Select(row => new { row.Id, row.StockIdentityId, row.MovementType, row.Quantity, row.ExactQuantityNumerator, row.ExactQuantityDenominator, row.SourceDocumentId }).ToListAsync();
        var protectedOpeningBaselines = await db.OpeningStockBaselines.AsNoTracking().Where(row => modernStockIdentityIds.Contains(row.StockIdentityId)).OrderBy(row => row.Id).Select(row => new { row.Id, row.StockIdentityId, row.RawQuantityText, row.NormalizedQuantity, row.ExactQuantityNumerator, row.ExactQuantityDenominator, row.SourceSnapshotReference }).ToListAsync();
        var recurring = await db.RecurringExpenseDefinitions.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.Name, row.ExpectedAmount, row.IsActive }).ToListAsync();
        var shifts = await db.CashierShifts.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.AccountId, row.Status, row.OpeningCount, row.ExpectedClosing, row.CountedClosing, row.Variance, row.ReviewNote }).ToListAsync();
        var reconciliations = await db.CashBalanceReconciliations.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.AccountId, row.BusinessDate, row.BookBalance, row.CountedBalance, row.Variance, row.Reason }).ToListAsync();
        return JsonSerializer.Serialize(new { accounts, documents, movements, sales, saleLines, allocations, returns, stockBalances, stockMovements, protectedOpeningBaselines, recurring, shifts, reconciliations });
    }

    private static async Task<byte[]> FingerprintAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        return await SHA256.HashDataAsync(stream);
    }

    private static async Task DropIsolatedLocalDbAnalysisDatabaseAsync(string databaseName)
    {
        await using var connection = new SqlConnection("Server=(localdb)\\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true;Initial Catalog=master;Connect Timeout=15");
        await connection.OpenAsync();
        var quotedName = "[" + databaseName.Replace("]", "]]", StringComparison.Ordinal) + "]";
        await using var command = new SqlCommand($"IF DB_ID(N'{databaseName.Replace("'", "''", StringComparison.Ordinal)}') IS NOT NULL BEGIN ALTER DATABASE {quotedName} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {quotedName}; END", connection) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync();
        SqlConnection.ClearAllPools();
    }

    [Fact]
    public async Task Unified_refresh_runs_all_domains_and_reuses_completed_snapshot_without_duplicates()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-unified-{Guid.NewGuid():N}"); Directory.CreateDirectory(backupDirectory);
        try
        {
            foreach (var name in new[] { "snapshot-a.bak", "snapshot-b.bak", "snapshot-concurrent.bak" }) await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), name);
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            using var firstResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-a.bak" });
            Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
            var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Completed", first.GetProperty("status").GetString());
            Assert.Equal("Completed", first.GetProperty("sourceStageStatus").GetString());
            Assert.Equal("Completed", first.GetProperty("productsStageStatus").GetString());
            Assert.Equal("Completed", first.GetProperty("inventoryStageStatus").GetString());
            Assert.Equal("Completed", first.GetProperty("businessStageStatus").GetString());
            Assert.True(first.GetProperty("productsResult").ValueKind == JsonValueKind.Object);
            Assert.True(first.GetProperty("inventoryResult").ValueKind == JsonValueKind.Object);
            Assert.True(first.GetProperty("businessResult").ValueKind == JsonValueKind.Object);
            var workflowId = first.GetProperty("id").GetGuid();
            using var state = await client.GetAsync($"/api/legacy-import/workflows/{workflowId}");
            Assert.Equal(HttpStatusCode.OK, state.StatusCode);
            using var latest = await client.GetAsync("/api/legacy-import/workflows/latest");
            Assert.Equal(HttpStatusCode.OK, latest.StatusCode);

            using var repeatedResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-a.bak" });
            Assert.Equal(HttpStatusCode.OK, repeatedResponse.StatusCode);
            var repeated = await repeatedResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(workflowId, repeated.GetProperty("id").GetGuid());
            Assert.Equal(first.GetProperty("legacyImportRunId").GetGuid(), repeated.GetProperty("legacyImportRunId").GetGuid());
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await db.LegacyImportRuns.CountAsync());
            Assert.Equal(3, await db.LegacyFinancialEvidence.CountAsync());
            Assert.Equal(2, await db.LegacyProductMappings.CountAsync());
            Assert.Equal(1, await db.UnifiedLegacyRefreshExecutions.CountAsync());
            Assert.Equal(0, await db.AccountMovements.CountAsync());
            Assert.Equal(0, await db.CustomerReceivables.CountAsync());
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Refresh_rejects_incompatible_expected_lineage_before_changing_the_accepted_baseline()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-lineage-{Guid.NewGuid():N}"); Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-a.bak"), "snapshot-a");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173"); await LoginAsync(client);
            using var accepted = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-a.bak" });
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            await using var beforeScope = factory.Services.CreateAsyncScope();
            var beforeDb = beforeScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var beforeSnapshot = await beforeDb.LegacyImportSourceSnapshots.SingleAsync(row => row.IsCurrentBaseline);
            var beforeRunId = beforeSnapshot.RunId;
            var beforeLineage = beforeSnapshot.SourceLineageId;
            using var rejected = await client.PostAsJsonAsync("/api/legacy-import/refresh", new
            {
                backupFileName = "snapshot-a.bak",
                expectedSourceLineageId = "incompatible-fixture-lineage"
            });
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
            await using var afterScope = factory.Services.CreateAsyncScope();
            var afterDb = afterScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var afterSnapshots = await afterDb.LegacyImportSourceSnapshots.ToListAsync();
            var afterBaseline = Assert.Single(afterSnapshots, row => row.IsCurrentBaseline);
            Assert.Equal(beforeRunId, afterBaseline.RunId);
            Assert.Equal(beforeLineage, afterBaseline.SourceLineageId);
            Assert.Equal("fixture-lineage", afterBaseline.SourceLineageId);
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Unified_refresh_rejects_older_backup_and_does_not_run_domain_stages()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-unified-order-{Guid.NewGuid():N}"); Directory.CreateDirectory(backupDirectory);
        try
        {
            foreach (var name in new[] { "snapshot-new.bak", "snapshot-old.bak" }) await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), name);
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173"); await LoginAsync(client);
            using var newestResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-new.bak" });
            Assert.Equal(HttpStatusCode.OK, newestResponse.StatusCode);
            Assert.Equal("Completed", (await newestResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
            await using var beforeScope = factory.Services.CreateAsyncScope();
            var beforeDb = beforeScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var productCount = await beforeDb.CatalogProducts.CountAsync();
            var stockCount = await beforeDb.StockBalances.CountAsync();
            using var olderResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-old.bak" });
            Assert.Equal(HttpStatusCode.OK, olderResponse.StatusCode);
            var older = await olderResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Rejected", older.GetProperty("status").GetString());
            Assert.Equal("OlderSnapshot", older.GetProperty("failureCode").GetString());
            Assert.Equal("Pending", older.GetProperty("productsStageStatus").GetString());
            await using var afterScope = factory.Services.CreateAsyncScope();
            var afterDb = afterScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(productCount, await afterDb.CatalogProducts.CountAsync());
            Assert.Equal(stockCount, await afterDb.StockBalances.CountAsync());
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Unified_refresh_retry_resumes_at_failed_stage_and_keeps_completed_stage_results()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-unified-retry-{Guid.NewGuid():N}"); Directory.CreateDirectory(backupDirectory);
        try
        {
            foreach (var name in new[] { "snapshot-a.bak", "snapshot-b.bak" }) await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), name);
            await using var factory = new LegacyImportFixtureFactory(backupDirectory, failBusinessImportOnce: true);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173"); await LoginAsync(client);
            using var failedResponse = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-a.bak" });
            Assert.Equal(HttpStatusCode.OK, failedResponse.StatusCode);
            var failed = await failedResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Failed", failed.GetProperty("status").GetString());
            Assert.Equal("Completed", failed.GetProperty("productsStageStatus").GetString());
            Assert.Equal("Completed", failed.GetProperty("inventoryStageStatus").GetString());
            Assert.Equal("Failed", failed.GetProperty("businessStageStatus").GetString());
            var importedProductCount = failed.GetProperty("productsResult").GetProperty("importedCount").GetInt32();
            var workflowId = failed.GetProperty("id").GetGuid();
            await using (var interruptedScope = factory.Services.CreateAsyncScope())
            {
                var interruptedDb = interruptedScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                var interruptedExecution = await interruptedDb.UnifiedLegacyRefreshExecutions.SingleAsync(row => row.Id == workflowId);
                interruptedExecution.Status = PharmaCore.Api.Modules.LegacyImport.Entities.UnifiedLegacyRefreshStatus.Running;
                interruptedExecution.FailureCode = null;
                await interruptedDb.SaveChangesAsync();
            }
            using var retryResponse = await client.PostAsync($"/api/legacy-import/workflows/{workflowId}/retry", null);
            Assert.Equal(HttpStatusCode.OK, retryResponse.StatusCode);
            var retried = await retryResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Completed", retried.GetProperty("status").GetString());
            Assert.Equal(importedProductCount, retried.GetProperty("productsResult").GetProperty("importedCount").GetInt32());
            Assert.Equal(2, retried.GetProperty("attemptCount").GetInt32());
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await db.LegacyImportRuns.CountAsync());
            Assert.Equal(3, await db.LegacyFinancialEvidence.CountAsync());
            Assert.Equal(1, await db.UnifiedLegacyRefreshExecutions.CountAsync());
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Unified_legacy_refresh_is_disabled_in_post_cutover_mode()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-unified-mode-{Guid.NewGuid():N}"); Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-a.bak"), "fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory, mode: "PostCutover");
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173"); await LoginAsync(client);
            using var mode = await client.GetAsync("/api/legacy-import/mode");
            Assert.Equal("PostCutover", (await mode.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mode").GetString());
            using var response = await client.PostAsJsonAsync("/api/legacy-import/workflows", new { backupFileName = "snapshot-a.bak" });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.UnifiedLegacyRefreshExecutions.CountAsync());
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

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

            Guid modernFinancialDocumentId;
            Guid modernMovementId;
            decimal modernMovementAmount;
            await using (var preservationScope = factory.Services.CreateAsyncScope())
            {
                var preservationDb = preservationScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                var owner = await preservationDb.UserAccounts.SingleAsync(row => row.Username == "owner");
                var now = DateTimeOffset.UtcNow;
                var fixtureKey = Guid.NewGuid().ToString("N");
                var store = new StoreLocation { Id = Guid.NewGuid(), Code = $"R2-REFRESH-{fixtureKey}", NameAr = "مخزن اختبار تحديث النسخة", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
                var account = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = "درج اختبار حماية التحديث", Currency = "EGP", IsActive = true, CreatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
                var category = new FinancialCategory { Id = Guid.NewGuid(), Kind = FinancialCategoryKind.Expense, Code = $"R2_REFRESH_TEST_{fixtureKey}", NameAr = "مصروف اختبار التحديث", IsActive = true, IsOperatingResult = true, CreatedAtUtc = now, UpdatedAtUtc = now };
                modernFinancialDocumentId = Guid.NewGuid();
                modernMovementId = Guid.NewGuid();
                modernMovementAmount = -12.75m;
                var document = new FinancialDocument { Id = modernFinancialDocumentId, DocumentNumber = $"R2R-{fixtureKey[..8]}", Kind = FinancialDocumentKind.Expense, CategoryId = category.Id, AccountId = account.Id, BusinessDate = DateOnly.FromDateTime(now.UtcDateTime), Amount = 12.75m, AmountText = "12.75", Description = "اختبار حفظ مستند مالي حديث", Status = FinancialDocumentStatus.Posted, MovementId = modernMovementId, IdempotencyKey = $"r2-refresh-expense-preservation-{fixtureKey}", CreatedByUserId = owner.Id, PostedByUserId = owner.Id, CreatedAtUtc = now, PostedAtUtc = now };
                var movement = new AccountMovement { Id = modernMovementId, AccountId = account.Id, MovementType = FinancialMovementType.Expense, Amount = modernMovementAmount, AmountText = "-12.75", SourceModule = "CashFinancial", SourceDocumentId = modernFinancialDocumentId.ToString(), IdempotencyKey = $"r2-refresh-expense-movement-{fixtureKey}", BusinessDate = document.BusinessDate, ClassificationCode = "OPERATING_EXPENSE", ActorUserId = owner.Id, CreatedAtUtc = now };
                preservationDb.AddRange(store, account, category, document, movement);
                await preservationDb.SaveChangesAsync();
            }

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
            var preservedDocument = await db.FinancialDocuments.AsNoTracking().SingleAsync(row => row.Id == modernFinancialDocumentId);
            var preservedMovement = await db.AccountMovements.AsNoTracking().SingleAsync(row => row.Id == modernMovementId);
            Assert.Equal(FinancialDocumentStatus.Posted, preservedDocument.Status);
            Assert.Equal(modernMovementAmount, preservedMovement.Amount);
            Assert.Equal("-12.75", preservedMovement.AmountText);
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
            foreach (var name in new[] { "snapshot-a.bak", "snapshot-expiry-change.bak" }) await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), $"sanitized stock fixture {name}");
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
            await using (var postingLock = await db.Database.BeginTransactionAsync())
            {
                await using var lockCommand = db.Database.GetDbConnection().CreateCommand();
                lockCommand.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
                lockCommand.CommandText = "SELECT id FROM stock_identities WHERE id = @id FOR UPDATE";
                var idParameter = lockCommand.CreateParameter(); idParameter.ParameterName = "id"; idParameter.Value = identity.Id; lockCommand.Parameters.Add(idParameter);
                await using (var lockReader = await lockCommand.ExecuteReaderAsync()) Assert.True(await lockReader.ReadAsync());
                var refreshWhileLocked = client.PostAsync($"/api/legacy-import/runs/{runId}/inventory", null);
                await Task.Delay(250);
                Assert.False(refreshWhileLocked.IsCompleted);
                await postingLock.CommitAsync();
                using var serializedRefresh = await refreshWhileLocked;
                Assert.Equal(HttpStatusCode.OK, serializedRefresh.StatusCode);
            }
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

            var newerRun = await RefreshAsync(client, "snapshot-expiry-change.bak");
            Assert.True(newerRun.GetProperty("isCurrentBaseline").GetBoolean());
            using var changedIdentityRefresh = await client.PostAsync($"/api/legacy-import/runs/{newerRun.GetProperty("id").GetGuid()}/inventory", null);
            Assert.True(changedIdentityRefresh.StatusCode == HttpStatusCode.OK, await changedIdentityRefresh.Content.ReadAsStringAsync());
            var changedIdentityResult = await changedIdentityRefresh.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(changedIdentityResult.GetProperty("movementProtectedPositions").GetInt32() >= 1);
            Assert.Equal(1, await db.StockIdentities.CountAsync(i => i.CatalogProductId == product.Id));
            Assert.Equal("9", (await db.StockBalances.SingleAsync(b => b.StockIdentityId == identity.Id)).ExactQuantityNumerator);
            Assert.Equal(1, await db.LegacyStockSnapshots.CountAsync(item => item.TargetStockIdentityId == identity.Id && item.ReconciliationStatus == PharmaCore.Api.Modules.Inventory.Entities.ReconciliationStatus.Discrepant));

            using var staleRefresh = await client.PostAsync($"/api/legacy-import/runs/{runId}/inventory", null);
            Assert.Equal(HttpStatusCode.Conflict, staleRefresh.StatusCode);
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Business_import_preserves_customer_supplier_company_and_supplier_product_evidence_without_financial_effects()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-business-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(backupDirectory, "snapshot-business.bak"), "sanitized business fixture");
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var run = await RefreshAsync(client, "snapshot-business.bak");
            var runId = run.GetProperty("id").GetGuid();
            using var promote = await client.PostAsync($"/api/legacy-import/runs/{runId}/products", null);
            Assert.True(promote.StatusCode == HttpStatusCode.OK, await promote.Content.ReadAsStringAsync());
            using var preview = await client.GetAsync($"/api/legacy-import/runs/{runId}/business");
            Assert.True(preview.StatusCode == HttpStatusCode.OK, await preview.Content.ReadAsStringAsync());
            var previewResult = await preview.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, previewResult.GetProperty("customers").GetProperty("readyRows").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("suppliers").GetProperty("supplierReadyRows").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("suppliers").GetProperty("productSupplierReadyRows").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("companyReferencesPreserved").GetInt32());
            Assert.Equal(3, previewResult.GetProperty("financialEvidenceRowsPreserved").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("purchases").GetProperty("purchaseDocuments").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("purchases").GetProperty("returnDocuments").GetInt32());
            Assert.Equal(2, previewResult.GetProperty("purchases").GetProperty("linesImported").GetInt32());
            Assert.Equal(2, previewResult.GetProperty("purchases").GetProperty("unresolvedUnits").GetInt32());
            Assert.Equal(0, previewResult.GetProperty("purchases").GetProperty("unlinkedLines").GetInt32());
            Assert.Equal(2, previewResult.GetProperty("sales").GetProperty("saleDocuments").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("sales").GetProperty("returnDocuments").GetInt32());
            Assert.Equal(4, previewResult.GetProperty("sales").GetProperty("linesImported").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("sales").GetProperty("anonymousWalkInSales").GetInt32());
            Assert.Equal(2, previewResult.GetProperty("sales").GetProperty("linkedReturnLines").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("sales").GetProperty("duplicateOriginalLineReferences").GetInt32());
            Assert.Equal(2, previewResult.GetProperty("sales").GetProperty("classificationsPreserved").GetInt32());
            Assert.Equal(1, previewResult.GetProperty("sales").GetProperty("historicalEmployeeRecordsPreserved").GetInt32());
            Assert.Equal(3, previewResult.GetProperty("sales").GetProperty("mappedCashiers").GetInt32());
            Assert.Equal(3, previewResult.GetProperty("sales").GetProperty("mappedInsertActors").GetInt32());

            using var imported = await client.PostAsync($"/api/legacy-import/runs/{runId}/business", null);
            Assert.True(imported.StatusCode == HttpStatusCode.OK, await imported.Content.ReadAsStringAsync());
            var result = await imported.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, result.GetProperty("customers").GetProperty("importedRows").GetInt32());
            Assert.Equal(1, result.GetProperty("suppliers").GetProperty("suppliersImported").GetInt32());
            Assert.Equal(1, result.GetProperty("suppliers").GetProperty("productSuppliersImported").GetInt32());
            Assert.Equal(2, result.GetProperty("purchases").GetProperty("documentsImported").GetInt32());
            Assert.Equal(1, result.GetProperty("purchases").GetProperty("temporaryHeadersPreserved").GetInt32());
            Assert.Equal(1, result.GetProperty("purchases").GetProperty("temporaryLinesPreserved").GetInt32());
            Assert.Equal(3, result.GetProperty("sales").GetProperty("documentsImported").GetInt32());
            Assert.Equal(1, result.GetProperty("sales").GetProperty("mappedCustomers").GetInt32());
            Assert.Equal(1, result.GetProperty("sales").GetProperty("anonymousWalkInSales").GetInt32());
            Assert.Equal(2, result.GetProperty("sales").GetProperty("linkedReturnLines").GetInt32());
            Assert.Equal(1, result.GetProperty("sales").GetProperty("financialEvidenceRowsPreserved").GetInt32());
            var financial = result.GetProperty("financial");
            Assert.Equal(3, financial.GetProperty("archivedRows").GetInt32());
            Assert.Equal(1, financial.GetProperty("financialTransactions").GetInt32());
            Assert.Equal(2, financial.GetProperty("partyHistoryRows").GetInt32());
            Assert.True(financial.GetProperty("relationshipOccurrences").GetInt32() > 0);
            Assert.True(financial.GetProperty("matchedRelationships").GetInt32() > 0);
            Assert.True(financial.GetProperty("unmatchedRelationships").GetInt32() > 0);
            Assert.Equal(3, financial.GetProperty("rowsAwaitingReview").GetInt32());

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var customer = await db.Customers.SingleAsync(item => item.LegacySourceId == "1" && item.LegacySourceTable == "Customer");
            Assert.Equal("C-1", customer.Code);
            Assert.Equal("عميل اختبار", customer.NameAr);
            Assert.Equal("01000000000", customer.Mobile);
            Assert.False(customer.IsActive);
            Assert.False(customer.CreditEligible);
            Assert.True(customer.LegacyLifecycleReviewRequired);

            var supplier = await db.Suppliers.SingleAsync(item => item.LegacySourceId == "1" && item.LegacySourceTable == "Vendor");
            Assert.Equal(SupplierLifecycle.Blocked, supplier.Lifecycle);
            Assert.Equal("V-1", supplier.Code);
            Assert.Equal("01000000001", supplier.Mobile);
            Assert.Equal("0", supplier.LegacyActiveRaw);
            var association = await db.SupplierProductAssociations.SingleAsync(item => item.LegacySourceSystem == "fixture-lineage");
            Assert.True(association.IsActive);
            Assert.Null(association.LastBuyPrice);
            Assert.Equal("12.50", association.LegacyBuyPriceRaw);
            Assert.Equal("5", association.LegacyDiscount1Raw);
            Assert.Equal(0, await db.StockMovements.CountAsync());
            Assert.Equal(0, await db.PurchaseDocuments.CountAsync());
            Assert.Equal(0, await db.CustomerReceivables.CountAsync());
            Assert.Equal(2, await db.LegacyPurchaseEvidence.CountAsync());
            Assert.Equal(2, await db.LegacyPurchaseLineEvidence.CountAsync());
            Assert.Equal(1, await db.LegacyPurchaseEvidence.CountAsync(item => item.DocumentKind == "PurchaseReturn" && item.HistoricalStatus == "HistoricalUnposted"));
            Assert.Contains("back_number", (await db.LegacyPurchaseEvidence.SingleAsync(item => item.DocumentKind == "Purchase")).RawHeaderJson, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(3, await db.LegacySalesEvidence.CountAsync());
            Assert.Equal(4, await db.LegacySalesLineEvidence.CountAsync());
            Assert.Equal(0, await db.SaleDocuments.CountAsync());
            Assert.Equal(0, await db.SaleReturns.CountAsync());
            Assert.Equal(0, await db.AccountMovements.CountAsync());
            Assert.Equal(3, await db.LegacyFinancialEvidence.CountAsync());
            Assert.Equal(0, await db.CustomerReceivableAdjustments.CountAsync());
            var snapshotIdForEmployee = await db.LegacyImportSourceSnapshots.Where(snapshot => snapshot.RunId == runId).Select(snapshot => snapshot.Id).SingleAsync();
            var legacyProduct = await db.CatalogProducts.SingleAsync(item => item.LegacySourceTable == "Products" && item.LegacySourceId == "1");
            db.LegacyArchiveRows.AddRange(
                new PharmaCore.Api.Modules.LegacyImport.Entities.LegacyArchiveRow { Id = Guid.NewGuid(), SourceSnapshotId = snapshotIdForEmployee, SourceTable = "Product_Amount", RowOrdinal = 1001, SourceKeyJson = null, RowFingerprint = new string('a', 64), DataJson = "{\"product_id\":\"1\",\"insert_date\":\"2026-07-11T19:53:08.2900000\",\"update_date\":\"2026-12-01T10:00:00.0000000\",\"amount\":\"10\"}" },
                new PharmaCore.Api.Modules.LegacyImport.Entities.LegacyArchiveRow { Id = Guid.NewGuid(), SourceSnapshotId = snapshotIdForEmployee, SourceTable = "Sales_details", RowOrdinal = 1002, SourceKeyJson = "{\"details_id\":\"s-1\"}", RowFingerprint = new string('b', 64), DataJson = "{\"product_id\":\"1\",\"insert_date\":\"2026-03-01T10:00:00.0000000\",\"sell_price\":\"15.00\"}" },
                new PharmaCore.Api.Modules.LegacyImport.Entities.LegacyArchiveRow { Id = Guid.NewGuid(), SourceSnapshotId = snapshotIdForEmployee, SourceTable = "Back_Sales_details", RowOrdinal = 1003, SourceKeyJson = "{\"id\":\"r-1\"}", RowFingerprint = new string('c', 64), DataJson = "{\"product_id\":\"1\",\"insert_date\":\"2025-03-01T10:00:00.0000000\",\"back_amount\":\"1\"}" },
                new PharmaCore.Api.Modules.LegacyImport.Entities.LegacyArchiveRow { Id = Guid.NewGuid(), SourceSnapshotId = snapshotIdForEmployee, SourceTable = "Purchase_details", RowOrdinal = 1004, SourceKeyJson = null, RowFingerprint = new string('d', 64), DataJson = "{\"product_id\":\"1\",\"buy_price\":\"8.50\"}" });
            await db.SaveChangesAsync();
            using var productArchiveHistory = await client.GetAsync($"/api/legacy-import/products/{legacyProduct.Id}/archive-history?page=1&pageSize=2");
            Assert.Equal(HttpStatusCode.OK, productArchiveHistory.StatusCode);
            var productArchiveResult = await productArchiveHistory.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(4, productArchiveResult.GetProperty("totalCount").GetInt32());
            var newestRows = productArchiveResult.GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal(2, newestRows.Length);
            Assert.Equal("Product_Amount", newestRows[0].GetProperty("sourceTable").GetString());
            Assert.Equal("Sales_details", newestRows[1].GetProperty("sourceTable").GetString());
            using var olderProductArchiveHistory = await client.GetAsync($"/api/legacy-import/products/{legacyProduct.Id}/archive-history?page=2&pageSize=2");
            Assert.Equal(HttpStatusCode.OK, olderProductArchiveHistory.StatusCode);
            var olderRows = (await olderProductArchiveHistory.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray().ToArray();
            Assert.Equal("Back_Sales_details", olderRows[0].GetProperty("sourceTable").GetString());
            Assert.Equal("Purchase_details", olderRows[1].GetProperty("sourceTable").GetString());
            Assert.Empty(olderRows[1].GetProperty("sourceKey").EnumerateObject());

            var employeeEvidence = await db.LegacyBusinessObservations.SingleAsync(item => item.SourceSnapshotId == snapshotIdForEmployee && item.SourceTable == "Employee");
            Assert.DoesNotContain("pass", employeeEvidence.RawDataJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("username", employeeEvidence.RawDataJson, StringComparison.OrdinalIgnoreCase);
            var saleArchive = await db.LegacySalesEvidence.SingleAsync(item => item.SourceTable == "Sales_header" && item.SourceRecordId == "sales_id=100");
            var anonymousArchive = await db.LegacySalesEvidence.SingleAsync(item => item.SourceTable == "Sales_header" && item.SourceRecordId == "sales_id=101");
            Assert.Equal("RegisteredCustomer", saleArchive.CustomerAttribution);
            Assert.Equal("WalkInCashSale", anonymousArchive.CustomerAttribution);
            Assert.Equal("0", JsonDocument.Parse(anonymousArchive.RawHeaderJson).RootElement.GetProperty("customer_id").GetString());
            var archivedReturns = await db.LegacySalesEvidence.Include(item => item.Lines).SingleAsync(item => item.SourceTable == "Back_sales_header");
            Assert.Equal(2, archivedReturns.Lines.Count(item => item.OriginalSaleLineId.HasValue));
            Assert.All(archivedReturns.Lines, line => { Assert.Equal("100", line.OriginalSalesSourceId); Assert.Equal("10", line.OriginalDetailsSourceId); });

            using var financialHistory = await client.GetAsync("/api/cash-financial/legacy/evidence?sourceTable=Gedo_Financial&page=1&pageSize=10");
            Assert.Equal(HttpStatusCode.OK, financialHistory.StatusCode);
            var historyPage = await financialHistory.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, historyPage.GetProperty("totalCount").GetInt32());
            var evidenceId = historyPage.GetProperty("items")[0].GetProperty("id").GetGuid();
            using var financialDetail = await client.GetAsync($"/api/cash-financial/legacy/evidence/{evidenceId}");
            Assert.Equal(HttpStatusCode.OK, financialDetail.StatusCode);
            var detail = await financialDetail.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("UnclassifiedAccountingDirection", detail.GetProperty("classificationStatus").GetString());
            Assert.Equal("100", detail.GetProperty("sourceFields").GetProperty("gf_id").GetString());
            using var deferFinancial = await client.PutAsJsonAsync($"/api/cash-financial/legacy/evidence/{evidenceId}/review", new { reviewNote = "اتجاه القيد يحتاج مستند مؤيد" });
            Assert.Equal(HttpStatusCode.OK, deferFinancial.StatusCode);
            var deferred = await deferFinancial.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("ReviewedDeferred", deferred.GetProperty("reviewStatus").GetString());
            Assert.Equal("اتجاه القيد يحتاج مستند مؤيد", deferred.GetProperty("reviewNote").GetString());
            using var reconciliation = await client.GetAsync($"/api/cash-financial/legacy/reconciliation/{runId}");
            Assert.Equal(HttpStatusCode.OK, reconciliation.StatusCode);
            var reconciliationResult = await reconciliation.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(0, reconciliationResult.GetProperty("openingBalancesPosted").GetInt32());

            using var repeatedBusinessImport = await client.PostAsync($"/api/legacy-import/runs/{runId}/business", null);
            Assert.Equal(HttpStatusCode.OK, repeatedBusinessImport.StatusCode);
            await using var repeatedScope = factory.Services.CreateAsyncScope();
            var repeatedDb = repeatedScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(3, await repeatedDb.LegacyFinancialEvidence.CountAsync());
            Assert.Equal(0, await repeatedDb.AccountMovements.CountAsync());
            var repeatedEvidence = await repeatedDb.LegacyFinancialEvidence.SingleAsync(item => item.Id == evidenceId);
            Assert.Equal("ReviewedDeferred", repeatedEvidence.ReviewStatus);
            Assert.Equal("اتجاه القيد يحتاج مستند مؤيد", repeatedEvidence.ReviewNote);

            using var salesHistory = await client.GetAsync("/api/sales/legacy?page=1&pageSize=10&kind=SalesReturn&from=2026-03-01&to=2026-03-01&customerSearch=نقد");
            Assert.Equal(HttpStatusCode.OK, salesHistory.StatusCode);
            var returnArchive = await salesHistory.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, returnArchive.GetProperty("totalCount").GetInt32());
            var returnArchiveId = returnArchive.GetProperty("items")[0].GetProperty("id").GetGuid();
            using var returnDetailResponse = await client.GetAsync($"/api/sales/legacy/{returnArchiveId}");
            Assert.Equal(HttpStatusCode.OK, returnDetailResponse.StatusCode);
            var returnDetail = await returnDetailResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, returnDetail.GetProperty("lines").GetArrayLength());
            Assert.All(returnDetail.GetProperty("lines").EnumerateArray(), line => Assert.True(line.GetProperty("originalSaleDocumentId").GetGuid() != Guid.Empty));
            using var salesSearch = await client.GetAsync("/api/sales/legacy?page=1&pageSize=10&search=100");
            Assert.Equal(HttpStatusCode.OK, salesSearch.StatusCode);
            Assert.True((await salesSearch.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt32() >= 1);

            using var history = await client.GetAsync("/api/purchases/legacy?page=1&pageSize=10&kind=PurchaseReturn");
            Assert.Equal(HttpStatusCode.OK, history.StatusCode);
            var returnHistory = await history.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, returnHistory.GetProperty("totalCount").GetInt32());
            var historyId = returnHistory.GetProperty("items")[0].GetProperty("id").GetGuid();
            using var historyDetail = await client.GetAsync($"/api/purchases/legacy/{historyId}");
            Assert.Equal(HttpStatusCode.OK, historyDetail.StatusCode);
            Assert.Equal(1, (await historyDetail.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines").GetArrayLength());
            using var filteredHistory = await client.GetAsync($"/api/purchases/legacy?kind=PurchaseReturn&from=2026-02-01&to=2026-02-01&search=RET-900&supplierId={supplier.Id}");
            Assert.Equal(HttpStatusCode.OK, filteredHistory.StatusCode);
            Assert.Equal(1, (await filteredHistory.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt32());

            using var repeat = await client.PostAsync($"/api/legacy-import/runs/{runId}/business", null);
            Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
            var replay = await repeat.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, replay.GetProperty("customers").GetProperty("unchangedRows").GetInt32());
            Assert.Equal(1, replay.GetProperty("suppliers").GetProperty("suppliersUnchanged").GetInt32());
            Assert.Equal(1, replay.GetProperty("suppliers").GetProperty("productSuppliersUnchanged").GetInt32());
            Assert.Equal(0, replay.GetProperty("purchases").GetProperty("documentsImported").GetInt32());
            Assert.Equal(2, replay.GetProperty("purchases").GetProperty("linesImported").GetInt32());
            Assert.Equal(0, replay.GetProperty("sales").GetProperty("documentsImported").GetInt32());
            Assert.Equal(4, replay.GetProperty("sales").GetProperty("linesImported").GetInt32());
            Assert.Equal(2, await db.LegacyPurchaseEvidence.CountAsync());
            Assert.Equal(2, await db.LegacyPurchaseLineEvidence.CountAsync());
            Assert.Equal(3, await db.LegacySalesEvidence.CountAsync());
            Assert.Equal(4, await db.LegacySalesLineEvidence.CountAsync());
            Assert.Equal(1, await db.Customers.CountAsync(item => item.LegacySourceSystem == "fixture-lineage"));
            Assert.Equal(1, await db.Suppliers.CountAsync(item => item.LegacySourceSystem == "fixture-lineage"));
            Assert.Equal(1, await db.SupplierProductAssociations.CountAsync(item => item.LegacySourceSystem == "fixture-lineage"));
        }
        finally { if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true); }
    }

    [Fact]
    public async Task Business_refresh_preserves_manual_customer_supplier_and_supplier_product_decisions()
    {
        var backupDirectory = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-business-refresh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(backupDirectory);
        try
        {
            foreach (var name in new[] { "snapshot-business.bak", "snapshot-business-update.bak" }) await File.WriteAllTextAsync(Path.Combine(backupDirectory, name), name);
            await using var factory = new LegacyImportFixtureFactory(backupDirectory);
            await ResetAsync(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            await LoginAsync(client);

            var first = await RefreshAsync(client, "snapshot-business.bak");
            var firstId = first.GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/legacy-import/runs/{firstId}/products", null)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/legacy-import/runs/{firstId}/business", null)).StatusCode);

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var customer = await db.Customers.SingleAsync(item => item.LegacySourceId == "1");
            var supplier = await db.Suppliers.SingleAsync(item => item.LegacySourceId == "1");
            var association = await db.SupplierProductAssociations.SingleAsync(item => item.LegacySourceSystem == "fixture-lineage");
            customer.NameAr = "تصحيح يدوي للعميل"; customer.Phone = "01000000099"; customer.IsActive = true; customer.LegacyLifecycleReviewRequired = false;
            supplier.Lifecycle = SupplierLifecycle.Active;
            supplier.Phone = "01000000098";
            association.SupplierProductCode = "MANUAL-CODE"; association.LastBuyPrice = 77.25m; association.IsActive = true;
            await db.SaveChangesAsync();

            // Seed modern R3 data directly in this isolated PostgreSQL harness, then run the same later legacy business refresh.
            var ownerId = await db.UserAccounts.Where(item => item.Username == "owner").Select(item => item.Id).SingleAsync();
            var employeeId = Guid.NewGuid();
            var obligationId = Guid.NewGuid();
            var documentId = Guid.NewGuid();
            var movementId = Guid.NewGuid();
            var paymentId = Guid.NewGuid();
            var employee = new Employee { Id = employeeId, EmployeeCode = $"R3-PRES-{Guid.NewGuid():N}"[..20], NameAr = "موظف مرتب حديث", MonthlySalary = 900.25m, Status = EmploymentStatus.Active, StatusSource = EmploymentStatusSource.Modern, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow };
            db.Employees.Add(employee);
            db.MonthlySalaryObligations.Add(new MonthlySalaryObligation { Id = obligationId, EmployeeId = employeeId, Year = 2026, Month = 12, AgreedAmount = 900.25m, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedByUserId = ownerId });
            var storeId = Guid.NewGuid();
            var accountId = Guid.NewGuid();
            db.StoreLocations.Add(new StoreLocation { Id = storeId, Code = $"R3-PRES-{Guid.NewGuid():N}"[..20], NameAr = "مخزن راتب حديث", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = ownerId, UpdatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow });
            var account = new FinancialAccount { Id = accountId, StoreLocationId = storeId, Type = FinancialAccountType.CashDrawer, Name = "درج راتب حديث", Currency = "EGP", IsActive = true, CreatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow };
            db.FinancialAccounts.Add(account);
            var salaryCategoryId = await db.FinancialCategories.Where(item => item.Code == "SALARIES").Select(item => item.Id).SingleAsync();
            var salaryDocument = new FinancialDocument { Id = documentId, DocumentNumber = $"EXP-{Guid.NewGuid():N}"[..24], Kind = FinancialDocumentKind.Expense, CategoryId = salaryCategoryId, AccountId = accountId, BusinessDate = new DateOnly(2026, 12, 17), Amount = 300m, AmountText = "300", Description = "راتب شهري حديث", EmployeeId = employeeId, SupportingDocumentReference = $"SALARY:2026-12:{employeeId:N}", Status = FinancialDocumentStatus.Draft, IdempotencyKey = $"r3-preserve-{Guid.NewGuid():N}", CreatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow };
            db.FinancialDocuments.Add(salaryDocument);
            await db.SaveChangesAsync();
            var movement = new AccountMovement { Id = movementId, AccountId = accountId, MovementType = FinancialMovementType.Expense, Amount = -300m, AmountText = "-300", SourceModule = "CashFinancial", SourceDocumentId = "FD:" + documentId.ToString("N"), IdempotencyKey = "financial-document:" + documentId.ToString("N"), OperatorReference = salaryDocument.SupportingDocumentReference, Reason = salaryDocument.Description, BusinessDate = salaryDocument.BusinessDate, ClassificationCode = "SALARIES", ActorUserId = ownerId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = DateTimeOffset.UtcNow };
            db.AccountMovements.Add(movement);
            salaryDocument.MovementId = movementId;
            salaryDocument.Status = FinancialDocumentStatus.Posted;
            salaryDocument.PostedByUserId = ownerId;
            salaryDocument.PostedAtUtc = DateTimeOffset.UtcNow;
            db.SalaryPayments.Add(new SalaryPayment { Id = paymentId, ObligationId = obligationId, FinancialDocumentId = documentId, Amount = 300m, PaymentDate = new DateOnly(2026, 12, 17), IdempotencyKey = $"salary-r3-preserve-{Guid.NewGuid():N}", CreatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();

            var later = await RefreshAsync(client, "snapshot-business-update.bak");
            Assert.True(later.GetProperty("isCurrentBaseline").GetBoolean());
            var laterId = later.GetProperty("id").GetGuid();
            using var import = await client.PostAsync($"/api/legacy-import/runs/{laterId}/business", null);
            Assert.True(import.StatusCode == HttpStatusCode.OK, await import.Content.ReadAsStringAsync());
            var result = await import.Content.ReadFromJsonAsync<JsonElement>();
            var reasons = result.GetProperty("exceptions").EnumerateArray().Select(item => item.GetProperty("reason").GetString()).ToArray();
            Assert.Contains("ManualCustomerCorrectionPreservedWhereSourceFieldsChanged", reasons);
            Assert.Contains("ManualSupplierProductCodeCorrectionPreserved", reasons);
            await db.Entry(customer).ReloadAsync(); await db.Entry(supplier).ReloadAsync(); await db.Entry(association).ReloadAsync();

            Assert.Equal("تصحيح يدوي للعميل", customer.NameAr);
            Assert.Equal("01000000099", customer.Phone);
            Assert.True(customer.IsActive);
            Assert.False(customer.LegacyLifecycleReviewRequired);
            Assert.Equal(SupplierLifecycle.Active, supplier.Lifecycle);
            Assert.Equal("01000000098", supplier.Phone);
            Assert.Equal("MANUAL-CODE", association.SupplierProductCode);
            Assert.Equal(77.25m, association.LastBuyPrice);
            Assert.True(association.IsActive);
            Assert.Equal("13.00", association.LegacyBuyPriceRaw);
            Assert.Equal(900.25m, await db.Employees.Where(item => item.Id == employeeId).Select(item => item.MonthlySalary).SingleAsync());
            Assert.Equal(900.25m, await db.MonthlySalaryObligations.Where(item => item.Id == obligationId).Select(item => item.AgreedAmount).SingleAsync());
            Assert.Equal(1, await db.SalaryPayments.CountAsync(item => item.Id == paymentId && item.ObligationId == obligationId && item.FinancialDocumentId == documentId));
            Assert.Equal(-300m, await db.AccountMovements.Where(item => item.Id == movementId).Select(item => item.Amount).SingleAsync());
            var refreshedSalaryDocument = await db.FinancialDocuments.SingleAsync(item => item.Id == documentId);
            Assert.Equal(FinancialDocumentStatus.Posted, refreshedSalaryDocument.Status);
            Assert.Equal(movementId, refreshedSalaryDocument.MovementId);
            Assert.Equal(1, await db.Customers.CountAsync(item => item.LegacySourceSystem == "fixture-lineage"));
            Assert.Equal(1, await db.Suppliers.CountAsync(item => item.LegacySourceSystem == "fixture-lineage"));
            Assert.Equal(1, await db.SupplierProductAssociations.CountAsync(item => item.LegacySourceSystem == "fixture-lineage"));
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
            client.Timeout = TimeSpan.FromMinutes(20);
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
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE legacy_unified_refresh_executions, legacy_financial_evidence_links, legacy_financial_evidence, legacy_sales_line_evidence, legacy_sales_evidence, legacy_purchase_line_evidence, legacy_purchase_evidence, legacy_stock_snapshots, opening_stock_baselines, legacy_business_observations, legacy_store_observations, legacy_inventory_observations, legacy_product_observations, legacy_import_changes, legacy_product_mappings, legacy_import_source_snapshots, legacy_import_runs, stock_movements, stock_balances, stock_identities, store_locations, supplier_product_associations, suppliers, customers, product_sale_prices, product_packaging_levels, product_packaging_definitions, product_identifiers, catalog_products, unit_definitions, financial_accounts, sale_returns, sale_return_lines, sale_documents, sale_lines, sale_payment_allocations, sale_print_attempts, sale_checkout_attempts, purchase_documents, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك استيراد الاختبار", "Owner1234!"));
    }
}

public sealed class LegacyImportFixtureFactory : PharmaCoreWebApplicationFactory
{
    public LegacyImportFixtureFactory(string backupDirectory, bool failBusinessImportOnce = false, string mode = "PreCutover", bool readRealBackupSets = false, string? analysisDirectory = null, string? sourceLineageId = null)
    {
        BackupDirectory = backupDirectory;
        FailBusinessImportOnce = failBusinessImportOnce;
        Mode = mode;
        ReadRealBackupSets = readRealBackupSets;
        AnalysisDirectory = analysisDirectory;
        SourceLineageId = sourceLineageId;
    }

    public string BackupDirectory { get; }
    public bool FailBusinessImportOnce { get; }
    public string Mode { get; }
    public bool ReadRealBackupSets { get; }
    public string? AnalysisDirectory { get; }
    public string? SourceLineageId { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("LegacyImport:BackupDirectory", BackupDirectory);
        builder.UseSetting("LegacyImport:Mode", Mode);
        if (ReadRealBackupSets)
        {
            builder.UseSetting("LegacyImport:AnalysisDirectory", AnalysisDirectory ?? throw new InvalidOperationException("Real backup-set verification requires an isolated analysis directory."));
            builder.UseSetting("LegacyImport:SqlServerConnectionString", "Server=(localdb)\\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true;Initial Catalog=master;Connect Timeout=15");
            builder.UseSetting("LegacyImport:SourceLineageId", SourceLineageId ?? throw new InvalidOperationException("Real backup-set verification requires an explicit source lineage."));
            builder.UseSetting("LegacyImport:AnalysisDatabasePrefix", "PharmaCoreR2FinalCompatibility");
        }
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILegacySourceReader>();
            services.AddSingleton<ILegacySourceReader>(ReadRealBackupSets
                ? provider => new PositionSelectingSqlServerLegacySourceReader(provider.GetRequiredService<IOptions<LegacyImportOptions>>())
                : _ => new DeterministicLegacySourceReader());
            if (FailBusinessImportOnce)
            {
                services.RemoveAll<ILegacyBusinessImportService>();
                services.AddScoped<LegacyBusinessImportService>();
                services.AddSingleton<FailOnceBusinessImportControl>();
                services.AddScoped<ILegacyBusinessImportService>(provider => new FailOnceBusinessImportService(
                    provider.GetRequiredService<LegacyBusinessImportService>(), provider.GetRequiredService<FailOnceBusinessImportControl>()));
            }
        });
    }
}

public sealed class FailOnceBusinessImportControl
{
    private int failed;
    public bool TryFail() => Interlocked.Exchange(ref failed, 1) == 0;
}

public sealed class FailOnceBusinessImportService(ILegacyBusinessImportService inner, FailOnceBusinessImportControl control) : ILegacyBusinessImportService
{
    public Task<LegacyBusinessImportResponse> PreviewAsync(Guid runId, CancellationToken cancellationToken = default) => inner.PreviewAsync(runId, cancellationToken);
    public Task<LegacyBusinessImportResponse> ImportAsync(Guid runId, CancellationToken cancellationToken = default)
        => control.TryFail() ? throw new InvalidOperationException("sanitized test interruption") : inner.ImportAsync(runId, cancellationToken);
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
            "snapshot-expiry-change.bak" => new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero),
            "snapshot-business-update.bak" => new DateTimeOffset(2026, 1, 6, 0, 0, 0, TimeSpan.Zero),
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
            : new List<LegacyInventorySourceRow> { new("10", "{\"store_id\":1,\"product_id\":1,\"counter_id\":1}", $"fp-inventory-{fileName}", 1, 1, 1, null, "10", "12.50", "15.00", null, fileName == "snapshot-expiry-change.bak" ? "2029-01-01" : "2028-01-01", null, null) };
        var units = new List<LegacyUnitSourceRow> { new("1", "علبة", null, "1"), new("2", "شريط", null, "1"), new("3", "قرص", null, "1") };
        var stores = new[] { new LegacyStoreSourceRow("1", "1", "صيدلية اختبار", null, "1", inventory.Count, 1, 1) };
        var businessUpdate = fileName == "snapshot-business-update.bak";
        IReadOnlyList<LegacyBusinessSourceRow> businessRows = [
            Business("Customer", "1", new Dictionary<string, string?> { ["customer_id"] = "1", ["customer_code"] = "C-1", ["customer_name_ar"] = businessUpdate ? "عميل بعد التحديث" : "عميل اختبار", ["customer_name_en"] = "Test Customer", ["mobile"] = businessUpdate ? "01000000009" : "01000000000", ["tel"] = null, ["address"] = "عنوان اختبار", ["active"] = businessUpdate ? "1" : "0", ["deleted"] = "0", ["customer_current_money"] = "125.50" }),
            Business("Vendor", "1", new Dictionary<string, string?> { ["vendor_id"] = "1", ["vendor_code"] = "V-1", ["vendor_name_ar"] = businessUpdate ? "مورد بعد التحديث" : "مورد اختبار", ["vendor_name_en"] = "Test Supplier", ["mobile"] = "01000000001", ["tel"] = null, ["address"] = "عنوان مورد", ["company_code"] = "DIST-1", ["active"] = "0", ["deleted"] = "0", ["vendor_current_money"] = "250.00" }),
            Business("Companys", "1", new Dictionary<string, string?> { ["company_id"] = "1", ["company_code"] = "MFR-1", ["co_name_ar"] = "شركة اختبار", ["co_name_en"] = "Test Manufacturer", ["active"] = "1", ["deleted"] = "0" }),
            Business("Product_Vendor", "PV_id=1|product_id=1|vendor_id=1", new Dictionary<string, string?> { ["PV_id"] = "1", ["product_id"] = "1", ["vendor_id"] = "1", ["PV_code"] = businessUpdate ? "V-P-2" : "V-P-1", ["buy_price"] = businessUpdate ? "13.00" : "12.50", ["tax_price"] = "0", ["sell_price"] = "15.00", ["product_disc1"] = "5", ["product_disc2"] = "0", ["product_disc3"] = "0" }),
            Business("Gedo_customers", "1", new Dictionary<string, string?> { ["gc_id"] = "1", ["customer_id"] = "1", ["gf_id"] = "100", ["total"] = "125.50" }),
            Business("Gedo_Vendors", "1", new Dictionary<string, string?> { ["gv_id"] = "1", ["vendor_id"] = "1", ["gf_id"] = "101", ["total"] = "250.00" }),
            Business("Gedo_Financial", "gf_id=100", new Dictionary<string, string?> { ["gf_id"] = "100", ["sale_id"] = "100", ["amount"] = "15.00", ["type"] = "0" }),
            Business("Sale_classes", "sale_class_id=0", new Dictionary<string, string?> { ["sale_class_id"] = "0", ["sale_class_code"] = "0", ["sale_class_name"] = "تصنيف تاريخي غير مفكوك" }),
            Business("Sale_classes", "sale_class_id=1", new Dictionary<string, string?> { ["sale_class_id"] = "1", ["sale_class_code"] = "1", ["sale_class_name"] = "تصنيف تاريخي آخر غير مفكوك" }),
            Business("Employee", "4", new Dictionary<string, string?> { ["emp_id"] = "4", ["emp_code"] = "E-4", ["emp_name_ar"] = "كاشير تاريخي", ["emp_name_en"] = "Historical Cashier", ["job_id"] = "2" }),
            Business("Purchase_header", "purchase_id=500", new Dictionary<string, string?> { ["purchase_id"] = "500", ["vendor_id"] = "1", ["store_id"] = "1", ["bill_number"] = "INV-500", ["bill_date"] = "2026-01-01T00:00:00.0000000", ["total_bill"] = "12.50", ["back_number"] = "0", ["insert_uid"] = "4" }),
            Business("Purchase_details", "details_id=10|purchase_id=500", new Dictionary<string, string?> { ["details_id"] = "10", ["purchase_id"] = "500", ["product_id"] = "1", ["amount"] = "1.25", ["bouns"] = "0", ["counter_id"] = "9", ["buy_price"] = "10.00", ["sell_price"] = "15.00", ["exp_date"] = "2028-01-01T00:00:00.0000000" }),
            Business("Back_purchase_header", "back_purchase_id=900", new Dictionary<string, string?> { ["back_purchase_id"] = "900", ["vendor_id"] = "1", ["store_id"] = "1", ["bill_number"] = "RET-900", ["insert_date"] = "2026-02-01T00:00:00.0000000", ["total"] = "10.00", ["gf_id"] = "101" }),
            Business("Back_purchase_details", "back_purchase_id=900|details_id=10", new Dictionary<string, string?> { ["back_purchase_id"] = "900", ["details_id"] = "10", ["product_id"] = "1", ["amount"] = "1", ["counter_id"] = "9", ["buy_price"] = "10.00", ["exp_date"] = "2028-01-01T00:00:00.0000000" }),
            Business("Temp_Purchase_header", "temp_purchase_id=700", new Dictionary<string, string?> { ["temp_purchase_id"] = "700", ["vendor_id"] = "1", ["store_id"] = "1", ["bill_number"] = "TEMP-700" }),
            Business("Temp_Purchase_details", "details_id=1|temp_purchase_id=700", new Dictionary<string, string?> { ["details_id"] = "1", ["temp_purchase_id"] = "700", ["product_id"] = "1", ["amount"] = "1" })
            ,Business("Sales_header", "sales_id=100", new Dictionary<string, string?> { ["sales_id"] = "100", ["customer_id"] = "1", ["store_id"] = "1", ["bill_number"] = null, ["bill_date"] = null, ["insert_date"] = "2026-03-01T11:30:00.0000000", ["cashier_id"] = "4", ["insert_uid"] = "4", ["class"] = "1", ["gf_id"] = "100", ["total_bill"] = "15.00" })
            ,Business("Sales_details", "sales_id=100|details_id=10", new Dictionary<string, string?> { ["sales_id"] = "100", ["details_id"] = "10", ["product_id"] = "1", ["amount"] = "1", ["sale_unit"] = "3", ["sale_unit_change"] = "30", ["sell_price"] = "15.00", ["total_sell"] = "15.00" })
            ,Business("Sales_header", "sales_id=101", new Dictionary<string, string?> { ["sales_id"] = "101", ["customer_id"] = "0", ["store_id"] = "1", ["bill_number"] = null, ["bill_date"] = null, ["insert_date"] = "2026-03-01T11:45:00.0000000", ["cashier_id"] = "4", ["insert_uid"] = "4", ["class"] = "0", ["total_bill"] = "15.00" })
            ,Business("Sales_details", "sales_id=101|details_id=11", new Dictionary<string, string?> { ["sales_id"] = "101", ["details_id"] = "11", ["product_id"] = "1", ["amount"] = "1", ["sale_unit"] = "3", ["sale_unit_change"] = "30", ["sell_price"] = "15.00", ["total_sell"] = "15.00" })
            ,Business("Back_sales_header", "back_sales_id=200", new Dictionary<string, string?> { ["back_sales_id"] = "200", ["customer_id"] = "0", ["store_id"] = "1", ["bill_number"] = null, ["bill_date"] = null, ["insert_date"] = "2026-03-01T12:00:00.0000000", ["cashier_id"] = "4", ["insert_uid"] = "4" })
            ,Business("Back_Sales_details", "back_sales_details_id=1", new Dictionary<string, string?> { ["back_sales_details_id"] = "1", ["back_sales_id"] = "200", ["sales_id"] = "100", ["details_id"] = "10", ["product_id"] = "1", ["back_amount"] = "0.5", ["back_unit"] = "3", ["back_unit_change"] = "30", ["sell_price"] = "15.00", ["exp_date"] = null })
            ,Business("Back_Sales_details", "back_sales_details_id=2", new Dictionary<string, string?> { ["back_sales_details_id"] = "2", ["back_sales_id"] = "200", ["sales_id"] = "100", ["details_id"] = "10", ["product_id"] = "1", ["back_amount"] = "0.5", ["back_unit"] = "3", ["back_unit_change"] = "30", ["sell_price"] = "15.00", ["exp_date"] = null })
        ];
        var archiveTables = fileName is "snapshot-stream.bak" or "snapshot-stream-incomplete.bak" ? new[] { new LegacyArchiveTableSource("FixtureStream", "{}", fileName == "snapshot-stream.bak" ? 501 : 502, []) } : Array.Empty<LegacyArchiveTableSource>();
        var snapshot = new LegacySourceSnapshotData("fixture-lineage", "SanitizedLegacy", fileName, fingerprint, "fixture-analysis", "fixture-schema-v1", true, 2, backupStartedAtUtc, products, inventory, units, stores, businessRows, archiveTables, []);
        if (archiveTables.Length != 0) snapshot = snapshot with { ArchiveStreamFactory = StreamFixtureRows };
        return Task.FromResult(snapshot);
    }

    private static async IAsyncEnumerable<LegacyArchiveRowSource> StreamFixtureRows([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var ordinal = 1; ordinal <= 501; ordinal++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new LegacyArchiveRowSource("FixtureStream", ordinal, null, new string('a', 64), $"{{\"id\":{ordinal}}}");
        }
        await Task.CompletedTask;
    }

    private static LegacyBusinessSourceRow Business(string table, string sourceId, Dictionary<string, string?> values)
    {
        var json = JsonSerializer.Serialize(values);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
        var display = values.FirstOrDefault(item => item.Key.EndsWith("name_ar", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(item.Value)).Value;
        return new LegacyBusinessSourceRow(table, sourceId, JsonSerializer.Serialize(new { sourceId }), fingerprint, display, json);
    }

    private static LegacyProductSourceRow Product(string id, string? name, string internalCode, string fingerprint) => new(id, $"{{\"product_id\":{id}}}", fingerprint, name, null, null, $"P-{id}", null, internalCode, "1", null, null, null, null, "1", "2", "3", "3", "30", null, "15.00", "10.00", null, "1", "1", "1");
}

/// <summary>Test-only selector for the two real sets in the protected backup; production DI always uses newest-set selection.</summary>
public sealed class PositionSelectingSqlServerLegacySourceReader(IOptions<LegacyImportOptions> options) : ILegacySourceReader
{
    private readonly SqlServerLegacySourceReader inner = new(options);

    public Task<LegacySourceSnapshotData> ReadBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        var position = Path.GetFileName(backupFilePath) switch
        {
            "legacy-position-1.bak" => 1,
            "legacy-position-2.bak" => 2,
            _ => throw new InvalidOperationException("The isolated real-backup test only permits its two named backup-set inputs.")
        };
        return inner.ReadBackupSetForVerificationAsync(backupFilePath, position, cancellationToken);
    }
}
