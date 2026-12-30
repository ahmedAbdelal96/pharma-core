using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.IntegrationTests;

public sealed class InventoryAcceptanceTests
{
    [Fact]
    public async Task Shortages_preserve_exact_quantities_deduplicate_pending_and_require_reasoned_resolution()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف نواقص اختبار", identifiers = new[] { new { kind = "ProductCode", rawValue = "SHORT-001" } } });
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "علبة اختبار النواقص" });
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);
        var storeId = await CreateAndActivateStoreAsync(client, "SHORT-STORE", "مخزن النواقص");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var nearExpiry = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "ExpiryOnly", expiryDate = today.AddDays(60) });
        Assert.Equal(HttpStatusCode.Created, nearExpiry.StatusCode);
        var expired = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "ExpiryOnly", expiryDate = today.AddDays(-1) });
        Assert.Equal(HttpStatusCode.Created, expired.StatusCode);
        var expiringRows = await client.GetFromJsonAsync<JsonElement>("/api/inventory/stock-identities?expiringWithinDays=90&page=1&pageSize=25");
        Assert.Contains(expiringRows.GetProperty("items").EnumerateArray(), row => DateOnly.Parse(row.GetProperty("expiryDate").GetString()!) == today.AddDays(60));
        var expiredRows = await client.GetFromJsonAsync<JsonElement>("/api/inventory/stock-identities?expiryFilter=Expired&page=1&pageSize=25");
        Assert.Contains(expiredRows.GetProperty("items").EnumerateArray(), row => DateOnly.Parse(row.GetProperty("expiryDate").GetString()!) == today.AddDays(-1));

        var minimum = await client.PutAsJsonAsync("/api/inventory/minimum-stock", new { productId, storeId, unitDefinitionId = unitId, minimumQuantityText = "2.5", targetQuantityText = "4" });
        Assert.Equal(HttpStatusCode.OK, minimum.StatusCode);
        var automatic = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/shortages?storeId={storeId}&page=1&pageSize=25");
        var automaticRow = Assert.Single(automatic.GetProperty("items").EnumerateArray());
        Assert.Equal("Unknown", automaticRow.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, automaticRow.GetProperty("sellableQuantityText").ValueKind);

        var request = new { productId, storeId, unitDefinitionId = unitId, requestedQuantityText = "1.125", idempotencyKey = "shortage-exact-1", notes = "نفد عند البيع" };
        var created = await client.PostAsJsonAsync("/api/inventory/shortages", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("9/8", body.GetProperty("item").GetProperty("requestedQuantityText").GetString());
        var duplicate = await client.PostAsJsonAsync("/api/inventory/shortages", request with { idempotencyKey = "shortage-exact-2" });
        Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode);
        Assert.True((await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("alreadyPending").GetBoolean());
        var resolved = await client.PostAsJsonAsync($"/api/inventory/shortages/{body.GetProperty("item").GetProperty("id").GetGuid()}/resolve", new { reason = "تمت مراجعة الصنف" });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal("Resolved", (await resolved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var posCreated = await client.PostAsJsonAsync("/api/inventory/shortages/pos", request with { idempotencyKey = "shortage-pos-1" });
        Assert.Equal(HttpStatusCode.Created, posCreated.StatusCode);
        Assert.Equal("Pos", (await posCreated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("item").GetProperty("source").GetString());
        await using (var denyScope = factory.Services.CreateAsyncScope())
        {
            var db = denyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await db.UserAccounts.Select(row => row.Id).SingleAsync();
            var permissionId = await db.Permissions.Where(row => row.Code == "inventory.shortage.view").Select(row => row.Id).SingleAsync();
            db.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = ownerId, PermissionId = permissionId, IsGranted = false, Reason = "اختبار صلاحية النواقص", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = ownerId });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/inventory/shortages?storeId={storeId}&page=1&pageSize=25")).StatusCode);
    }

    [Fact]
    public async Task Purchase_receipts_reduce_shortage_remaining_only_as_sellable_stock_is_posted()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف اختبار توريد النقص", identifiers = new[] { new { kind = "ProductCode", rawValue = "SHORT-RECEIPT-001" } } });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "علبة توريد النقص" });
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);
        var storeId = await CreateAndActivateStoreAsync(client, "SHORT-RECEIPT-STORE", "مخزن توريد النقص");
        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = $"SHORT-{suffix}", nameAr = $"مورد توريد النقص {suffix}" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/suppliers/{supplierId}/products", new { catalogProductId = productId, lastBuyPrice = 10m })).StatusCode);

        var shortageResponse = await client.PostAsJsonAsync("/api/inventory/shortages", new { productId, storeId, unitDefinitionId = unitId, requestedQuantityText = "5", idempotencyKey = "shortage-receipt-1" });
        var shortageId = (await shortageResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("item").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, shortageResponse.StatusCode);
        var purchaseResponse = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = $"SHORT-RECEIPT-{suffix}", invoiceDate = "2026-12-21", idempotencyKey = $"shortage-purchase-{suffix}", lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "5", bonusQuantityText = "0", unitCost = 10m } } });
        Assert.Equal(HttpStatusCode.Created, purchaseResponse.StatusCode);
        var purchase = await purchaseResponse.Content.ReadFromJsonAsync<JsonElement>();
        var purchaseId = purchase.GetProperty("id").GetGuid();
        var purchaseLineId = purchase.GetProperty("lines")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/inventory/shortages/purchase-draft-links", new[] { new { shortageId, purchaseDocumentId = purchaseId, purchaseLineId, quantityText = "5" } })).StatusCode);
        await using (var draftScope = factory.Services.CreateAsyncScope())
        {
            var draftDb = draftScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await draftDb.StockMovements.CountAsync());
            Assert.Equal(0, await draftDb.AccountMovements.CountAsync());
        }
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/approve", null)).StatusCode);
        var stockIdentityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "Absent" });
        var stockIdentityId = (await stockIdentityResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, stockIdentityResponse.StatusCode);

        var firstReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "shortage-receipt-partial", lines = new[] { new { purchaseLineId, stockIdentityId, unitDefinitionId = unitId, quantityText = "2", bonusQuantityText = "0" } } });
        Assert.True(firstReceipt.StatusCode == HttpStatusCode.OK, await firstReceipt.Content.ReadAsStringAsync());
        var partialPage = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/shortages?storeId={storeId}&page=1&pageSize=25");
        var partial = Assert.Single(partialPage.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == shortageId);
        Assert.Equal("PartiallyFulfilled", partial.GetProperty("status").GetString());
        Assert.Equal("3", partial.GetProperty("remainingQuantityText").GetString());

        var finalReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "shortage-receipt-final", lines = new[] { new { purchaseLineId, stockIdentityId, unitDefinitionId = unitId, quantityText = "3", bonusQuantityText = "0" } } });
        Assert.True(finalReceipt.StatusCode == HttpStatusCode.OK, await finalReceipt.Content.ReadAsStringAsync());
        var completedPage = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/shortages?storeId={storeId}&page=1&pageSize=25");
        var completed = Assert.Single(completedPage.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == shortageId);
        Assert.Equal("ResolvedByStock", completed.GetProperty("status").GetString());
        Assert.Equal("0", completed.GetProperty("remainingQuantityText").GetString());
        var slowMoving = await client.GetFromJsonAsync<JsonElement>($"/api/reports/inventory/slow-moving?periodDays=30&storeId={storeId}&page=1&pageSize=25");
        var noSalesHistory = Assert.Single(slowMoving.GetProperty("items").EnumerateArray(), item => item.GetProperty("productId").GetGuid() == productId);
        Assert.Equal("NoVerifiedSalesHistory", noSalesHistory.GetProperty("activityStatus").GetString());
        Assert.Equal(0, noSalesHistory.GetProperty("verifiedLifetimeSaleLines").GetInt32());
        Assert.Equal(5m, decimal.Parse(noSalesHistory.GetProperty("quantityText").GetString()!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Historical_inventory_valuation_is_unavailable_before_tracking_and_queries_snapshots_after_it()
    {
        await using var factory = await CreateFactoryWithOwnerAsync(DateTimeOffset.UtcNow.AddDays(3));
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        DateOnly trackingStart;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var startedAt = await db.Database.SqlQuery<DateTimeOffset>($"SELECT tracking_started_at_utc AS \"Value\" FROM inventory_cost_snapshot_tracking WHERE id = true").SingleAsync();
            var calendar = scope.ServiceProvider.GetRequiredService<PharmaCore.Api.Common.Time.IPharmacyCalendar>();
            trackingStart = calendar.GetBusinessDate(startedAt);
        }

        var beforeTracking = await client.GetFromJsonAsync<JsonElement>($"/api/reports/inventory-valuation?asOfBusinessDate={trackingStart:yyyy-MM-dd}&page=1&pageSize=25");
        Assert.True(beforeTracking.GetProperty("isHistorical").GetBoolean());
        Assert.Equal(0, beforeTracking.GetProperty("totalCount").GetInt32());
        Assert.Contains("غير متاح", beforeTracking.GetProperty("historicalValuationStatus").GetString());

        var trackedDate = trackingStart.AddDays(1);
        var afterTracking = await client.GetFromJsonAsync<JsonElement>($"/api/reports/inventory-valuation?asOfBusinessDate={trackedDate:yyyy-MM-dd}&page=1&pageSize=25");
        Assert.True(afterTracking.GetProperty("isHistorical").GetBoolean());
        Assert.Equal(trackedDate.ToString("yyyy-MM-dd"), afterTracking.GetProperty("asOfBusinessDate").GetString());
        Assert.Contains("لقطات", afterTracking.GetProperty("historicalValuationStatus").GetString());
    }

    [Fact]
    public async Task Stock_read_flow_returns_explicit_unestablished_state_without_fabricating_zero()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "مخزون غير مثبت", identifiers = new[] { new { kind = "ProductCode", rawValue = "INV-001" } } });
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

    [Fact]
    public async Task Inventory_core_activates_modern_opening_and_posts_exact_operational_effects()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف أساس مخزون", identifiers = new[] { new { kind = "ProductCode", rawValue = "INV-CORE-001" } } });
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "وحدة أساس مخزون" });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "MAIN-INV", nameAr = "المخزن الرئيسي" });
        Assert.Equal(HttpStatusCode.Created, storeResponse.StatusCode);
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        Assert.Equal("Draft", store.GetProperty("lifecycle").GetString());
        Assert.True(store.GetProperty("concurrencyToken").GetUInt32() > 0);

        var identityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied", legacyCounterId = 17L });
        Assert.Equal(HttpStatusCode.Created, identityResponse.StatusCode);
        var identity = await identityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var identityId = identity.GetProperty("id").GetGuid();
        Assert.Equal("UnresolvedStore", identity.GetProperty("stockStatus").GetString());
        Assert.Equal("NO_APPROVED_OPENING_BALANCE", identity.GetProperty("evidenceSource").GetString());
        Assert.True(identity.GetProperty("concurrencyToken").GetUInt32() > 0);

        var storeRead = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stores?page=1&pageSize=25&search=MAIN-INV");
        Assert.Equal(store.GetProperty("concurrencyToken").GetUInt32(), Assert.Single(storeRead.GetProperty("items").EnumerateArray()).GetProperty("concurrencyToken").GetUInt32());
        var identityRead = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&page=1&pageSize=25");
        Assert.Equal(identity.GetProperty("concurrencyToken").GetUInt32(), Assert.Single(identityRead.GetProperty("items").EnumerateArray()).GetProperty("concurrencyToken").GetUInt32());

        var baselinePayload = new { stockIdentityId = identityId, unitDefinitionId = unitId, sourceType = "ManualModern", rawQuantityText = "0.125000000000000001", mappingVersion = "synthetic-v1", idempotencyKey = "opening-inv-core-001", reason = "دليل أساس اختباري" };
        var baselineResponse = await client.PostAsJsonAsync("/api/inventory/opening-balances", baselinePayload);
        Assert.Equal(HttpStatusCode.Created, baselineResponse.StatusCode);
        var baseline = await baselineResponse.Content.ReadFromJsonAsync<JsonElement>();
        var baselineId = baseline.GetProperty("id").GetGuid();
        Assert.Equal("0.125000000000000001", baseline.GetProperty("rawQuantityText").GetString());
        Assert.Equal("0.125000000000000001", baseline.GetProperty("normalizedQuantity").GetString());
        Assert.Equal("Draft", baseline.GetProperty("status").GetString());
        Assert.True(baseline.GetProperty("concurrencyToken").GetUInt32() > 0);

        var baselineRead = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/opening-balances?stockIdentityId={identityId}&page=1&pageSize=25");
        Assert.Equal(baseline.GetProperty("concurrencyToken").GetUInt32(), Assert.Single(baselineRead.GetProperty("items").EnumerateArray()).GetProperty("concurrencyToken").GetUInt32());

        var retry = await client.PostAsJsonAsync("/api/inventory/opening-balances", baselinePayload);
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);

        var activateStore = await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل المخزن الاختباري" });
        Assert.Equal(HttpStatusCode.OK, activateStore.StatusCode);
        var approval = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{baselineId}/approve", new { concurrencyToken = baseline.GetProperty("concurrencyToken").GetUInt32(), reason = "اعتماد رصيد حديث" });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        var approved = await approval.Content.ReadFromJsonAsync<JsonElement>();
        var activation = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{baselineId}/activate", new { concurrencyToken = approved.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل رصيد حديث" });
        Assert.True(activation.IsSuccessStatusCode, await activation.Content.ReadAsStringAsync());

        var beforeCostApproval = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&page=1&pageSize=25");
        var costReview = await client.GetFromJsonAsync<JsonElement>("/api/inventory/cost-review/opening?page=1&pageSize=25");
        var reviewRow = Assert.Single(costReview.GetProperty("items").EnumerateArray(), item => item.GetProperty("stockIdentityId").GetGuid() == identityId);
        var costApprovalPayload = new { concurrencyToken = reviewRow.GetProperty("concurrencyToken").GetUInt32(), acquisitionAmountText = "1.2345", reason = "فاتورة شراء أصلية للمراجعة الاختبارية", sourceEvidenceReference = "TEST-INVOICE-OPENING-1", idempotencyKey = "opening-cost-approval-inventory-1" };
        var costApproval = await client.PostAsJsonAsync($"/api/inventory/cost-review/opening/{reviewRow.GetProperty("costLayerId").GetGuid()}/approve", costApprovalPayload);
        Assert.Equal(HttpStatusCode.OK, costApproval.StatusCode);
        var costApprovalRetry = await client.PostAsJsonAsync($"/api/inventory/cost-review/opening/{reviewRow.GetProperty("costLayerId").GetGuid()}/approve", costApprovalPayload);
        Assert.Equal(HttpStatusCode.OK, costApprovalRetry.StatusCode);
        var changedEvidenceRetry = await client.PostAsJsonAsync($"/api/inventory/cost-review/opening/{reviewRow.GetProperty("costLayerId").GetGuid()}/approve", new { concurrencyToken = costApprovalPayload.concurrencyToken, acquisitionAmountText = costApprovalPayload.acquisitionAmountText, reason = "سبب مختلف", sourceEvidenceReference = costApprovalPayload.sourceEvidenceReference, idempotencyKey = costApprovalPayload.idempotencyKey });
        Assert.Equal(HttpStatusCode.Conflict, changedEvidenceRetry.StatusCode);
        var bulkRetry = await client.PostAsJsonAsync("/api/inventory/cost-review/opening/approve-bulk", new { items = new[] { new { costLayerId = reviewRow.GetProperty("costLayerId").GetGuid(), approval = costApprovalPayload } } });
        Assert.Equal(HttpStatusCode.OK, bulkRetry.StatusCode);
        var bulkRetryBody = await bulkRetry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, bulkRetryBody.GetProperty("approvedCount").GetInt32());
        Assert.Equal(0, bulkRetryBody.GetProperty("needsReviewCount").GetInt32());
        var costApprovalHistory = await client.GetFromJsonAsync<JsonElement>("/api/inventory/cost-review/opening/history?page=1&pageSize=25");
        var historyRow = Assert.Single(costApprovalHistory.GetProperty("items").EnumerateArray());
        Assert.Equal("TEST-INVOICE-OPENING-1", historyRow.GetProperty("sourceEvidenceReference").GetString());
        Assert.Equal("1.2345", historyRow.GetProperty("amountText").GetString());
        var afterCostApproval = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&page=1&pageSize=25");
        Assert.Equal(beforeCostApproval.GetProperty("items")[0].GetProperty("exactQuantityNumerator").GetString(), afterCostApproval.GetProperty("items")[0].GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal(beforeCostApproval.GetProperty("items")[0].GetProperty("exactQuantityDenominator").GetString(), afterCostApproval.GetProperty("items")[0].GetProperty("exactQuantityDenominator").GetString());

        var movement = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = unitId, movementType = "Adjustment", quantityText = "12345678901234567890.123456789012345678", sourceModule = "Synthetic", sourceDocumentId = "DOC-1", postingVersion = 1, idempotencyKey = "movement-inv-core-001", reason = "لا يجب أن يترحل" });
        Assert.Equal(HttpStatusCode.OK, movement.StatusCode);
        var movementBody = await movement.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("6172839450617283945061728394506172839", movementBody.GetProperty("exactQuantityNumerator").GetString());

        var countSessionResponse = await client.PostAsJsonAsync("/api/inventory/count-sessions", new { storeLocationId = storeId, scopeReference = "synthetic-scope", reason = "جرد اختباري" });
        Assert.Equal(HttpStatusCode.Created, countSessionResponse.StatusCode);
        var countSession = await countSessionResponse.Content.ReadFromJsonAsync<JsonElement>();
        var countSessionId = countSession.GetProperty("id").GetGuid();
        Assert.True(countSession.GetProperty("concurrencyToken").GetUInt32() > 0);
        var lineResponse = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{countSessionId}/lines", new { stockIdentityId = identityId, countedQuantityText = "1.250000000000000001" });
        Assert.True(lineResponse.StatusCode == HttpStatusCode.OK, await lineResponse.Content.ReadAsStringAsync());
        var countWithLine = await lineResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1.250000000000000001", countWithLine.GetProperty("lines")[0].GetProperty("countedQuantity").GetString());
        Assert.True(countWithLine.GetProperty("concurrencyToken").GetUInt32() > countSession.GetProperty("concurrencyToken").GetUInt32());

        var sessions = await client.GetFromJsonAsync<JsonElement>("/api/inventory/count-sessions?page=1&pageSize=25");
        Assert.Equal(1, sessions.GetProperty("totalCount").GetInt32());
        var sessionFromList = Assert.Single(sessions.GetProperty("items").EnumerateArray());
        Assert.Equal(countSessionId, sessionFromList.GetProperty("id").GetGuid());
        var sessionDetail = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{countSessionId}");
        Assert.Equal("1.250000000000000001", sessionDetail.GetProperty("lines")[0].GetProperty("countedQuantity").GetString());
        Assert.Equal(countWithLine.GetProperty("concurrencyToken").GetUInt32(), sessionDetail.GetProperty("concurrencyToken").GetUInt32());

        var countApproval = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{countSessionId}/approve", new { concurrencyToken = countWithLine.GetProperty("concurrencyToken").GetUInt32(), reason = "محاولة اعتماد قبل القرار" });
        Assert.Equal(HttpStatusCode.OK, countApproval.StatusCode);

        var currentStoreToken = store.GetProperty("concurrencyToken").GetUInt32();
        var staleStoreToken = currentStoreToken == 1 ? 2u : currentStoreToken - 1;
        var staleActivate = await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = staleStoreToken, reason = "توكن قديم" });
        Assert.Equal(HttpStatusCode.Conflict, staleActivate.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.True(await db.StockMovements.CountAsync() >= 1);
        var openingMovement = await db.StockMovements.SingleAsync(item => item.StockIdentityId == identityId && item.MovementType == StockMovementType.Opening);
        var countMovement = await db.StockMovements.SingleAsync(item => item.StockIdentityId == identityId && item.SourceDocumentId == $"COUNT:{countSessionId:N}");
        Assert.Equal(InventoryLossReason.CountCorrection, countMovement.LossReason);
        Assert.Equal(InventoryCostStatus.Unknown, openingMovement.CostStatus);
        Assert.Null(openingMovement.CostAmount);
        var openingCostEvent = await db.InventoryCostMovements.SingleAsync(item => item.StockMovementId == openingMovement.Id && item.Kind == InventoryCostMovementKind.Opening);
        Assert.Equal(InventoryCostStatus.Unknown, openingCostEvent.Status);
        Assert.Null(openingCostEvent.Amount);
        var approvedCostEvent = await db.InventoryCostMovements.SingleAsync(item => item.StockMovementId == openingMovement.Id && item.Kind == InventoryCostMovementKind.OpeningCostApproval);
        Assert.Equal(InventoryCostStatus.Verified, approvedCostEvent.Status);
        Assert.Equal(1.2345m, approvedCostEvent.Amount);
        Assert.Equal("TEST-INVOICE-OPENING-1", approvedCostEvent.SourceEvidenceReference);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync("UPDATE inventory_cost_movements SET amount = 1 WHERE id = {0}", openingCostEvent.Id));
        Assert.Equal(1, await db.StockBalances.CountAsync());
        Assert.Equal(1, await db.OpeningStockBaselines.CountAsync(item => item.Status == PharmaCore.Api.Modules.Inventory.Entities.OpeningBaselineStatus.Activated));
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name IN ('store_locations', 'stock_identities', 'stock_balances', 'stock_movements', 'opening_stock_baselines', 'stock_count_sessions', 'inventory_cost_layers') AND column_name = 'xmin'").SingleAsync());
        var reconciliation = await client.GetFromJsonAsync<JsonElement>("/api/inventory/reconciliation");
        Assert.Equal("MODERN_OPERATIONAL", reconciliation.GetProperty("status").GetString());
        Assert.Equal(1, reconciliation.GetProperty("activeModernStockPositions").GetInt32());
        Assert.Empty(reconciliation.GetProperty("productionCutoverBlockers").EnumerateArray());
    }

    [Fact]
    public async Task Opening_baseline_same_key_with_changed_payload_is_conflict_and_keeps_one_row()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-IDEMP-001", "MAIN-IDEMP-1");
        var payload = new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, sourceType = "ManualModern", rawQuantityText = "0.333", mappingVersion = "synthetic-v1", idempotencyKey = "opening-idempotency-001", reason = "حمولة أصلية" };
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/inventory/opening-balances", payload)).StatusCode);
        var changed = new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, sourceType = "LegacySnapshot", rawQuantityText = "0.333", mappingVersion = "synthetic-v2", idempotencyKey = "opening-idempotency-001", reason = "حمولة مختلفة" };
        var response = await client.PostAsJsonAsync("/api/inventory/opening-balances", changed);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1, await db.OpeningStockBaselines.CountAsync(item => item.IdempotencyKey == payload.idempotencyKey));
    }

    [Fact]
    public async Task Opening_cost_review_queue_keeps_cost_unknown_until_operator_approval()
    {
        await using var factory = await CreateFactoryWithOwnerAsync(DateTimeOffset.UtcNow.AddDays(3));
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var product = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف COST-REVIEW-BROWSER", identifiers = new[] { new { kind = "ProductCode", rawValue = "COST-REVIEW-BROWSER" } } });
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client, "علبة مراجعة التكلفة");
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);
        var storeId = await CreateAndActivateStoreAsync(client, "COST-REVIEW-STORE", "مخزن مراجعة التكلفة");
        var identity = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" });
        var identityId = (await identity.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ActivateOpeningAsync(client, identityId, unitId, "12.375", "opening-cost-review-browser");
        var review = await client.GetFromJsonAsync<JsonElement>("/api/inventory/cost-review/opening?page=1&pageSize=25");
        var row = Assert.Single(review.GetProperty("items").EnumerateArray(), item => item.GetProperty("stockIdentityId").GetGuid() == identityId);
        Assert.Equal("Unknown", row.GetProperty("costStatus").GetString());
        Assert.Equal("99", row.GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal("8", row.GetProperty("exactQuantityDenominator").GetString());
        var csv = string.Join("\r\n", "costLayerId,acquisitionAmount,reason,evidenceReference,idempotencyKey,concurrencyToken",
            $"{row.GetProperty("costLayerId").GetGuid()},89.5000,مستند شراء,INV-COST-CSV-01,cost-csv-valid,{row.GetProperty("concurrencyToken").GetUInt32()}",
            "not-a-layer,invalid,سبب,,cost-csv-invalid,0");
        using var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent(csv, System.Text.Encoding.UTF8, "text/csv"), "file", "opening-costs.csv");
        var previewResponse = await client.PostAsync("/api/inventory/cost-review/opening/import/preview", multipart);
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, preview.GetProperty("validCount").GetInt32());
        Assert.Equal(1, preview.GetProperty("rejectedCount").GetInt32());
        var unknownValuation = await client.GetFromJsonAsync<JsonElement>($"/api/reports/inventory-valuation?storeId={storeId}&costStatus=Unknown&page=1&pageSize=25");
        Assert.Equal(1, unknownValuation.GetProperty("unknownLayerCount").GetInt32());
        Assert.False(unknownValuation.GetProperty("isHistorical").GetBoolean());
        Assert.Contains("بتاريخ سابق", unknownValuation.GetProperty("historicalValuationStatus").GetString());
        Assert.Equal("99", unknownValuation.GetProperty("items")[0].GetProperty("remainingQuantityNumerator").GetString());
        var approvedCost = await client.PostAsJsonAsync($"/api/inventory/cost-review/opening/{row.GetProperty("costLayerId").GetGuid()}/approve", new { concurrencyToken = row.GetProperty("concurrencyToken").GetUInt32(), acquisitionAmountText = "89.5000", reason = "مراجعة مستند التكلفة في الاختبار", sourceEvidenceReference = "INV-COST-REVIEW-CSV-01", idempotencyKey = "cost-review-after-preview" });
        Assert.Equal(HttpStatusCode.OK, approvedCost.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var layerSnapshots = await db.InventoryCostLayerSnapshots.Where(item => item.CostLayerId == row.GetProperty("costLayerId").GetGuid())
                .OrderBy(item => item.Sequence).Select(item => new { Status = item.Status.ToString(), item.CapturedAtUtc, item.Sequence }).ToArrayAsync();
            Assert.Contains(layerSnapshots, item => item.Status == "Verified");
            Assert.Equal(layerSnapshots[0].CapturedAtUtc, layerSnapshots[^1].CapturedAtUtc);
            Assert.True(layerSnapshots[^1].Sequence > layerSnapshots[0].Sequence);
            var clock = scope.ServiceProvider.GetRequiredService<PharmaCore.Api.Common.Time.IClock>();
            var calendar = scope.ServiceProvider.GetRequiredService<PharmaCore.Api.Common.Time.IPharmacyCalendar>();
            var asOfDate = calendar.GetBusinessDate(clock.UtcNow);
            var historical = await client.GetFromJsonAsync<JsonElement>($"/api/reports/inventory-valuation?storeId={storeId}&asOfBusinessDate={asOfDate:yyyy-MM-dd}&page=1&pageSize=25");
            Assert.Equal(1, historical.GetProperty("totalCount").GetInt32());
            Assert.True(historical.GetProperty("items")[0].GetProperty("costStatus").GetString() == "Verified",
                $"Historical status was {historical.GetProperty("items")[0].GetProperty("costStatus").GetString()}; snapshots: {string.Join(";", layerSnapshots.Select(item => $"{item.Status}@{item.CapturedAtUtc:O}"))}");
            Assert.Equal("89.5", historical.GetProperty("knownValueText").GetString());
            Assert.Equal("99", historical.GetProperty("items")[0].GetProperty("remainingQuantityNumerator").GetString());
            Assert.True(historical.GetProperty("isHistorical").GetBoolean());
        }
        var knownValuation = await client.GetFromJsonAsync<JsonElement>($"/api/reports/inventory-valuation?storeId={storeId}&costStatus=Verified&page=1&pageSize=25");
        Assert.Equal(89.5m, decimal.Parse(knownValuation.GetProperty("knownValueText").GetString()!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(1, knownValuation.GetProperty("knownLayerCount").GetInt32());
        var valuationCsvResponse = await client.GetAsync($"/api/reports/inventory-valuation/export.csv?storeId={storeId}&costStatus=Verified&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, valuationCsvResponse.StatusCode);
        var valuationCsv = await valuationCsvResponse.Content.ReadAsStringAsync();
        Assert.Contains("تكلفة معروفة", valuationCsv);
        Assert.Contains("89.5000", valuationCsv);
    }

    [Fact]
    public async Task Historical_unknown_sale_cost_correction_is_audited_idempotent_and_does_not_rewrite_sale_snapshot()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "COST-HISTORICAL-CORRECTION", "MAIN-COST-CORRECTION", "Absent");
        var storePage = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stores?search=MAIN-COST-CORRECTION&page=1&pageSize=5");
        var store = Assert.Single(storePage.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{identity.StoreId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن تصحيح التكلفة" })).StatusCode);
        await ActivateOpeningAsync(client, identity.IdentityId, identity.UnitId, "2", "cost-correction-opening");
        var saleResponse = await client.PostAsJsonAsync("/api/inventory/movements", new
        {
            stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "Sale", quantityText = "1",
            sourceModule = "Sales", sourceDocumentId = "SALE-COST-CORRECTION", sourceLineId = "SALE-LINE-COST-CORRECTION",
            postingVersion = 1, idempotencyKey = "sale-cost-correction", reason = "بيع لاختبار تصحيح التكلفة التاريخية"
        });
        Assert.Equal(HttpStatusCode.OK, saleResponse.StatusCode);
        var saleMovement = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        Guid saleCostMovementId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var saleStockMovementId = saleMovement.GetProperty("id").GetGuid();
            var saleCost = await db.InventoryCostMovements.SingleAsync(item => item.StockMovementId == saleStockMovementId && item.Kind == InventoryCostMovementKind.SaleIssue);
            Assert.Equal(InventoryCostStatus.Unknown, saleCost.Status);
            Assert.Null(saleCost.Amount);
            saleCostMovementId = saleCost.Id;
        }

        var correctionRequest = new { costAmountText = "1.2345", reason = "فاتورة موثقة بعد البيع", sourceEvidenceReference = "INV-HIST-COST-001", idempotencyKey = "cost-correction-once" };
        var correctionResponse = await client.PostAsJsonAsync($"/api/inventory/cost-review/historical/{saleCostMovementId}/correct", correctionRequest);
        Assert.Equal(HttpStatusCode.OK, correctionResponse.StatusCode);
        Assert.False((await correctionResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("wasAlreadyRecorded").GetBoolean());
        var retryResponse = await client.PostAsJsonAsync($"/api/inventory/cost-review/historical/{saleCostMovementId}/correct", correctionRequest);
        Assert.Equal(HttpStatusCode.OK, retryResponse.StatusCode);
        Assert.True((await retryResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("wasAlreadyRecorded").GetBoolean());
        var changed = await client.PostAsJsonAsync($"/api/inventory/cost-review/historical/{saleCostMovementId}/correct", new { costAmountText = "2.0000", correctionRequest.reason, correctionRequest.sourceEvidenceReference, idempotencyKey = correctionRequest.idempotencyKey });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var original = await db.InventoryCostMovements.SingleAsync(item => item.Id == saleCostMovementId);
            Assert.Null(original.Amount);
            Assert.Equal(InventoryCostStatus.Unknown, original.Status);
            var correction = await db.InventoryCostMovements.SingleAsync(item => item.Kind == InventoryCostMovementKind.HistoricalCostCorrection && item.OriginalCostMovementId == saleCostMovementId);
            Assert.Equal(1.2345m, correction.Amount);
            Assert.Equal("INV-HIST-COST-001", correction.SourceEvidenceReference);
            Assert.Equal("فاتورة موثقة بعد البيع", correction.Reason);
            Assert.NotNull(await db.SecurityAuditLogs.SingleOrDefaultAsync(item => item.ResourceId == saleCostMovementId.ToString() && item.Action == "historical_cost_correct"));
        }
        var costing = await client.GetFromJsonAsync<JsonElement>($"/api/reports/costing-summary?from=2026-01-01&to=2026-12-31&storeId={identity.StoreId}");
        Assert.Equal("1.2345", costing.GetProperty("releasedCostText").GetString());
        Assert.Equal("1.2345", costing.GetProperty("netCogsText").GetString());
        Assert.False(costing.GetProperty("hasSaleLines").GetBoolean());
        Assert.False(costing.GetProperty("saleCostMovementReconciliationComplete").GetBoolean());
        // This test posts an Inventory sale movement directly. It deliberately does not create a
        // Sales-owned invoice line, so inventory cost evidence cannot be certified as complete
        // sale COGS for the reporting period.
        Assert.False(costing.GetProperty("saleCostCoverageComplete").GetBoolean(), costing.ToString());
        var cogsCsv = await client.GetAsync($"/api/reports/costing-summary/export.csv?from=2026-01-01&to=2026-12-31&storeId={identity.StoreId}");
        Assert.Equal(HttpStatusCode.OK, cogsCsv.StatusCode);
        var cogsContent = await cogsCsv.Content.ReadAsStringAsync();
        Assert.Contains("لا توجد سطور بيع", cogsContent);
        Assert.Contains("تطابق تكلفة سطور البيع مع حركات المخزون", cogsContent);
        Assert.Contains("1.2345", cogsContent);
        var cogsXlsx = await client.GetAsync($"/api/reports/costing-summary/export.xlsx?from=2026-01-01&to=2026-12-31&storeId={identity.StoreId}");
        Assert.Equal(HttpStatusCode.OK, cogsXlsx.StatusCode);
        Assert.Contains("spreadsheetml", cogsXlsx.Content.Headers.ContentType?.MediaType ?? "");
    }

    [Fact]
    public async Task Negative_inventory_adjustments_require_and_preserve_a_loss_classification()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var product = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف اختبار تصنيف الشطب" });
        var productId = (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client, "علبة اختبار التصنيف");
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);
        var storeId = await CreateAndActivateStoreAsync(client, "LOSS-STORE", "مخزن اختبار الشطب");
        var identity = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" });
        var identityId = (await identity.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ActivateOpeningAsync(client, identityId, unitId, "5", "loss-opening-1");

        var missingClass = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = unitId, movementType = "Adjustment", quantityText = "-1", sourceModule = "inventory", sourceDocumentId = "LOSS-001", idempotencyKey = "loss-missing-class", reason = "خصم بلا تصنيف" });
        Assert.Equal(HttpStatusCode.BadRequest, missingClass.StatusCode);
        var posted = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = unitId, movementType = "Adjustment", quantityText = "-1", sourceModule = "inventory", sourceDocumentId = "LOSS-001", idempotencyKey = "loss-damage-1", reason = "تلف مثبت أثناء الفحص", lossReason = "DamageWriteOff" });
        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        var body = await posted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DamageWriteOff", body.GetProperty("lossReason").GetString());
        Assert.Equal("-1", body.GetProperty("exactQuantityNumerator").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var movement = await db.StockMovements.SingleAsync(x => x.Id == body.GetProperty("id").GetGuid());
        Assert.Equal(InventoryLossReason.DamageWriteOff, movement.LossReason);
        Assert.Equal(InventoryCostStatus.Unknown, movement.CostStatus);
        var businessTime = await client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!, CultureInfo.InvariantCulture);
        var operatingResult = await client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        var currentPeriod = operatingResult.GetProperty("current");
        Assert.Equal("0", currentPeriod.GetProperty("knownInventoryLossesText").GetString());
        Assert.Equal(1, currentPeriod.GetProperty("unknownLossCostCount").GetInt32());
        Assert.False(currentPeriod.GetProperty("operatingResultComplete").GetBoolean());
        Assert.Equal(JsonValueKind.Null, currentPeriod.GetProperty("operatingResultText").ValueKind);
    }

    [Fact]
    public async Task Inventory_posting_uses_approved_packaging_direction_and_preserves_repeating_rational_balance()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف حركة علبة وشريط وقرص" });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var box = await CreateUnitAsync(client, "علبة حركة");
        var strip = await CreateUnitAsync(client, "شريط حركة");
        var tablet = await CreateUnitAsync(client, "قرص حركة");
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = box, unitsPerReferenceUnit = "1", sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = strip, unitsPerReferenceUnit = "3", sellable = true, purchasable = true }, new { levelOrder = 3, unitDefinitionId = tablet, unitsPerReferenceUnit = "30", sellable = true, purchasable = true } } });
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draft.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(), reason = "اعتماد تعريف الحركة" })).StatusCode);

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "MAIN-CONVERSION", nameAr = "مخزن التحويل" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن التحويل" })).StatusCode);

        var identityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = box, batchIdentityStatus = "NotSupplied" });
        var identity = await identityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var identityId = identity.GetProperty("id").GetGuid();
        var opening = await client.PostAsJsonAsync("/api/inventory/opening-balances", new { stockIdentityId = identityId, unitDefinitionId = box, sourceType = "ManualModern", rawQuantityText = "1", mappingVersion = "conversion-v1", idempotencyKey = "conversion-opening-1", reason = "رصيد علبة" });
        var openingBody = await opening.Content.ReadFromJsonAsync<JsonElement>();
        var approved = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{openingBody.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = openingBody.GetProperty("concurrencyToken").GetUInt32(), reason = "اعتماد رصيد الحركة" });
        var approvedBody = await approved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/opening-balances/{openingBody.GetProperty("id").GetGuid()}/activate", new { concurrencyToken = approvedBody.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل رصيد الحركة" })).StatusCode);

        var partialSale = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = strip, movementType = "Sale", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "SALE-PARTIAL", sourceLineId = "LINE-PARTIAL", postingVersion = 1, idempotencyKey = "sale-conversion-partial", reason = "شريط واحد = ثلث علبة" });
        Assert.Equal(HttpStatusCode.OK, partialSale.StatusCode);
        var partialSaleBody = await partialSale.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("-1/3", partialSaleBody.GetProperty("quantity").GetString());
        var partialStock = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&page=1&pageSize=25");
        var partialStockItem = Assert.Single(partialStock.GetProperty("items").EnumerateArray());
        Assert.Equal("2/3", partialStockItem.GetProperty("quantity").GetString());
        Assert.Equal(JsonValueKind.Null, partialStockItem.GetProperty("quantityDecimal").ValueKind);
        Assert.Equal("2", partialStockItem.GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal("3", partialStockItem.GetProperty("exactQuantityDenominator").GetString());
        var partialDetail = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock/{productId}");
        Assert.Contains("2 شريط حركة", partialDetail.GetProperty("positions")[0].GetProperty("quantityDisplay").GetString());
        var partialReversal = await client.PostAsJsonAsync($"/api/inventory/movements/{partialSaleBody.GetProperty("id").GetGuid()}/reverse", new { reason = "إلغاء الشريط الاختباري", idempotencyKey = "sale-conversion-partial-reversal" });
        Assert.Equal(HttpStatusCode.OK, partialReversal.StatusCode);

        var receipt = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = strip, movementType = "Receipt", quantityText = "3", sourceModule = "Inventory", sourceDocumentId = "PUR-1", postingVersion = 1, idempotencyKey = "receipt-conversion-1", reason = "ثلاثة أشرطة = علبة" });
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        var receiptBody = await receipt.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1", receiptBody.GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal("1", receiptBody.GetProperty("exactQuantityDenominator").GetString());

        var sale = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = tablet, movementType = "Sale", quantityText = "10", sourceModule = "Sales", sourceDocumentId = "SALE-1", postingVersion = 1, idempotencyKey = "sale-conversion-1", reason = "عشرة أقراص = ثلث علبة" });
        Assert.Equal(HttpStatusCode.OK, sale.StatusCode);
        var saleBody = await sale.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("-1", saleBody.GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal("3", saleBody.GetProperty("exactQuantityDenominator").GetString());

        var reversal = await client.PostAsJsonAsync($"/api/inventory/movements/{saleBody.GetProperty("id").GetGuid()}/reverse", new { reason = "عكس بيع اختباري دقيق", idempotencyKey = "sale-conversion-reversal-1" });
        Assert.Equal(HttpStatusCode.OK, reversal.StatusCode);
        var reversalBody = await reversal.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1", reversalBody.GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal("3", reversalBody.GetProperty("exactQuantityDenominator").GetString());
        Assert.Equal(saleBody.GetProperty("id").GetGuid(), reversalBody.GetProperty("reversalOfMovementId").GetGuid());

        var reversalRetry = await client.PostAsJsonAsync($"/api/inventory/movements/{saleBody.GetProperty("id").GetGuid()}/reverse", new { reason = "إعادة محاولة عكس البيع", idempotencyKey = "sale-conversion-reversal-1" });
        Assert.Equal(HttpStatusCode.OK, reversalRetry.StatusCode);

        var overSale = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = tablet, movementType = "Sale", quantityText = "100", sourceModule = "Sales", sourceDocumentId = "SALE-OVER", postingVersion = 1, idempotencyKey = "sale-conversion-over", reason = "لا يسمح برصيد سالب" });
        Assert.Equal(HttpStatusCode.Conflict, overSale.StatusCode);
        await using (var verifyScope = factory.Services.CreateAsyncScope())
        {
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(6, await verifyDb.StockMovements.CountAsync()); // Includes the immutable opening-balance provenance movement.
        }

        var read = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&page=1&pageSize=25");
        var stock = Assert.Single(read.GetProperty("items").EnumerateArray());
        Assert.Equal("2", stock.GetProperty("exactQuantityNumerator").GetString());
        Assert.Equal("1", stock.GetProperty("exactQuantityDenominator").GetString());
        Assert.Equal("2", stock.GetProperty("quantity").GetString());
    }

    [Fact]
    public async Task Transfers_are_paired_atomic_idempotent_and_reverse_both_stores()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف تحويل ذري" });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client, "وحدة تحويل ذرية");
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);

        var sourceStoreResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "TRANSFER-SOURCE", nameAr = "مخزن مصدر التحويل" });
        var sourceStore = await sourceStoreResponse.Content.ReadFromJsonAsync<JsonElement>();
        var sourceStoreId = sourceStore.GetProperty("id").GetGuid();
        var destinationStoreResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "TRANSFER-DEST", nameAr = "مخزن وجهة التحويل" });
        var destinationStore = await destinationStoreResponse.Content.ReadFromJsonAsync<JsonElement>();
        var destinationStoreId = destinationStore.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{sourceStoreId}/activate", new { concurrencyToken = sourceStore.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مصدر التحويل" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{destinationStoreId}/activate", new { concurrencyToken = destinationStore.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل وجهة التحويل" })).StatusCode);

        var sourceIdentityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = sourceStoreId, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" });
        var destinationIdentityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = destinationStoreId, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" });
        var sourceIdentity = await sourceIdentityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var destinationIdentity = await destinationIdentityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var sourceIdentityId = sourceIdentity.GetProperty("id").GetGuid();
        var destinationIdentityId = destinationIdentity.GetProperty("id").GetGuid();
        await ActivateOpeningAsync(client, sourceIdentityId, unitId, "5", "transfer-opening-source");
        await ActivateOpeningAsync(client, destinationIdentityId, unitId, "1", "transfer-opening-destination");

        var directOut = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = sourceIdentityId, unitDefinitionId = unitId, movementType = "TransferOut", quantityText = "1", sourceModule = "Inventory", sourceDocumentId = "DIRECT-TRANSFER", idempotencyKey = "direct-transfer-out" });
        var directIn = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = destinationIdentityId, unitDefinitionId = unitId, movementType = "TransferIn", quantityText = "1", sourceModule = "Inventory", sourceDocumentId = "DIRECT-TRANSFER", idempotencyKey = "direct-transfer-in" });
        Assert.Equal(HttpStatusCode.BadRequest, directOut.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, directIn.StatusCode);

        var transferPayload = new { sourceStockIdentityId = sourceIdentityId, destinationStockIdentityId = destinationIdentityId, unitDefinitionId = unitId, quantityText = "2", sourceModule = "Inventory", sourceDocumentId = "TRANSFER-001", reason = "تحويل ذري", idempotencyKey = "transfer-001" };
        var transfer = await client.PostAsJsonAsync("/api/inventory/transfers", transferPayload);
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);
        var transferBody = await transfer.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("-2", transferBody.GetProperty("quantity").GetString());
        Assert.NotEqual(Guid.Empty, transferBody.GetProperty("transferId").GetGuid());
        Assert.NotEqual(Guid.Empty, transferBody.GetProperty("pairedMovementId").GetGuid());

        var retry = await client.PostAsJsonAsync("/api/inventory/transfers", transferPayload);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(transferBody.GetProperty("id").GetGuid(), (await retry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        var changed = await client.PostAsJsonAsync("/api/inventory/transfers", new { sourceStockIdentityId = sourceIdentityId, destinationStockIdentityId = destinationIdentityId, unitDefinitionId = unitId, quantityText = "3", sourceModule = "Inventory", sourceDocumentId = "TRANSFER-001", reason = "تحويل ذري", idempotencyKey = "transfer-001" });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        var costReview = await client.GetFromJsonAsync<JsonElement>("/api/inventory/cost-review/opening?page=1&pageSize=25");
        var sourceCostLayer = Assert.Single(costReview.GetProperty("items").EnumerateArray(), item => item.GetProperty("stockIdentityId").GetGuid() == sourceIdentityId);
        var costApproval = await client.PostAsJsonAsync($"/api/inventory/cost-review/opening/{sourceCostLayer.GetProperty("costLayerId").GetGuid()}/approve", new
        {
            concurrencyToken = sourceCostLayer.GetProperty("concurrencyToken").GetUInt32(), acquisitionAmountText = "50",
            reason = "تكلفة افتتاحية اختبارية قبل التحويل", sourceEvidenceReference = "TRANSFER-OPENING-COST",
            idempotencyKey = "transfer-opening-cost-approval"
        });
        Assert.Equal(HttpStatusCode.OK, costApproval.StatusCode);

        var sourceAfterTransfer = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={sourceStoreId}&page=1&pageSize=25");
        var destinationAfterTransfer = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={destinationStoreId}&page=1&pageSize=25");
        Assert.Equal("3", Assert.Single(sourceAfterTransfer.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());
        Assert.Equal("3", Assert.Single(destinationAfterTransfer.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());

        var reversal = await client.PostAsJsonAsync($"/api/inventory/movements/{transferBody.GetProperty("id").GetGuid()}/reverse", new { reason = "عكس تحويل ذري", idempotencyKey = "transfer-001-reversal" });
        Assert.Equal(HttpStatusCode.OK, reversal.StatusCode);
        var reversalBody = await reversal.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2", reversalBody.GetProperty("quantity").GetString());
        Assert.Equal(transferBody.GetProperty("transferId").GetGuid(), reversalBody.GetProperty("transferId").GetGuid());
        var reversalRetry = await client.PostAsJsonAsync($"/api/inventory/movements/{transferBody.GetProperty("id").GetGuid()}/reverse", new { reason = "إعادة محاولة عكس تحويل", idempotencyKey = "transfer-001-reversal" });
        Assert.Equal(HttpStatusCode.OK, reversalRetry.StatusCode);
        Assert.Equal(reversalBody.GetProperty("id").GetGuid(), (await reversalRetry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        var sourceFinal = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={sourceStoreId}&page=1&pageSize=25");
        var destinationFinal = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={destinationStoreId}&page=1&pageSize=25");
        Assert.Equal("5", Assert.Single(sourceFinal.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());
        Assert.Equal("1", Assert.Single(destinationFinal.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(4, await db.StockMovements.CountAsync(item => item.TransferId == transferBody.GetProperty("transferId").GetGuid()));
        var transferredCostLayer = await db.InventoryCostLayers.SingleAsync(item => item.ParentCostLayerId.HasValue && item.SourceStockMovementId == transferBody.GetProperty("pairedMovementId").GetGuid());
        Assert.Equal(InventoryCostStatus.Verified, transferredCostLayer.Status);
        Assert.Equal(10m, transferredCostLayer.RemainingValue);
        Assert.Contains(await db.InventoryCostLayerSnapshots.Where(item => item.CostLayerId == transferredCostLayer.Id).ToListAsync(), item => item.Status == InventoryCostStatus.Verified);
    }

    [Fact]
    public async Task Transfer_to_empty_destination_store_atomically_creates_identity_and_establishes_balance()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف تحويل لمخزن جديد" });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client, "علبة تحويل جديدة");
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);

        var sourceStoreResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "EMPTY-SRC", nameAr = "مخزن المصدر الممتلئ" });
        var sourceStore = await sourceStoreResponse.Content.ReadFromJsonAsync<JsonElement>();
        var sourceStoreId = sourceStore.GetProperty("id").GetGuid();

        var destinationStoreResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "EMPTY-DST", nameAr = "مخزن الوجهة الفارغ" });
        var destinationStore = await destinationStoreResponse.Content.ReadFromJsonAsync<JsonElement>();
        var destinationStoreId = destinationStore.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{sourceStoreId}/activate", new { concurrencyToken = sourceStore.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مصدر" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{destinationStoreId}/activate", new { concurrencyToken = destinationStore.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل وجهة" })).StatusCode);

        // Source has modern identity with opening balance of 10
        var sourceIdentityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = sourceStoreId, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" });
        var sourceIdentity = await sourceIdentityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var sourceIdentityId = sourceIdentity.GetProperty("id").GetGuid();
        await ActivateOpeningAsync(client, sourceIdentityId, unitId, "10", "opening-source-10");

        // Destination store has ZERO stock identities and ZERO stock balances for this product
        var destIdentitiesBefore = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={destinationStoreId}&page=1&pageSize=25");
        Assert.Empty(destIdentitiesBefore.GetProperty("items").EnumerateArray());

        // Perform transfer to empty destination store using destinationStoreLocationId
        var transferPayload = new
        {
            sourceStockIdentityId = sourceIdentityId,
            destinationStoreLocationId = destinationStoreId,
            unitDefinitionId = unitId,
            quantityText = "4",
            sourceModule = "Inventory",
            sourceDocumentId = "TRANSFER-EMPTY-001",
            reason = "تحويل إلى مخزن جديد بدون هوية أو رصيد سابق",
            idempotencyKey = "transfer-to-empty-store-001"
        };
        var transferRes = await client.PostAsJsonAsync("/api/inventory/transfers", transferPayload);
        Assert.Equal(HttpStatusCode.OK, transferRes.StatusCode);
        var transferBody = await transferRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("-4", transferBody.GetProperty("quantity").GetString());
        var transferId = transferBody.GetProperty("transferId").GetGuid();
        Assert.NotEqual(Guid.Empty, transferId);

        // Destination store now has an atomically created stock identity with balance of 4
        var destIdentitiesAfter = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={destinationStoreId}&page=1&pageSize=25");
        var destIdentityItem = Assert.Single(destIdentitiesAfter.GetProperty("items").EnumerateArray());
        Assert.Equal("4", destIdentityItem.GetProperty("quantity").GetString());
        Assert.Equal("Available", destIdentityItem.GetProperty("stockStatus").GetString());
        var destIdentityId = destIdentityItem.GetProperty("id").GetGuid();

        // Source store balance is now 10 - 4 = 6
        var sourceIdentitiesAfter = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={sourceStoreId}&page=1&pageSize=25");
        var sourceIdentityItem = Assert.Single(sourceIdentitiesAfter.GetProperty("items").EnumerateArray());
        Assert.Equal("6", sourceIdentityItem.GetProperty("quantity").GetString());

        // Idempotent retry returns exact same movement and does not duplicate
        var retryRes = await client.PostAsJsonAsync("/api/inventory/transfers", transferPayload);
        Assert.Equal(HttpStatusCode.OK, retryRes.StatusCode);
        var retryBody = await retryRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(transferBody.GetProperty("id").GetGuid(), retryBody.GetProperty("id").GetGuid());

        // Reverse transfer cleanly restores source to 10 and sets destination to 0 (EstablishedZero)
        var reversalRes = await client.PostAsJsonAsync($"/api/inventory/movements/{transferBody.GetProperty("id").GetGuid()}/reverse", new
        {
            reason = "عكس تحويل المخزن الجديد",
            idempotencyKey = "transfer-empty-reversal-001"
        });
        Assert.Equal(HttpStatusCode.OK, reversalRes.StatusCode);

        var sourceFinal = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={sourceStoreId}&page=1&pageSize=25");
        Assert.Equal("10", Assert.Single(sourceFinal.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());

        var destFinal = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={productId}&storeLocationId={destinationStoreId}&page=1&pageSize=25");
        var destFinalItem = Assert.Single(destFinal.GetProperty("items").EnumerateArray());
        Assert.Equal("0", destFinalItem.GetProperty("quantity").GetString());
        Assert.Equal("EstablishedZero", destFinalItem.GetProperty("stockStatus").GetString());

        // Direct DB verification
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(4, await db.StockMovements.CountAsync(item => item.TransferId == transferId));
        var destBal = await db.StockBalances.SingleAsync(item => item.StockIdentityId == destIdentityId);
        Assert.Equal("0", destBal.ExactQuantityNumerator);
        Assert.Equal("1", destBal.ExactQuantityDenominator);
    }

    [Fact]
    public async Task Returns_require_original_posted_attribution_and_cannot_over_restock_or_bypass_quarantine()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-RETURN-001", "MAIN-RETURN-1", "Absent");
        var returnStore = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stores?search=MAIN-RETURN-1&page=1&pageSize=25");
        var returnStoreItem = Assert.Single(returnStore.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{identity.StoreId}/activate", new { concurrencyToken = returnStoreItem.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن المرتجعات" })).StatusCode);
        await ActivateOpeningAsync(client, identity.IdentityId, identity.UnitId, "5", "return-opening-001");

        var sale = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "Sale", quantityText = "2", sourceModule = "Sales", sourceDocumentId = "SALE-RETURN-001", sourceLineId = "SALE-LINE-001", postingVersion = 1, idempotencyKey = "sale-return-001", reason = "بيع قابل للإرجاع" });
        Assert.Equal(HttpStatusCode.OK, sale.StatusCode);
        var saleBody = await sale.Content.ReadFromJsonAsync<JsonElement>();
        var saleId = saleBody.GetProperty("id").GetGuid();

        var missingAttribution = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RETURN-UNSAFE", sourceLineId = "SALE-LINE-001", postingVersion = 1, idempotencyKey = "return-missing-original", reason = "مرتجع بلا أصل" });
        Assert.Equal(HttpStatusCode.BadRequest, missingAttribution.StatusCode);
        var quarantine = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RETURN-QUARANTINE", sourceLineId = "SALE-LINE-001", originalMovementId = saleId, originalSourceLineId = "SALE-LINE-001", returnDisposition = "Quarantine", postingVersion = 1, idempotencyKey = "return-quarantine", reason = "مرتجع للفحص" });
        Assert.Equal(HttpStatusCode.OK, quarantine.StatusCode);

        var firstReturn = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RETURN-001", sourceLineId = "SALE-LINE-001", originalMovementId = saleId, originalSourceLineId = "SALE-LINE-001", returnDisposition = "Available", postingVersion = 1, idempotencyKey = "return-001", reason = "مرتجع مقبول بعد الفحص" });
        Assert.Equal(HttpStatusCode.OK, firstReturn.StatusCode);
        var secondReturn = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RETURN-002", sourceLineId = "SALE-LINE-001", originalMovementId = saleId, originalSourceLineId = "SALE-LINE-001", returnDisposition = "Available", postingVersion = 1, idempotencyKey = "return-002", reason = "مرتجع مقبول ثان" });
        Assert.Equal(HttpStatusCode.Conflict, secondReturn.StatusCode);
        var overReturn = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RETURN-003", sourceLineId = "SALE-LINE-001", originalMovementId = saleId, originalSourceLineId = "SALE-LINE-001", returnDisposition = "Available", postingVersion = 1, idempotencyKey = "return-003", reason = "مرتجع زائد" });
        Assert.Equal(HttpStatusCode.Conflict, overReturn.StatusCode);

        var stock = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={identity.ProductId}&storeLocationId={identity.StoreId}&page=1&pageSize=25");
        Assert.Equal("4", Assert.Single(stock.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(4, await db.StockMovements.CountAsync(item => item.StockIdentityId == identity.IdentityId)); // Opening baseline + sale + two posted returns.
    }

    [Fact]
    public async Task Concurrent_returns_serialize_on_original_and_preserve_return_attribution_and_totals()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-RETURN-RACE-001", "MAIN-RETURN-RACE-1", "Absent");
        var storePage = await client.GetFromJsonAsync<JsonElement>("/api/inventory/stores?search=MAIN-RETURN-RACE-1&page=1&pageSize=25");
        var store = Assert.Single(storePage.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{identity.StoreId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن سباق المرتجعات" })).StatusCode);
        await ActivateOpeningAsync(client, identity.IdentityId, identity.UnitId, "2", "return-race-opening-001");

        var sale = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "Sale", quantityText = "2", sourceModule = "Sales", sourceDocumentId = "SALE-RETURN-RACE-001", sourceLineId = "SALE-LINE-RETURN-RACE-001", postingVersion = 1, idempotencyKey = "sale-return-race-001", reason = "بيع لاختبار سباق المرتجعات" });
        Assert.Equal(HttpStatusCode.OK, sale.StatusCode);
        var saleBody = await sale.Content.ReadFromJsonAsync<JsonElement>();
        var saleId = saleBody.GetProperty("id").GetGuid();

        var returnPayloads = new[]
        {
            new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1.5", sourceModule = "Sales", sourceDocumentId = "RETURN-RACE-A", sourceLineId = "SALE-LINE-RETURN-RACE-001", originalMovementId = saleId, originalSourceLineId = "SALE-LINE-RETURN-RACE-001", returnDisposition = "Available", postingVersion = 1, idempotencyKey = "return-race-a", reason = "مرتجع متزامن أ" },
            new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "SalesReturn", quantityText = "1.5", sourceModule = "Sales", sourceDocumentId = "RETURN-RACE-B", sourceLineId = "SALE-LINE-RETURN-RACE-001", originalMovementId = saleId, originalSourceLineId = "SALE-LINE-RETURN-RACE-001", returnDisposition = "Available", postingVersion = 1, idempotencyKey = "return-race-b", reason = "مرتجع متزامن ب" }
        };
        var returnResponses = await Task.WhenAll(returnPayloads.Select(payload => client.PostAsJsonAsync("/api/inventory/movements", payload)));
        Assert.Contains(returnResponses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(returnResponses, response => response.StatusCode == HttpStatusCode.Conflict);

        var winnerIndex = Array.FindIndex(returnResponses, response => response.StatusCode == HttpStatusCode.OK);
        var winnerBody = await returnResponses[winnerIndex].Content.ReadFromJsonAsync<JsonElement>();
        var winnerId = winnerBody.GetProperty("id").GetGuid();
        var repeated = await client.PostAsJsonAsync("/api/inventory/movements", returnPayloads[winnerIndex]);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        Assert.Equal(winnerId, (await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        var changedPayload = new
        {
            stockIdentityId = identity.IdentityId,
            unitDefinitionId = identity.UnitId,
            movementType = "SalesReturn",
            quantityText = "1.4",
            sourceModule = "Sales",
            sourceDocumentId = returnPayloads[winnerIndex].sourceDocumentId,
            sourceLineId = "SALE-LINE-RETURN-RACE-001",
            originalMovementId = saleId,
            originalSourceLineId = "SALE-LINE-RETURN-RACE-001",
            returnDisposition = "Available",
            postingVersion = 1,
            idempotencyKey = returnPayloads[winnerIndex].idempotencyKey,
            reason = returnPayloads[winnerIndex].reason
        };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/inventory/movements", changedPayload)).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/inventory/movements/{saleId}/reverse", new { reason = "محاولة عكس أصل له مرتجع قائم", idempotencyKey = "return-race-sale-reversal" })).StatusCode);

        var stock = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={identity.ProductId}&storeLocationId={identity.StoreId}&page=1&pageSize=25");
        Assert.Equal("1.5", Assert.Single(stock.GetProperty("items").EnumerateArray()).GetProperty("quantity").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var returns = await db.StockMovements.Where(item => item.ReturnOfMovementId == saleId && item.State == StockMovementState.Posted).ToListAsync();
        Assert.Single(returns);
        Assert.Equal("3", returns[0].ExactQuantityNumerator);
        Assert.Equal("2", returns[0].ExactQuantityDenominator);
        Assert.Equal(1.5m, returns[0].Quantity);
        Assert.True(returns[0].Quantity.GetValueOrDefault() <= 2m);
    }

    [Fact]
    public async Task Concurrent_sales_competing_for_last_exact_stock_allow_one_posting_only()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-RACE-001", "MAIN-RACE-1");
        var storePage = await client.GetFromJsonAsync<JsonElement>("/api/inventory/stores?search=MAIN-RACE-1&page=1&pageSize=25");
        var store = Assert.Single(storePage.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{identity.StoreId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن سباق البيع" })).StatusCode);
        await ActivateOpeningAsync(client, identity.IdentityId, identity.UnitId, "1", "race-opening-001");

        var requests = await Task.WhenAll(
            client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "Sale", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RACE-SALE-A", sourceLineId = "RACE-LINE-A", postingVersion = 1, idempotencyKey = "race-sale-a", reason = "بيع متزامن أ" }),
            client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, movementType = "Sale", quantityText = "1", sourceModule = "Sales", sourceDocumentId = "RACE-SALE-B", sourceLineId = "RACE-LINE-B", postingVersion = 1, idempotencyKey = "race-sale-b", reason = "بيع متزامن ب" }));
        Assert.Contains(requests, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(requests, response => response.StatusCode == HttpStatusCode.Conflict);
        var stock = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock-identities?productId={identity.ProductId}&storeLocationId={identity.StoreId}&page=1&pageSize=25");
        var stockItem = Assert.Single(stock.GetProperty("items").EnumerateArray());
        Assert.Equal("0", stockItem.GetProperty("quantity").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(2, await db.StockMovements.CountAsync(item => item.StockIdentityId == identity.IdentityId)); // Opening baseline + the one winning sale.
    }

    [Fact]
    public async Task Concurrent_identical_opening_baseline_requests_are_idempotent()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-IDEMP-002", "MAIN-IDEMP-2");
        var payload = new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, sourceType = "ManualModern", rawQuantityText = "12345678901234567890.123456789", mappingVersion = "synthetic-v1", idempotencyKey = "opening-idempotency-002", reason = "طلب متزامن مطابق" };
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/inventory/opening-balances", payload),
            client.PostAsJsonAsync("/api/inventory/opening-balances", payload));
        foreach (var response in responses) Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, $"Unexpected {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1, await db.OpeningStockBaselines.CountAsync(item => item.IdempotencyKey == payload.idempotencyKey));
    }

    [Fact]
    public async Task Modern_stock_identity_rejects_unit_outside_approved_product_packaging()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف وحدة غير معتمدة", identifiers = new[] { new { kind = "ProductCode", rawValue = "INV-PACK-001" } } });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var approvedUnitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "وحدة معتمدة" });
        var approvedUnitId = (await approvedUnitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var rejectedUnitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "وحدة غير معتمدة" });
        var rejectedUnitId = (await rejectedUnitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ApproveSingleLevelPackagingAsync(client, productId, approvedUnitId);
        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "MAIN-PACK-1", nameAr = "مخزن العبوة" });
        var storeId = (await storeResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var response = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = rejectedUnitId, batchIdentityStatus = "NotSupplied" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0, await db.StockIdentities.CountAsync(item => item.CatalogProductId == productId));
    }

    [Fact]
    public async Task Stock_read_uses_store_balance_without_aggregating_positions()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-READ-001", "MAIN-READ-1");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            db.StockBalances.Add(new PharmaCore.Api.Modules.Inventory.Entities.StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.IdentityId, Quantity = 0.333m, Status = PharmaCore.Api.Modules.Inventory.Entities.InventoryStockStatus.Available, EvidenceSource = "SYNTHETIC_APPROVED", AsOfUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        var list = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/stock?search=INV-READ-001&storeLocationId={identity.StoreId}&page=1&pageSize=25");
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal("0.333", item.GetProperty("quantity").GetString());
        Assert.Equal("FILTERED_STORE", item.GetProperty("storeScopeStatus").GetString());
        Assert.Equal(identity.StoreId, item.GetProperty("storeLocationId").GetGuid());
        Assert.Equal("SYNTHETIC_APPROVED", item.GetProperty("evidenceSource").GetString());
    }

    [Fact]
    public async Task Legacy_source_rows_with_same_operational_shape_remain_distinct_and_duplicate_source_is_rejected()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-LEGACY-001", "MAIN-LEGACY-1");

        var sourceOne = new { catalogProductId = identity.ProductId, storeLocationId = identity.StoreId, unitDefinitionId = identity.UnitId, provenance = "LEGACY", legacyCounterId = 7L, legacySourceSystem = "LegacySqlServer", legacySourceTable = "Product_Amount", legacySourceId = "1:100:7", batchIdentityStatus = "NotSupplied" };
        var sourceTwo = new { catalogProductId = identity.ProductId, storeLocationId = identity.StoreId, unitDefinitionId = identity.UnitId, provenance = "LEGACY", legacyCounterId = 7L, legacySourceSystem = "LegacySqlServer", legacySourceTable = "Product_Amount", legacySourceId = "1:100:8", batchIdentityStatus = "NotSupplied" };
        var firstResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", sourceOne);
        var secondResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", sourceTwo);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var second = await secondResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid());
        Assert.Equal("LEGACY_EVIDENCE", first.GetProperty("provenance").GetString());
        Assert.Equal("LegacySqlServer|Product_Amount|1:100:7", first.GetProperty("sourceIdentityKey").GetString());
        Assert.Null(first.GetProperty("quantity").GetString());

        var duplicateSource = new { catalogProductId = identity.ProductId, storeLocationId = identity.StoreId, unitDefinitionId = identity.UnitId, provenance = "LEGACY", legacyCounterId = 99L, legacySourceSystem = "LegacySqlServer", legacySourceTable = "Product_Amount", legacySourceId = "1:100:7", batchIdentityStatus = "NotSupplied" };
        var duplicateResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", duplicateSource);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task Legacy_snapshot_mapping_retries_preserve_source_row_and_mapping_version_identity()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-LEGACY-SNAPSHOT-001", "MAIN-LEGACY-SNAPSHOT-1");
        var sourceSystem = "LegacySqlServer";
        var sourceTable = "Product_Amount";
        var sourceRecordId = "1:100:55";

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            db.LegacyStockSnapshots.AddRange(
                new PharmaCore.Api.Modules.Inventory.Entities.LegacyStockSnapshot
                {
                    Id = Guid.NewGuid(), SourceSystem = sourceSystem, SourceTable = sourceTable, SourceRecordId = sourceRecordId,
                    LegacyStoreId = 1, LegacyProductId = 100, LegacyCounterId = 55, RawQuantityText = "0.333", ParsedQuantity = 0.333m,
                    MappingVersion = "mapping-v1", ReconciliationStatus = PharmaCore.Api.Modules.Inventory.Entities.ReconciliationStatus.Pending,
                    TargetStoreLocationId = identity.StoreId, TargetStockIdentityId = identity.IdentityId, CreatedAtUtc = DateTimeOffset.UtcNow
                },
                new PharmaCore.Api.Modules.Inventory.Entities.LegacyStockSnapshot
                {
                    Id = Guid.NewGuid(), SourceSystem = sourceSystem, SourceTable = sourceTable, SourceRecordId = sourceRecordId,
                    LegacyStoreId = 1, LegacyProductId = 100, LegacyCounterId = 55, RawQuantityText = "1/3",
                    MappingVersion = "mapping-v2", ReconciliationStatus = PharmaCore.Api.Modules.Inventory.Entities.ReconciliationStatus.Pending,
                    TargetStoreLocationId = identity.StoreId, TargetStockIdentityId = identity.IdentityId, CreatedAtUtc = DateTimeOffset.UtcNow
                });
            await db.SaveChangesAsync();
        }

        await using (var verifyScope = factory.Services.CreateAsyncScope())
        {
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(2, await verifyDb.LegacyStockSnapshots.CountAsync(item => item.SourceSystem == sourceSystem && item.SourceTable == sourceTable && item.SourceRecordId == sourceRecordId));
        }

        await using (var duplicateScope = factory.Services.CreateAsyncScope())
        {
            var duplicateDb = duplicateScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            duplicateDb.LegacyStockSnapshots.Add(new PharmaCore.Api.Modules.Inventory.Entities.LegacyStockSnapshot
            {
                Id = Guid.NewGuid(), SourceSystem = sourceSystem, SourceTable = sourceTable, SourceRecordId = sourceRecordId,
                RawQuantityText = "0.333", MappingVersion = "mapping-v1", ReconciliationStatus = PharmaCore.Api.Modules.Inventory.Entities.ReconciliationStatus.Pending,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => duplicateDb.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Nullable_legacy_source_identity_survives_current_schema_upgrade_shape()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-LEGACY-NULL-SOURCE-001", "MAIN-LEGACY-NULL-SOURCE-1");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            db.StockIdentities.Add(new PharmaCore.Api.Modules.Inventory.Entities.StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = identity.ProductId, StoreLocationId = identity.StoreId, UnitDefinitionId = identity.UnitId,
                StockIdentityKey = "historical-null-source-key", SourceIdentityKey = null, Provenance = "LEGACY_EVIDENCE",
                BatchIdentityStatus = PharmaCore.Api.Modules.Inventory.Entities.BatchIdentityStatus.NotSupplied,
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1, await verifyDb.StockIdentities.CountAsync(item => item.StockIdentityKey == "historical-null-source-key" && item.SourceIdentityKey == null));
        Assert.Equal(1, await verifyDb.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'stock_identities' AND column_name = 'source_identity_key'").SingleAsync());
    }

    [Fact]
    public async Task Count_session_detail_pages_lines_server_side_and_preserves_count_snapshot()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-COUNT-PAGE-001", "MAIN-COUNT-PAGE-1");
        var countStorePage = await client.GetFromJsonAsync<JsonElement>("/api/inventory/stores?search=MAIN-COUNT-PAGE-1&page=1&pageSize=25");
        var countStore = Assert.Single(countStorePage.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/stores/{identity.StoreId}/activate", new { concurrencyToken = countStore.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن الجرد" })).StatusCode);
        var sessionResponse = await client.PostAsJsonAsync("/api/inventory/count-sessions", new { storeLocationId = identity.StoreId, scopeReference = "synthetic-large-count", reason = "اختبار صفحات الجرد" });
        Assert.Equal(HttpStatusCode.Created, sessionResponse.StatusCode);
        var session = await sessionResponse.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = session.GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var now = DateTimeOffset.UtcNow;
            var units = Enumerable.Range(1, 29).Select(index => new PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitDefinition { Id = Guid.NewGuid(), NameAr = $"وحدة جرد {index}", Lifecycle = PharmaCore.Api.Modules.ProductsCatalog.Entities.UnitDefinitionLifecycle.Active, Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now }).ToList();
            db.UnitDefinitions.AddRange(units);
            var identities = units.Select((unit, index) => new PharmaCore.Api.Modules.Inventory.Entities.StockIdentity { Id = Guid.NewGuid(), CatalogProductId = identity.ProductId, StoreLocationId = identity.StoreId, UnitDefinitionId = unit.Id, StockIdentityKey = $"synthetic-count-{index}", Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now }).ToList();
            db.StockIdentities.AddRange(identities);
            var lines = identities.Select(item => new PharmaCore.Api.Modules.Inventory.Entities.StockCountLine { Id = Guid.NewGuid(), StockCountSessionId = sessionId, StockIdentityId = item.Id, CountedQuantityText = "1.25", CountedQuantity = 1.25m, ReviewState = "PENDING_REVIEW", CreatedAtUtc = now, UpdatedAtUtc = now }).ToList();
            lines.Add(new PharmaCore.Api.Modules.Inventory.Entities.StockCountLine { Id = Guid.NewGuid(), StockCountSessionId = sessionId, StockIdentityId = identity.IdentityId, CountedQuantityText = "2.5", CountedQuantity = 2.5m, ReviewState = "PENDING_REVIEW", CreatedAtUtc = now, UpdatedAtUtc = now });
            db.StockCountLines.AddRange(lines);
            await db.SaveChangesAsync();
        }

        var list = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions?page=1&pageSize=25");
        var listed = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(30, listed.GetProperty("lineCount").GetInt32());
        Assert.Empty(listed.GetProperty("lines").EnumerateArray());
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}?page=2&pageSize=10");
        Assert.Equal(30, detail.GetProperty("lineCount").GetInt32());
        Assert.Equal(2, detail.GetProperty("linesPage").GetInt32());
        Assert.Equal(10, detail.GetProperty("linesPageSize").GetInt32());
        Assert.Equal(3, detail.GetProperty("linesTotalPages").GetInt32());
        Assert.Equal(10, detail.GetProperty("lines").GetArrayLength());
    }

    [Fact]
    public async Task Competing_opening_approvals_are_safe_and_direct_deny_blocks_activation()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var identity = await CreateInventoryIdentityAsync(client, "INV-CORE-002", "MAIN-INV-2");
        var baselineResponse = await client.PostAsJsonAsync("/api/inventory/opening-balances", new { stockIdentityId = identity.IdentityId, unitDefinitionId = identity.UnitId, sourceType = "ManualModern", rawQuantityText = "2", mappingVersion = "synthetic-v1", idempotencyKey = "opening-inv-core-002" });
        var baseline = await baselineResponse.Content.ReadFromJsonAsync<JsonElement>();
        var baselineId = baseline.GetProperty("id").GetGuid();
        var token = baseline.GetProperty("concurrencyToken").GetUInt32();
        var approvals = await Task.WhenAll(
            client.PostAsJsonAsync($"/api/inventory/opening-balances/{baselineId}/approve", new { concurrencyToken = token, reason = "اعتماد متزامن أ" }),
            client.PostAsJsonAsync($"/api/inventory/opening-balances/{baselineId}/approve", new { concurrencyToken = token, reason = "اعتماد متزامن ب" }));
        Assert.Contains(approvals, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(approvals, response => response.StatusCode == HttpStatusCode.Conflict);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await db.UserAccounts.Select(item => item.Id).SingleAsync();
            var permissionId = await db.Permissions.Where(item => item.Code == "inventory.opening.approve").Select(item => item.Id).SingleAsync();
            db.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = ownerId, PermissionId = permissionId, IsGranted = false, Reason = "اختبار منع اعتماد المخزون", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = ownerId });
            await db.SaveChangesAsync();
        }

        var denied = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{baselineId}/activate", new { concurrencyToken = token, reason = "محاولة غير مصرح بها" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(PharmaCore.Api.Modules.Inventory.Entities.OpeningBaselineStatus.Approved, await verifyDb.OpeningStockBaselines.Where(item => item.Id == baselineId).Select(item => item.Status).SingleAsync());
    }

    private sealed record InventoryIdentity(Guid ProductId, Guid IdentityId, Guid UnitId, Guid StoreId);

    private static async Task<InventoryIdentity> CreateInventoryIdentityAsync(HttpClient client, string productCode, string storeCode, string batchIdentityStatus = "NotSupplied")
    {
        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = $"صنف {productCode}", identifiers = new[] { new { kind = "ProductCode", rawValue = productCode } } });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = $"وحدة {productCode}" });
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);
        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = storeCode, nameAr = $"مخزن {storeCode}" });
        var storeId = (await storeResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var identityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus });
        return new InventoryIdentity(productId, (await identityResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid(), unitId, storeId);
    }

    private static async Task<Guid> CreateAndActivateStoreAsync(HttpClient client, string code, string name)
    {
        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code, nameAr = name });
        Assert.Equal(HttpStatusCode.Created, storeResponse.StatusCode);
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        var activate = await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل المخزن" });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        return storeId;
    }

    [Fact]
    public async Task Concurrent_transfers_to_empty_destination_store_safely_establish_identity_and_conserve_stock()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client1 = CreateClient(factory);
        await LoginAndChangePasswordAsync(client1);

        var productResponse = await client1.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "دواء تحويل متزامن", identifiers = new[] { new { kind = "ProductCode", rawValue = "CONC-TR-001" } } });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client1, "علبة تحويل");
        await ApproveSingleLevelPackagingAsync(client1, productId, unitId);

        var srcStore1 = await CreateAndActivateStoreAsync(client1, "SRC-1", "المخزن المصدر 1");
        var srcStore2 = await CreateAndActivateStoreAsync(client1, "SRC-2", "المخزن المصدر 2");
        var destStore = await CreateAndActivateStoreAsync(client1, "DEST-EMPTY", "المخزن المستلم الفارغ");

        var srcIdentity1 = (await (await client1.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = srcStore1, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var srcIdentity2 = (await (await client1.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = srcStore2, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        await ActivateOpeningAsync(client1, srcIdentity1, unitId, "50", "OPEN-SRC-1");
        await ActivateOpeningAsync(client1, srcIdentity2, unitId, "50", "OPEN-SRC-2");

        // Fire two concurrent transfers from different source stores targeting the empty destination store simultaneously
        using var client2 = CreateClient(factory);
        // client2 shares the same authenticated session cookie from client1 or we log in with owner's new password
        var login2 = await client2.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!New"));
        Assert.Equal(HttpStatusCode.OK, login2.StatusCode);

        var transfer1Task = client1.PostAsJsonAsync("/api/inventory/transfers", new
        {
            sourceStockIdentityId = srcIdentity1,
            destinationStoreLocationId = destStore,
            unitDefinitionId = unitId,
            quantityText = "10",
            sourceModule = "inventory",
            sourceDocumentId = "TR-CONC-01",
            idempotencyKey = "CONC-KEY-01",
            reason = "تحويل متزامن من مصدر 1"
        });

        var transfer2Task = client2.PostAsJsonAsync("/api/inventory/transfers", new
        {
            sourceStockIdentityId = srcIdentity2,
            destinationStoreLocationId = destStore,
            unitDefinitionId = unitId,
            quantityText = "15",
            sourceModule = "inventory",
            sourceDocumentId = "TR-CONC-02",
            idempotencyKey = "CONC-KEY-02",
            reason = "تحويل متزامن من مصدر 2"
        });

        var responses = await Task.WhenAll(transfer1Task, transfer2Task);
        Assert.Equal(HttpStatusCode.OK, responses[0].StatusCode);
        Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);

        // Verify destination stock position and conservation
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();

        var destIdentities = await db.StockIdentities.Where(item => item.CatalogProductId == productId && item.StoreLocationId == destStore).ToListAsync();
        Assert.Single(destIdentities); // Exactly one stock identity established

        var destBalance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == destIdentities[0].Id);
        Assert.Equal(25m, destBalance.Quantity); // 10 + 15 = 25
        Assert.Equal("25", destBalance.ExactQuantityNumerator);
        Assert.Equal("1", destBalance.ExactQuantityDenominator);

        var src1Balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == srcIdentity1);
        Assert.Equal(40m, src1Balance.Quantity); // 50 - 10 = 40

        var src2Balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == srcIdentity2);
        Assert.Equal(35m, src2Balance.Quantity); // 50 - 15 = 35
    }

    [Fact]
    public async Task Concurrent_identical_transfers_with_same_idempotency_key_succeed_idempotently_without_duplication()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف تكرار التحويل", identifiers = new[] { new { kind = "ProductCode", rawValue = "CONC-IDEM-001" } } });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client, "علبة تكرار");
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);

        var srcStore = await CreateAndActivateStoreAsync(client, "SRC-IDEM", "مخزن المصدر تكرار");
        var destStore = await CreateAndActivateStoreAsync(client, "DEST-IDEM", "مخزن الوجهة تكرار");

        var srcIdentity = (await (await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = srcStore, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ActivateOpeningAsync(client, srcIdentity, unitId, "30", "OPEN-SRC-IDEM");

        var payload = new
        {
            sourceStockIdentityId = srcIdentity,
            destinationStoreLocationId = destStore,
            unitDefinitionId = unitId,
            quantityText = "7",
            sourceModule = "inventory",
            sourceDocumentId = "TR-IDEM-DOC",
            idempotencyKey = "SHARED-IDEM-KEY-999",
            reason = "تحويل متزامن بنفس المفتاح"
        };

        var task1 = client.PostAsJsonAsync("/api/inventory/transfers", payload);
        var task2 = client.PostAsJsonAsync("/api/inventory/transfers", payload);

        var responses = await Task.WhenAll(task1, task2);
        Assert.Equal(HttpStatusCode.OK, responses[0].StatusCode);
        Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);

        // Assert movement and balance not duplicated
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();

        var movements = await db.StockMovements.Where(item => item.CatalogProductId == productId).ToListAsync();
        // Opening movement provenance + 1 transfer out + 1 transfer in.
        Assert.Equal(3, movements.Count);

        var destIdentity = await db.StockIdentities.SingleAsync(item => item.CatalogProductId == productId && item.StoreLocationId == destStore);
        var destBalance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == destIdentity.Id);
        Assert.Equal(7m, destBalance.Quantity);

        var srcBalance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == srcIdentity);
        Assert.Equal(23m, srcBalance.Quantity); // 30 - 7 = 23
    }

    [Fact]
    public async Task Transfer_with_conflicting_payload_for_existing_idempotency_key_returns_conflict()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف تعارض المفتاح", identifiers = new[] { new { kind = "ProductCode", rawValue = "CONC-CONFLICT-001" } } });
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitId = await CreateUnitAsync(client, "علبة تعارض");
        await ApproveSingleLevelPackagingAsync(client, productId, unitId);

        var srcStore = await CreateAndActivateStoreAsync(client, "SRC-CONF", "مخزن المصدر تعارض");
        var destStore = await CreateAndActivateStoreAsync(client, "DEST-CONF", "مخزن الوجهة تعارض");

        var srcIdentity = (await (await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = srcStore, unitDefinitionId = unitId, batchIdentityStatus = "NotSupplied" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await ActivateOpeningAsync(client, srcIdentity, unitId, "20", "OPEN-SRC-CONF");

        var initial = await client.PostAsJsonAsync("/api/inventory/transfers", new
        {
            sourceStockIdentityId = srcIdentity,
            destinationStoreLocationId = destStore,
            unitDefinitionId = unitId,
            quantityText = "5",
            sourceModule = "inventory",
            sourceDocumentId = "TR-FIRST",
            idempotencyKey = "REUSED-KEY-111",
            reason = "تحويل أولي"
        });
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);

        // Different quantity text with identical idempotency key
        var conflicting = await client.PostAsJsonAsync("/api/inventory/transfers", new
        {
            sourceStockIdentityId = srcIdentity,
            destinationStoreLocationId = destStore,
            unitDefinitionId = unitId,
            quantityText = "8",
            sourceModule = "inventory",
            sourceDocumentId = "TR-FIRST",
            idempotencyKey = "REUSED-KEY-111",
            reason = "تحويل متعارض بالكمية"
        });
        Assert.Equal(HttpStatusCode.Conflict, conflicting.StatusCode);
    }

    [Fact]
    public async Task Platform_database_identity_endpoint_reports_safe_disposable_contract()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);

        var anonymous = await client.GetAsync("/api/platform/database-identity");
        Assert.Equal(HttpStatusCode.OK, anonymous.StatusCode);

        await LoginAndChangePasswordAsync(client);
        var response = await client.GetAsync("/api/platform/database-identity");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var dbName = body.GetProperty("databaseName").GetString();
        Assert.NotNull(dbName);
        Assert.True(body.GetProperty("isDisposableTestDatabase").GetBoolean());
        Assert.Contains("PostgreSQL", body.GetProperty("databaseProvider").GetString()!);
    }

    private static async Task<Guid> CreateUnitAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/products/units", new { nameAr = name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task ApproveSingleLevelPackagingAsync(HttpClient client, Guid productId, Guid unitId)
    {
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new
        {
            levels = new[] { new { levelOrder = 1, unitDefinitionId = unitId, unitsPerReferenceUnit = "1", sellable = true, purchasable = true } }
        });
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        var approvalResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{draft.GetProperty("id").GetGuid()}/approve", new
        {
            concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(),
            reason = "تعريف وحدة اختبار المخزون"
        });
        Assert.Equal(HttpStatusCode.OK, approvalResponse.StatusCode);
    }

    private static async Task ActivateOpeningAsync(HttpClient client, Guid identityId, Guid unitId, string quantity, string key)
    {
        var openingResponse = await client.PostAsJsonAsync("/api/inventory/opening-balances", new { stockIdentityId = identityId, unitDefinitionId = unitId, sourceType = "ManualModern", rawQuantityText = quantity, mappingVersion = "synthetic-v2", idempotencyKey = key, reason = "رصيد افتتاحي للتحويل" });
        Assert.Equal(HttpStatusCode.Created, openingResponse.StatusCode);
        var opening = await openingResponse.Content.ReadFromJsonAsync<JsonElement>();
        var approvalResponse = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{opening.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = opening.GetProperty("concurrencyToken").GetUInt32(), reason = "اعتماد رصيد التحويل" });
        Assert.Equal(HttpStatusCode.OK, approvalResponse.StatusCode);
        var approved = await approvalResponse.Content.ReadFromJsonAsync<JsonElement>();
        var activationResponse = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{opening.GetProperty("id").GetGuid()}/activate", new { concurrencyToken = approved.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل رصيد التحويل" });
        Assert.True(activationResponse.IsSuccessStatusCode, await activationResponse.Content.ReadAsStringAsync());
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync(DateTimeOffset? clockUtc = null)
    {
        PharmaCoreWebApplicationFactory factory = clockUtc.HasValue
            ? new ControllablePharmaCoreWebApplicationFactory(clockUtc.Value)
            : new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_identifiers, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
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
