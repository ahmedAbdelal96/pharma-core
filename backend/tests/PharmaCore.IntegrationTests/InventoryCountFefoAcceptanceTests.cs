using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;

namespace PharmaCore.IntegrationTests;

/// <summary>
/// Owner count/FEFO/purchase-safety acceptance against a verified disposable
/// pharmacore_test_* PostgreSQL database only.
/// </summary>
public sealed class InventoryCountFefoAcceptanceTests
{
    [Fact]
    public async Task Random_count_groups_expiry_lines_across_units_posts_immediately_and_is_idempotent()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "COUNT-001", isExpiryTracked: true);
        var may2028 = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2028, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "2", 160m);
        var may2027Box = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "2", 160m);
        var may2027Strips = await SeedIdentityAsync(factory, setup, setup.StripUnitId, new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "3", 80m);
        var dec2028 = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2028, 12, 1), BatchIdentityStatus.ExpiryOnly, null, "2", 160m);

        var sessionId = await CreateCountSessionAsync(client, setup.StoreId, "Random");
        var product = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}");
        Assert.Equal("Random", product.GetProperty("kind").GetString());
        Assert.True(product.GetProperty("isExpiryTracked").GetBoolean());
        Assert.Equal("7", product.GetProperty("expectedTotalQuantityText").GetString());
        var lines = product.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(3, lines.Count);
        var may2027Line = lines.Single(line => line.GetProperty("expiryDate").GetString() == "2027-05-01");
        Assert.Equal("3", may2027Line.GetProperty("expectedQuantityText").GetString());
        Assert.Equal(2, may2027Line.GetProperty("stockIdentityIds").GetArrayLength());
        var fingerprint = product.GetProperty("fingerprint").GetString()!;

        object LineFor(string expiry, object[] components) => new
        {
            sourceStockIdentityIds = lines.Single(line => line.GetProperty("expiryDate").GetString() == expiry)
                .GetProperty("stockIdentityIds").EnumerateArray().Select(item => item.GetGuid()).ToArray(),
            expiryDate = expiry,
            batchReference = (string?)null,
            components
        };
        var request = new
        {
            idempotencyKey = "count-random-1",
            expectedFingerprint = fingerprint,
            reason = "جرد عشوائي اختبار",
            lines = new[]
            {
                LineFor("2028-05-01", [new { unitDefinitionId = setup.BoxUnitId, quantityText = "2" }]),
                LineFor("2027-05-01", [new { unitDefinitionId = setup.BoxUnitId, quantityText = "2" }]),
                LineFor("2028-12-01", [new { unitDefinitionId = setup.BoxUnitId, quantityText = "0" }])
            }
        };
        var posted = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}/post", request);
        Assert.True(posted.StatusCode == HttpStatusCode.OK, await posted.Content.ReadAsStringAsync());
        var body = await posted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("7", body.GetProperty("beforeTotalQuantityText").GetString());
        Assert.Equal("4", body.GetProperty("afterTotalQuantityText").GetString());
        Assert.Equal("-3", body.GetProperty("varianceQuantityText").GetString());
        Assert.False(body.GetProperty("idempotentReplay").GetBoolean());
        var itemId = body.GetProperty("stockCountItemId").GetGuid();
        Assert.NotEmpty(body.GetProperty("movements").EnumerateArray());

        var replay = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}/post", request);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var replayBody = await replay.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(replayBody.GetProperty("idempotentReplay").GetBoolean());
        Assert.Equal(itemId, replayBody.GetProperty("stockCountItemId").GetGuid());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0m, await BalanceAsync(db, dec2028));
        var totalAfter = await db.StockBalances
            .Where(balance => new[] { may2028, may2027Box, dec2028 }.Contains(balance.StockIdentityId))
            .SumAsync(balance => balance.Quantity ?? 0m);
        var stripsAfter = await BalanceAsync(db, may2027Strips);
        Assert.Equal(4m, totalAfter + stripsAfter / 3m);
        Assert.Equal(1, await db.StockCountItems.CountAsync(item => item.Id == itemId));
        Assert.True(await db.StockMovements.AnyAsync(movement => movement.StockCountItemId == itemId
            && movement.BalanceBeforeExactNumerator != null && movement.BalanceAfterExactNumerator != null));
        Assert.True(await db.SecurityAuditLogs.AnyAsync(log => log.EventType == "INVENTORY_COUNT_ITEM_POSTED" && log.ResourceId == itemId.ToString()));
        var session = await db.StockCountSessions.SingleAsync(item => item.Id == sessionId);
        Assert.Equal(StockCountSessionStatus.InProgress, session.Status);

        var movements = await client.GetFromJsonAsync<JsonElement>(
            $"/api/inventory/movements?catalogProductId={setup.ProductId}&page=1&pageSize=25");
        var movementRows = movements.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(movementRows);
        Assert.All(movementRows, row =>
        {
            Assert.Equal(setup.ProductId, row.GetProperty("catalogProductId").GetGuid());
            Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("productNameAr").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("unitNameAr").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("actorName").GetString()));
            Assert.NotEqual(JsonValueKind.Null, row.GetProperty("balanceBeforeQuantityText").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, row.GetProperty("balanceAfterQuantityText").ValueKind);
        });
        Assert.Contains(movementRows, row => row.GetProperty("expiryDate").GetString() == "2028-12-01");
    }

    [Fact]
    public async Task Count_conflict_returns_refreshed_snapshot_after_sale_and_expiry_correction_transfers_cost()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "COUNT-002", isExpiryTracked: true);
        var oldIdentity = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "6", 480m);
        var sessionId = await CreateCountSessionAsync(client, setup.StoreId, "Random");
        var product = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}");
        var staleFingerprint = product.GetProperty("fingerprint").GetString()!;
        var sourceIds = product.GetProperty("lines")[0].GetProperty("stockIdentityIds").EnumerateArray().Select(item => item.GetGuid()).ToArray();

        // Sales keep running during the count.
        await using (var saleScope = factory.Services.CreateAsyncScope())
        {
            var inventory = saleScope.ServiceProvider.GetRequiredService<IInventoryCoreService>();
            var sale = await inventory.PostFefoSaleAsync(new InventoryFefoSalePostingRequest(
                setup.ProductId, setup.StoreId, setup.BoxUnitId, "1",
                setup.PackagingDefinitionId, setup.PackagingVersion, Guid.NewGuid(), Guid.NewGuid(),
                1, "count-conflict-sale-1", "بيع أثناء الجرد"));
            Assert.Single(sale.Allocations);
        }

        object CountRequest(string fingerprint, string key) => new
        {
            idempotencyKey = key,
            expectedFingerprint = fingerprint,
            reason = "تصحيح صلاحية بالجرد",
            lines = new[]
            {
                new
                {
                    sourceStockIdentityIds = sourceIds,
                    expiryDate = "2028-05-01",
                    batchReference = (string?)null,
                    components = new[]
                    {
                        new { unitDefinitionId = setup.BoxUnitId, quantityText = "3" },
                        new { unitDefinitionId = setup.StripUnitId, quantityText = "2" },
                        new { unitDefinitionId = setup.TabletUnitId, quantityText = "4" }
                    }
                }
            }
        };

        var conflict = await client.PostAsJsonAsync(
            $"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}/post",
            CountRequest(staleFingerprint, "count-conflict-1"));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var conflictBody = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        var current = conflictBody.GetProperty("currentProduct");
        Assert.Equal("5", current.GetProperty("expectedTotalQuantityText").GetString());
        var freshFingerprint = current.GetProperty("fingerprint").GetString()!;

        var posted = await client.PostAsJsonAsync(
            $"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}/post",
            CountRequest(freshFingerprint, "count-conflict-2"));
        Assert.True(posted.StatusCode == HttpStatusCode.OK, await posted.Content.ReadAsStringAsync());
        var body = await posted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("5", body.GetProperty("beforeTotalQuantityText").GetString());
        Assert.Equal("3.8", body.GetProperty("afterTotalQuantityText").GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0m, await BalanceAsync(db, oldIdentity));
        var newIdentity = await db.StockIdentities.SingleAsync(identity =>
            identity.CatalogProductId == setup.ProductId && identity.ExpiryDate == new DateOnly(2028, 5, 1));
        Assert.Equal(3.8m, await BalanceAsync(db, newIdentity.Id));
        var transferredValue = await db.InventoryCostLayers
            .Where(layer => layer.StockIdentityId == newIdentity.Id)
            .SumAsync(layer => layer.RemainingValue ?? 0m);
        Assert.Equal(304m, transferredValue);

        var complete = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/complete", new { reason = "انتهى الجرد العشوائي" });
        Assert.True(complete.StatusCode == HttpStatusCode.OK, await complete.Content.ReadAsStringAsync());
        var completed = await complete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Posted", completed.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, completed.GetProperty("completedAtUtc").ValueKind);
    }

    [Fact]
    public async Task Full_count_captures_scope_and_cannot_complete_until_every_product_is_counted()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var first = await CreateProductSetupAsync(client, factory, "COUNT-FULL-1", isExpiryTracked: true);
        var second = await CreateProductSetupAsync(client, factory, "COUNT-FULL-2", isExpiryTracked: false, existingStoreId: first.StoreId);

        var create = await client.PostAsJsonAsync("/api/inventory/count-sessions", new
        {
            storeLocationId = first.StoreId,
            kind = "Full",
            reason = "جرد كامل دوري"
        });
        Assert.True(create.StatusCode == HttpStatusCode.Created, await create.Content.ReadAsStringAsync());
        var session = await create.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = session.GetProperty("id").GetGuid();
        Assert.Equal("Full", session.GetProperty("kind").GetString());
        Assert.Equal(2, session.GetProperty("scopeProductCount").GetInt32());

        var earlyComplete = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/complete", new { reason = "محاولة مبكرة" });
        Assert.Equal(HttpStatusCode.Conflict, earlyComplete.StatusCode);

        foreach (var setup in new[] { first, second })
        {
            var product = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}");
            Assert.True(product.GetProperty("isInFullScope").GetBoolean());
            var posted = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}/post", new
            {
                idempotencyKey = $"full-count-{setup.ProductId:N}",
                expectedFingerprint = product.GetProperty("fingerprint").GetString(),
                reason = "جرد كامل",
                lines = Array.Empty<object>()
            });
            Assert.True(posted.StatusCode == HttpStatusCode.OK, await posted.Content.ReadAsStringAsync());
        }

        var complete = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/complete", new { reason = "اكتمل الجرد الكامل" });
        Assert.True(complete.StatusCode == HttpStatusCode.OK, await complete.Content.ReadAsStringAsync());
        var completed = await complete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, completed.GetProperty("countedProductCount").GetInt32());
        Assert.Equal("Posted", completed.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Fefo_splits_across_units_excludes_expired_and_unproven_and_replays_idempotently()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "FEFO-001", isExpiryTracked: true);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await SeedIdentityAsync(factory, setup, setup.BoxUnitId, today.AddDays(-1), BatchIdentityStatus.ExpiryOnly, null, "10", 800m);
        await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2027, 1, 1), BatchIdentityStatus.NotSupplied, null, "10", 800m);
        var strips = await SeedIdentityAsync(factory, setup, setup.StripUnitId, new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "3", 80m);
        var boxes = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2028, 5, 1), BatchIdentityStatus.Verified, "B-2028", "2", 170m);

        var saleId = Guid.NewGuid();
        var saleLineId = Guid.NewGuid();
        InventoryFefoSalePostingRequest Request(string quantity, string key) => new(
            setup.ProductId, setup.StoreId, setup.BoxUnitId, quantity,
            setup.PackagingDefinitionId, setup.PackagingVersion, saleId, saleLineId,
            1, key, "بيع FEFO اختبار");

        await using var scope = factory.Services.CreateAsyncScope();
        var inventory = scope.ServiceProvider.GetRequiredService<IInventoryCoreService>();
        var result = await inventory.PostFefoSaleAsync(Request("2", "fefo-sale-1"));
        Assert.False(result.IdempotentReplay);
        Assert.Equal(2, result.Allocations.Count);
        Assert.Equal(strips, result.Allocations[0].StockIdentityId);
        Assert.Equal("1", result.Allocations[0].QuantityText);
        Assert.Equal(boxes, result.Allocations[1].StockIdentityId);
        Assert.Equal("1", result.Allocations[1].QuantityText);
        Assert.Equal("B-2028", result.Allocations[1].BatchReference);

        var replay = await inventory.PostFefoSaleAsync(Request("2", "fefo-sale-1"));
        Assert.True(replay.IdempotentReplay);
        Assert.Equal(result.Allocations.Select(item => item.MovementId), replay.Allocations.Select(item => item.MovementId));

        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0m, await BalanceAsync(db, strips));
        Assert.Equal(1m, await BalanceAsync(db, boxes));
        Assert.Equal(2, await db.StockMovements.CountAsync(movement => movement.SourceDocumentId == saleId.ToString()));

        await Assert.ThrowsAsync<ApplicationConflictException>(
            () => inventory.PostFefoSaleAsync(Request("100", "fefo-sale-too-much") with { SaleLineId = Guid.NewGuid() }));
        Assert.Equal(1m, await BalanceAsync(db, boxes));
    }

    [Fact]
    public async Task Concurrent_fefo_sales_cannot_oversell_last_stock()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "FEFO-RACE-1", isExpiryTracked: true);
        var identity = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2028, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "3", 240m);

        async Task<string> SellAsync(string key)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var inventory = scope.ServiceProvider.GetRequiredService<IInventoryCoreService>();
            try
            {
                await inventory.PostFefoSaleAsync(new InventoryFefoSalePostingRequest(
                    setup.ProductId, setup.StoreId, setup.BoxUnitId, "2",
                    setup.PackagingDefinitionId, setup.PackagingVersion, Guid.NewGuid(), Guid.NewGuid(),
                    1, key, "بيع متزامن"));
                return "posted";
            }
            catch (ApplicationConflictException)
            {
                return "conflict";
            }
        }

        var outcomes = await Task.WhenAll(SellAsync("fefo-race-a"), SellAsync("fefo-race-b"));
        Assert.Equal(1, outcomes.Count(outcome => outcome == "posted"));
        Assert.Equal(1, outcomes.Count(outcome => outcome == "conflict"));

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1m, await BalanceAsync(db, identity));
    }

    [Fact]
    public async Task Purchase_receipt_rejects_identity_that_does_not_match_line_expiry_and_classifies_positions()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "PUR-SAFE-1", isExpiryTracked: true);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = $"SAFE-{suffix}", nameAr = $"مورد سلامة {suffix}" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(
            $"/api/suppliers/{supplierId}/products", new { catalogProductId = setup.ProductId, lastBuyPrice = 80m })).StatusCode);

        async Task<(Guid PurchaseId, Guid LineId)> ApprovedPurchaseAsync(string invoice, DateOnly? expiry)
        {
            var response = await client.PostAsJsonAsync("/api/purchases", new
            {
                supplierId,
                storeLocationId = setup.StoreId,
                invoiceNumber = invoice,
                invoiceDate = "2026-12-30",
                idempotencyKey = $"purchase-{invoice}",
                lines = new[]
                {
                    new
                    {
                        catalogProductId = setup.ProductId,
                        unitDefinitionId = setup.BoxUnitId,
                        quantityText = "5",
                        bonusQuantityText = "0",
                        unitCost = 80m,
                        expiryDate = expiry,
                        batchReference = (string?)null
                    }
                }
            });
            Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            var purchase = await response.Content.ReadFromJsonAsync<JsonElement>();
            var purchaseId = purchase.GetProperty("id").GetGuid();
            var lineId = purchase.GetProperty("lines")[0].GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/submit", null)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/approve", null)).StatusCode);
            return (purchaseId, lineId);
        }

        // Wrong expiry identity: receipt must fail closed with no stock effect.
        var (wrongPurchaseId, wrongLineId) = await ApprovedPurchaseAsync($"SAFE-WRONG-{suffix}", new DateOnly(2028, 5, 1));
        var wrongIdentityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new
        {
            catalogProductId = setup.ProductId,
            storeLocationId = setup.StoreId,
            unitDefinitionId = setup.BoxUnitId,
            batchIdentityStatus = "ExpiryOnly",
            expiryDate = new DateOnly(2029, 5, 1)
        });
        Assert.Equal(HttpStatusCode.Created, wrongIdentityResponse.StatusCode);
        var wrongIdentityId = (await wrongIdentityResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var wrongReceipt = await client.PostAsJsonAsync($"/api/purchases/{wrongPurchaseId}/receipts", new
        {
            idempotencyKey = $"receipt-wrong-{suffix}",
            lines = new[] { new { purchaseLineId = wrongLineId, stockIdentityId = wrongIdentityId, unitDefinitionId = setup.BoxUnitId, quantityText = "5", bonusQuantityText = "0" } }
        });
        Assert.Equal(HttpStatusCode.OK, wrongReceipt.StatusCode);
        var wrongReceiptBody = await wrongReceipt.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("PostingFailed", wrongReceiptBody.GetProperty("status").GetString());

        // Correct expiry without batch: ExpiryOnly, receipt posts.
        var (purchaseId, lineId) = await ApprovedPurchaseAsync($"SAFE-OK-{suffix}", new DateOnly(2028, 5, 1));
        var identityResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/stock-identities", new
        {
            purchaseLineId = lineId,
            expiryDate = new DateOnly(2028, 5, 1),
            batchReference = (string?)null
        });
        Assert.True(identityResponse.IsSuccessStatusCode, await identityResponse.Content.ReadAsStringAsync());
        var identity = await identityResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ExpiryOnly", identity.GetProperty("batchIdentityStatus").GetString());
        var identityId = identity.GetProperty("id").GetGuid();
        var receipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new
        {
            idempotencyKey = $"receipt-ok-{suffix}",
            lines = new[] { new { purchaseLineId = lineId, stockIdentityId = identityId, unitDefinitionId = setup.BoxUnitId, quantityText = "5", bonusQuantityText = "0" } }
        });
        Assert.True(receipt.StatusCode == HttpStatusCode.OK, await receipt.Content.ReadAsStringAsync());
        Assert.Equal("Posted", (await receipt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(5m, await BalanceAsync(db, identityId));
        Assert.False(await db.StockBalances.AnyAsync(balance => balance.StockIdentityId == wrongIdentityId));
    }

    [Fact]
    public async Task Non_tracked_purchase_without_expiry_or_batch_is_absent_and_receives()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "PUR-ABSENT-1", isExpiryTracked: false);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = $"ABS-{suffix}", nameAr = $"مورد غياب {suffix}" });
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(
            $"/api/suppliers/{supplierId}/products", new { catalogProductId = setup.ProductId, lastBuyPrice = 10m })).StatusCode);
        var purchaseResponse = await client.PostAsJsonAsync("/api/purchases", new
        {
            supplierId,
            storeLocationId = setup.StoreId,
            invoiceNumber = $"ABS-{suffix}",
            invoiceDate = "2026-12-30",
            idempotencyKey = $"purchase-absent-{suffix}",
            lines = new[]
            {
                new
                {
                    catalogProductId = setup.ProductId,
                    unitDefinitionId = setup.BoxUnitId,
                    quantityText = "4",
                    bonusQuantityText = "0",
                    unitCost = 10m,
                    expiryDate = (DateOnly?)null,
                    batchReference = (string?)null
                }
            }
        });
        Assert.True(purchaseResponse.StatusCode == HttpStatusCode.Created, await purchaseResponse.Content.ReadAsStringAsync());
        var purchase = await purchaseResponse.Content.ReadFromJsonAsync<JsonElement>();
        var purchaseId = purchase.GetProperty("id").GetGuid();
        var lineId = purchase.GetProperty("lines")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/approve", null)).StatusCode);

        var identityResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/stock-identities", new
        {
            purchaseLineId = lineId,
            expiryDate = (DateOnly?)null,
            batchReference = (string?)null
        });
        Assert.True(identityResponse.IsSuccessStatusCode, await identityResponse.Content.ReadAsStringAsync());
        var identity = await identityResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Absent", identity.GetProperty("batchIdentityStatus").GetString());
        var identityId = identity.GetProperty("id").GetGuid();

        var receipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new
        {
            idempotencyKey = $"receipt-absent-{suffix}",
            lines = new[] { new { purchaseLineId = lineId, stockIdentityId = identityId, unitDefinitionId = setup.BoxUnitId, quantityText = "4", bonusQuantityText = "0" } }
        });
        Assert.True(receipt.StatusCode == HttpStatusCode.OK, await receipt.Content.ReadAsStringAsync());
        Assert.Equal("Posted", (await receipt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    // ------------------------------------------------------------- helpers


    /// <summary>
    /// JSON contract exactly as the count/movements screens consume it
    /// (frontend field names, singular stockIdentityId on POST).
    /// </summary>
    [Fact]
    public async Task Count_json_contract_matches_frontend_field_names()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var setup = await CreateProductSetupAsync(client, factory, "COUNT-JSON-001", isExpiryTracked: true);
        var other = await CreateProductSetupAsync(client, factory, "COUNT-JSON-002", isExpiryTracked: true, setup.StoreId);
        var boxIdentity = await SeedIdentityAsync(factory, setup, setup.BoxUnitId, new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "2", 160m);
        var stripIdentity = await SeedIdentityAsync(factory, setup, setup.StripUnitId, new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, null, "3", 80m);

        var sessionResponse = await client.PostAsJsonAsync("/api/inventory/count-sessions", new
        {
            storeLocationId = setup.StoreId,
            kind = "Full",
            reason = "جرد كامل عقد JSON"
        });
        Assert.True(sessionResponse.StatusCode == HttpStatusCode.Created, await sessionResponse.Content.ReadAsStringAsync());
        var session = await sessionResponse.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = session.GetProperty("id").GetGuid();
        Assert.False(string.IsNullOrWhiteSpace(session.GetProperty("storeNameAr").GetString()));
        Assert.Equal(2, session.GetProperty("progress").GetProperty("totalProductCount").GetInt32());
        Assert.Equal(0, session.GetProperty("progress").GetProperty("countedProductCount").GetInt32());
        Assert.Equal(2, session.GetProperty("progress").GetProperty("remainingProductCount").GetInt32());

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}");
        var uncounted = detail.GetProperty("uncountedProducts").EnumerateArray().ToList();
        Assert.Equal(2, uncounted.Count);
        Assert.Contains(uncounted, row => row.GetProperty("catalogProductId").GetGuid() == setup.ProductId
            && row.GetProperty("primaryIdentifier").GetString() == "COUNT-JSON-001");
        Assert.Empty(detail.GetProperty("countedProducts").EnumerateArray());

        var product = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}");
        Assert.True(product.GetProperty("expiryTracked").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(product.GetProperty("expectedFingerprint").GetString()));
        Assert.Equal(product.GetProperty("fingerprint").GetString(), product.GetProperty("expectedFingerprint").GetString());
        Assert.Equal("COUNT-JSON-001", product.GetProperty("primaryIdentifier").GetString());
        Assert.False(string.IsNullOrWhiteSpace(product.GetProperty("storeNameAr").GetString()));
        Assert.False(product.GetProperty("alreadyCounted").GetBoolean());
        Assert.Equal("3", product.GetProperty("expectedTotalQuantityText").GetString());
        var line = Assert.Single(product.GetProperty("lines").EnumerateArray());
        Assert.Equal(JsonValueKind.String, line.GetProperty("expectedQuantityText").ValueKind);
        Assert.Equal("3", line.GetProperty("expectedQuantityText").GetString());
        var singularIdentityId = line.GetProperty("stockIdentityId").GetGuid();
        Assert.Contains(singularIdentityId, new[] { boxIdentity, stripIdentity });
        Assert.Equal(2, line.GetProperty("stockIdentityIds").GetArrayLength());

        // POST exactly like the screen: singular stockIdentityId, no plural.
        var posted = await client.PostAsJsonAsync($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}/post", new
        {
            expectedFingerprint = product.GetProperty("expectedFingerprint").GetString(),
            idempotencyKey = "count-json-1",
            lines = new[]
            {
                new
                {
                    stockIdentityId = (Guid?)singularIdentityId,
                    expiryDate = "2027-05-01",
                    batchReference = (string?)null,
                    components = new[] { new { unitDefinitionId = setup.BoxUnitId, quantityText = "2" } }
                }
            }
        });
        Assert.True(posted.StatusCode == HttpStatusCode.OK, await posted.Content.ReadAsStringAsync());
        var body = await posted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("productNameAr").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("countedByName").GetString()));
        Assert.Equal("3", body.GetProperty("beforeTotalQuantityDisplay").GetString());
        Assert.Equal("2", body.GetProperty("afterTotalQuantityDisplay").GetString());
        Assert.Equal(2, body.GetProperty("progress").GetProperty("totalProductCount").GetInt32());
        Assert.Equal(1, body.GetProperty("progress").GetProperty("countedProductCount").GetInt32());
        Assert.Equal(1, body.GetProperty("progress").GetProperty("remainingProductCount").GetInt32());
        var postedLine = Assert.Single(body.GetProperty("lines").EnumerateArray());
        Assert.Equal("3", postedLine.GetProperty("beforeQuantityDisplay").GetString());
        Assert.Equal("2", postedLine.GetProperty("afterQuantityDisplay").GetString());
        Assert.Equal("-1", postedLine.GetProperty("varianceQuantityDisplay").GetString());

        var after = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}/products/{setup.ProductId}");
        Assert.True(after.GetProperty("alreadyCounted").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, after.GetProperty("countedAtUtc").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(after.GetProperty("countedByName").GetString()));

        var detailAfter = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/count-sessions/{sessionId}");
        Assert.Single(detailAfter.GetProperty("uncountedProducts").EnumerateArray());
        var countedRow = Assert.Single(detailAfter.GetProperty("countedProducts").EnumerateArray());
        Assert.Equal(setup.ProductId, countedRow.GetProperty("catalogProductId").GetGuid());
        Assert.Equal("COUNT-JSON-001", countedRow.GetProperty("primaryIdentifier").GetString());
        Assert.Equal("3", countedRow.GetProperty("beforeQuantityDisplay").GetString());
        Assert.Equal("2", countedRow.GetProperty("afterQuantityDisplay").GetString());
        _ = other;

        var movements = await client.GetFromJsonAsync<JsonElement>(
            $"/api/inventory/movements?catalogProductId={setup.ProductId}&page=1&pageSize=25");
        var rows = movements.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(rows);
        Assert.All(rows, row =>
        {
            Assert.Equal("COUNT-JSON-001", row.GetProperty("productPrimaryIdentifier").GetString());
            Assert.Equal(row.GetProperty("balanceBeforeQuantityText").GetString(), row.GetProperty("beforeQuantityText").GetString());
            Assert.Equal(row.GetProperty("balanceBeforeQuantityText").GetString(), row.GetProperty("beforeQuantityDisplay").GetString());
            Assert.Equal(row.GetProperty("balanceAfterQuantityText").GetString(), row.GetProperty("afterQuantityText").GetString());
            Assert.Equal(row.GetProperty("balanceAfterQuantityText").GetString(), row.GetProperty("afterQuantityDisplay").GetString());
        });
    }

    private sealed record ProductSetup(
        Guid ProductId, Guid StoreId, Guid BoxUnitId, Guid StripUnitId, Guid TabletUnitId,
        Guid PackagingDefinitionId, int PackagingVersion);

    private static async Task<ProductSetup> CreateProductSetupAsync(
        HttpClient client, PharmaCoreWebApplicationFactory factory, string code, bool isExpiryTracked, Guid? existingStoreId = null)
    {
        var productResponse = await client.PostAsJsonAsync("/api/products", new
        {
            nameAr = $"صنف {code}",
            identifiers = new[] { new { kind = "ProductCode", rawValue = code } }
        });
        Assert.True(productResponse.StatusCode == HttpStatusCode.Created, await productResponse.Content.ReadAsStringAsync());
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var product = await db.CatalogProducts.SingleAsync(item => item.Id == productId);
            product.IsExpiryTracked = isExpiryTracked;
            await db.SaveChangesAsync();
        }

        async Task<Guid> UnitAsync(string name)
        {
            var response = await client.PostAsJsonAsync("/api/products/units", new { nameAr = name });
            Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        var boxId = await UnitAsync($"علبة {code}");
        var stripId = await UnitAsync($"شريط {code}");
        var tabletId = await UnitAsync($"قرص {code}");
        var draftResponse = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new
        {
            levels = new[]
            {
                new { levelOrder = 1, unitDefinitionId = boxId, unitsPerReferenceUnit = "1", sellable = true, purchasable = true },
                new { levelOrder = 2, unitDefinitionId = stripId, unitsPerReferenceUnit = "3", sellable = true, purchasable = true },
                new { levelOrder = 3, unitDefinitionId = tabletId, unitsPerReferenceUnit = "30", sellable = true, purchasable = true }
            }
        });
        Assert.True(draftResponse.StatusCode == HttpStatusCode.Created, await draftResponse.Content.ReadAsStringAsync());
        var draft = await draftResponse.Content.ReadFromJsonAsync<JsonElement>();
        var definitionId = draft.GetProperty("id").GetGuid();
        var version = draft.GetProperty("versionNumber").GetInt32();
        var approval = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{definitionId}/approve", new
        {
            concurrencyToken = draft.GetProperty("concurrencyToken").GetUInt32(),
            reason = "عبوة اختبار الجرد وFEFO"
        });
        Assert.True(approval.StatusCode == HttpStatusCode.OK, await approval.Content.ReadAsStringAsync());

        Guid storeId;
        if (existingStoreId.HasValue)
        {
            storeId = existingStoreId.Value;
        }
        else
        {
            var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = $"STORE-{code}", nameAr = $"مخزن {code}" });
            Assert.True(storeResponse.StatusCode == HttpStatusCode.Created, await storeResponse.Content.ReadAsStringAsync());
            var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
            storeId = store.GetProperty("id").GetGuid();
            var activate = await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new
            {
                concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(),
                reason = "تفعيل مخزن اختبار"
            });
            Assert.True(activate.StatusCode == HttpStatusCode.OK, await activate.Content.ReadAsStringAsync());
        }

        return new ProductSetup(productId, storeId, boxId, stripId, tabletId, definitionId, version);
    }

    private static async Task<Guid> SeedIdentityAsync(
        PharmaCoreWebApplicationFactory factory, ProductSetup setup, Guid unitId,
        DateOnly? expiry, BatchIdentityStatus status, string? batch, string quantityText, decimal costValue)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var now = DateTimeOffset.UtcNow;
        var identity = new StockIdentity
        {
            Id = Guid.NewGuid(),
            CatalogProductId = setup.ProductId,
            StoreLocationId = setup.StoreId,
            UnitDefinitionId = unitId,
            ExpiryDate = expiry,
            BatchIdentityStatus = status,
            BatchReference = batch,
            StockIdentityKey = $"{setup.ProductId:N}|{setup.StoreId:N}|{unitId:N}|{expiry?.ToString("yyyy-MM-dd") ?? "NULL"}|{status}|{batch ?? "NULL"}",
            Provenance = "MODERN",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.StockIdentities.Add(identity);
        var quantity = decimal.Parse(quantityText, System.Globalization.CultureInfo.InvariantCulture);
        db.StockBalances.Add(new StockBalance
        {
            Id = Guid.NewGuid(),
            StockIdentityId = identity.Id,
            Quantity = quantity,
            ExactQuantityNumerator = quantityText,
            ExactQuantityDenominator = "1",
            Status = quantity == 0m ? InventoryStockStatus.EstablishedZero : InventoryStockStatus.Available,
            EvidenceSource = "TEST_SEED",
            AsOfUtc = now,
            UpdatedAtUtc = now
        });
        var seedMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = setup.ProductId,
            StoreLocationId = setup.StoreId, UnitDefinitionId = unitId, MovementType = StockMovementType.Opening,
            State = StockMovementState.Posted, Quantity = quantity, ExactQuantityNumerator = quantityText,
            ExactQuantityDenominator = "1", SourceModule = "Tests", SourceDocumentId = "test-seed",
            IdempotencyKey = $"test-seed:{identity.Id:N}", EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now,
            BalanceBeforeExactNumerator = "0", BalanceBeforeExactDenominator = "1",
            BalanceAfterExactNumerator = quantityText, BalanceAfterExactDenominator = "1",
            ActorUserId = await db.UserAccounts.Select(user => (Guid?)user.Id).FirstOrDefaultAsync()
        };
        db.StockMovements.Add(seedMovement);
        db.InventoryCostLayers.Add(new InventoryCostLayer
        {
            Id = Guid.NewGuid(),
            StockIdentityId = identity.Id,
            SourceStockMovementId = seedMovement.Id,
            SourceDocumentId = "test-seed",
            Status = InventoryCostStatus.Verified,
            Currency = "EGP",
            SourceAmount = costValue,
            OriginalValue = costValue,
            RemainingValue = costValue,
            UnitCostScale12 = quantity == 0m ? null : costValue / quantity,
            OriginalQuantityNumerator = quantityText,
            OriginalQuantityDenominator = "1",
            RemainingQuantityNumerator = quantityText,
            RemainingQuantityDenominator = "1",
            EffectiveAtUtc = now,
            CreatedAtUtc = now
        });
        await db.SaveChangesAsync();
        return identity.Id;
    }

    private static async Task<decimal> BalanceAsync(PharmaCoreDbContext db, Guid identityId)
        => await db.StockBalances.AsNoTracking()
            .Where(balance => balance.StockIdentityId == identityId)
            .Select(balance => balance.Quantity ?? 0m)
            .SingleAsync();

    private static async Task<Guid> CreateCountSessionAsync(HttpClient client, Guid storeId, string kind)
    {
        var response = await client.PostAsJsonAsync("/api/inventory/count-sessions", new
        {
            storeLocationId = storeId,
            kind,
            reason = "جلسة جرد اختبار"
        });
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_identifiers, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>()
            .BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار الجرد", "Owner1234!"));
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
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest("Owner1234!", "Owner1234!New", "Owner1234!New"))).StatusCode);
    }
}
