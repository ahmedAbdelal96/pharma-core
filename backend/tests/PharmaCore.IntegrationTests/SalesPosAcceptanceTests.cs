using System.Net;
using System.Net.Http.Json;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Authentication;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Services;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.IntegrationTests;

[Collection("SalesPosAcceptance")]
public sealed class SalesPosAcceptanceTests
{
    [Fact]
    public async Task Pos_context_uses_the_database_primary_store_when_other_active_stores_exist()
    {
        await using var fixture = await CreateFixtureAsync();
        using var response = await fixture.Client.GetAsync("/api/sales/pos/context");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("READY", payload.GetProperty("status").GetString());
        Assert.Equal(fixture.StoreId, payload.GetProperty("storeLocationId").GetGuid());
    }

    [Fact]
    public async Task Primary_store_switch_is_atomic_and_database_unique_constraint_rejects_a_second_primary()
    {
        await using var fixture = await CreateFixtureAsync();
        await using (var readScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = readScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var otherStore = await db.StoreLocations.SingleAsync(item => item.Id == fixture.OtherStoreId);
            using var response = await fixture.Client.PostAsJsonAsync($"/api/inventory/stores/{otherStore.Id}/set-primary", new
            {
                concurrencyToken = db.Entry(otherStore).Property<uint>("xmin").CurrentValue,
                reason = "اختبار تغيير المخزن الأساسي"
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        await using (var verifyScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await db.StoreLocations.CountAsync(item => item.IsPrimary));
            Assert.True(await db.StoreLocations.Where(item => item.Id == fixture.OtherStoreId).Select(item => item.IsPrimary).SingleAsync());
            Assert.False(await db.StoreLocations.Where(item => item.Id == fixture.StoreId).Select(item => item.IsPrimary).SingleAsync());
        }

        await using var constraintScope = fixture.Factory.Services.CreateAsyncScope();
        var constraintDb = constraintScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        constraintDb.StoreLocations.Add(new StoreLocation
        {
            Id = Guid.NewGuid(), Code = "SALES-CONSTRAINT", NameAr = "مخزن قيد الاختبار", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true,
            CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => constraintDb.SaveChangesAsync());
    }

    [Fact]
    public async Task Explicit_stock_identity_must_match_sale_product_and_store_without_partial_effects()
    {
        await using var fixture = await CreateFixtureAsync();
        using var productMismatch = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.DifferentProductStockId, quantityText = "1" } },
            idempotencyKey = "cross-product-stock"
        });
        using var storeMismatch = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.OtherStoreStockId, quantityText = "1" } },
            idempotencyKey = "cross-store-stock"
        });
        Assert.Equal(HttpStatusCode.Conflict, productMismatch.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, storeMismatch.StatusCode);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0, await db.SaleDocuments.CountAsync());
        Assert.Equal(0, await db.StockMovements.CountAsync(x => x.MovementType == StockMovementType.Sale));
        Assert.Equal(0, await db.AccountMovements.CountAsync(x => x.MovementType == FinancialMovementType.SaleTender));
    }

    [Fact]
    public async Task Unknown_expired_and_unestablished_stock_identities_are_blocked()
    {
        await using var fixture = await CreateFixtureAsync();
        var unknown = await AddIdentityAsync(fixture, BatchIdentityStatus.Unknown, null, true, "unknown");
        var expired = await AddIdentityAsync(fixture, BatchIdentityStatus.Verified, DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1)), true, "expired");
        var unestablished = await AddIdentityAsync(fixture, BatchIdentityStatus.Absent, null, false, "unestablished");
        foreach (var (identity, key) in new[] { (unknown, "unknown-batch"), (expired, "expired-batch"), (unestablished, "unestablished-balance") })
        {
            using var response = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
            {
                storeLocationId = fixture.StoreId,
                lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = identity, quantityText = "1" } },
                idempotencyKey = key
            });
            Assert.True(response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity);
        }
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0, await db.SaleDocuments.CountAsync());
        Assert.Equal(0, await db.AccountMovements.CountAsync());
    }

    [Fact]
    public async Task Exaggerated_refund_is_rejected_before_any_return_effect()
    {
        await using var fixture = await CreateFixtureAsync();
        using var saleResponse = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, "refund-cap-sale");
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        using var response = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = sale.GetProperty("id").GetGuid(),
            reason = "اختبار سقف الرد",
            idempotencyKey = "refund-cap-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Available", refundAmountText = "10.01" } }
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0, await db.SaleReturns.CountAsync());
        Assert.Equal(0, await db.StockMovements.CountAsync(x => x.MovementType == StockMovementType.SalesReturn));
        Assert.Equal(0, await db.AccountMovements.CountAsync(x => x.MovementType == FinancialMovementType.SaleRefund));
    }

    [Fact]
    public async Task Pure_credit_sale_is_financially_posted_by_receivable_effect()
    {
        await using var fixture = await CreateFixtureAsync();
        using var response = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId, customerId = fixture.CustomerId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            allocations = new[] { new { method = "Credit", amountText = "10" } }, idempotencyKey = "pure-credit-sale"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("POSTED", payload.GetProperty("financialStatus").GetString());
        Assert.Empty(payload.GetProperty("financialMovementIds").EnumerateArray());
        Assert.NotEqual(Guid.Empty, payload.GetProperty("receivableId").GetGuid());
    }

    [Fact]
    public async Task Cash_received_is_exactly_validated_and_change_is_persisted_without_credit_fallback()
    {
        await using var fixture = await CreateFixtureAsync();
        using var insufficient = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            cashReceivedText = "9",
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            idempotencyKey = "cash-insufficient"
        });
        Assert.Equal(HttpStatusCode.Conflict, insufficient.StatusCode);

        using var accepted = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            cashReceivedText = "12",
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForRace, quantityText = "1" } },
            idempotencyKey = "cash-change"
        });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var payload = await accepted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2", payload.GetProperty("changeText").GetString());
        Assert.False(payload.TryGetProperty("receivableId", out var receivable) && receivable.ValueKind != JsonValueKind.Null);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var sale = await db.SaleDocuments.SingleAsync(x => x.IdempotencyKey == "cash-change");
        Assert.Equal("12", sale.CashReceivedText);
        Assert.Equal("2", sale.CashChangeText);
        Assert.Equal(1, await db.SaleDocuments.CountAsync());
    }

    [Fact]
    public async Task Return_requires_explicit_refund_or_explicit_no_refund_decision()
    {
        await using var fixture = await CreateFixtureAsync();
        using var saleResponse = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, "explicit-refund-sale");
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        var saleId = sale.GetProperty("id").GetGuid();
        var lineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid();

        using var implicitZero = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "اختبار قرار مالي صريح", idempotencyKey = "implicit-zero-return",
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "1", disposition = "Quarantine" } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, implicitZero.StatusCode);

        using var noRefund = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "استلام للفحص بدون رد مالي", idempotencyKey = "explicit-no-refund",
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "1", disposition = "Quarantine", noRefund = true } }
        });
        Assert.Equal(HttpStatusCode.OK, noRefund.StatusCode);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var returnLine = await db.SaleReturnLines.SingleAsync();
        Assert.True(returnLine.NoRefund);
        Assert.Null(returnLine.RefundAmountText);
        Assert.Equal(0, await db.AccountMovements.CountAsync(x => x.MovementType == FinancialMovementType.SaleRefund));
    }

    [Fact]
    public async Task Checkout_recovery_is_durable_finite_and_changed_payloads_cannot_reuse_the_key()
    {
        await using var fixture = await CreateFixtureAsync();
        var request = new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            idempotencyKey = "recovery-attempt-1"
        };

        using var prepared = await fixture.Client.PostAsJsonAsync("/api/sales/pos/recovery/attempt", request);
        Assert.Equal(HttpStatusCode.OK, prepared.StatusCode);
        Assert.Equal("PROCESSING", (await prepared.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        using var changed = await fixture.Client.PostAsJsonAsync("/api/sales/pos/recovery/attempt", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "0.5" } },
            idempotencyKey = "recovery-attempt-1"
        });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        using var invalid = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForRace, quantityText = "0" } },
            idempotencyKey = "recovery-rejected"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var rejectedStatus = await fixture.Client.GetAsync($"/api/sales/pos/recovery?idempotencyKey=recovery-rejected&storeLocationId={fixture.StoreId}");
        Assert.Equal("REJECTED", (await rejectedStatus.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var attempt = await db.SaleCheckoutAttempts.SingleAsync(x => x.IdempotencyKey == "recovery-attempt-1");
            attempt.CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-3);
            await db.SaveChangesAsync();
        }

        using var resolved = await fixture.Client.PostAsJsonAsync($"/api/sales/pos/recovery/resolve?idempotencyKey=recovery-attempt-1&storeLocationId={fixture.StoreId}", new { reason = "مراجعة قبول مصرح بها" });
        Assert.True(resolved.StatusCode == HttpStatusCode.OK, $"{resolved.StatusCode}: {await resolved.Content.ReadAsStringAsync()}");
        Assert.Equal("ABANDONED", (await resolved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        await using var verifyScope = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(0, await verifyDb.SaleDocuments.CountAsync(x => x.IdempotencyKey == "recovery-attempt-1"));
        Assert.Equal(SaleCheckoutAttemptStatus.Abandoned, await verifyDb.SaleCheckoutAttempts.Where(x => x.IdempotencyKey == "recovery-attempt-1").Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task Recovery_release_requires_the_explicit_escalation_permission()
    {
        await using var fixture = await CreateFixtureAsync();
        using var prepared = await fixture.Client.PostAsJsonAsync("/api/sales/pos/recovery/attempt", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            idempotencyKey = "recovery-unauthorized"
        });
        Assert.Equal(HttpStatusCode.OK, prepared.StatusCode);

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            var permission = await db.Permissions.SingleAsync(x => x.Code == "sales.recovery.resolve");
            db.UserPermissionOverrides.Add(new UserPermissionOverride
            {
                Id = Guid.NewGuid(), UserAccountId = owner.Id, PermissionId = permission.Id, IsGranted = false,
                Reason = "اختبار منع تحرير محاولة البيع", GrantedByUserId = owner.Id, GrantedAtUtc = DateTimeOffset.UtcNow
            });
            var attempt = await db.SaleCheckoutAttempts.SingleAsync(x => x.IdempotencyKey == "recovery-unauthorized");
            attempt.CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-3);
            await db.SaveChangesAsync();
        }

        using var denied = await fixture.Client.PostAsJsonAsync($"/api/sales/pos/recovery/resolve?idempotencyKey=recovery-unauthorized&storeLocationId={fixture.StoreId}", new { reason = "محاولة بدون صلاحية" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await using var verifyScope = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(SaleCheckoutAttemptStatus.Pending, await verifyDb.SaleCheckoutAttempts.Where(x => x.IdempotencyKey == "recovery-unauthorized").Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task Concurrent_supervisor_recovery_resolutions_are_serialized_and_audited()
    {
        await using var fixture = await CreateFixtureAsync();
        using var prepared = await fixture.Client.PostAsJsonAsync("/api/sales/pos/recovery/attempt", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            idempotencyKey = "recovery-supervisor-race"
        });
        Assert.Equal(HttpStatusCode.OK, prepared.StatusCode);

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var attempt = await db.SaleCheckoutAttempts.SingleAsync(x => x.IdempotencyKey == "recovery-supervisor-race");
            attempt.CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-3);
            await db.SaveChangesAsync();
        }

        var supervisors = await Task.WhenAll(CreateIndependentClientAsync(fixture), CreateIndependentClientAsync(fixture));
        try
        {
            var responses = await Task.WhenAll(supervisors.Select(client => client.PostAsJsonAsync(
                $"/api/sales/pos/recovery/resolve?idempotencyKey=recovery-supervisor-race&storeLocationId={fixture.StoreId}",
                new { reason = "مراجعة مشرفين متزامنة" })));
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

            await using var verifyScope = fixture.Factory.Services.CreateAsyncScope();
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(SaleCheckoutAttemptStatus.Abandoned, await verifyDb.SaleCheckoutAttempts.Where(x => x.IdempotencyKey == "recovery-supervisor-race").Select(x => x.Status).SingleAsync());
            Assert.Equal(1, await verifyDb.SecurityAuditLogs.CountAsync(x => x.EventType == "SALE_CHECKOUT_RECOVERY_RELEASED" && x.ResourceType == "sale_checkout_attempt"));
            Assert.Equal(0, await verifyDb.SaleDocuments.CountAsync(x => x.IdempotencyKey == "recovery-supervisor-race"));
        }
        finally
        {
            foreach (var supervisor in supervisors) supervisor.Dispose();
        }
    }

    [Fact]
    public async Task Pos_catalog_search_has_bounded_query_count_with_a_synthetic_thousand_product_catalog()
    {
        await using var fixture = await CreateFixtureAsync();
        await using (var seedScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.CatalogProducts.AddRange(Enumerable.Range(1, 2_000).Select(index => new CatalogProduct
            {
                Id = Guid.NewGuid(), NameAr = $"صنف أداء {index:D4}", NameEn = $"Performance product {index:D4}", Lifecycle = ProductLifecycle.Active,
                UnitEvidenceStatus = UnitEvidenceStatus.Unresolved, CreatedAtUtc = now, UpdatedAtUtc = now
            }));
            await db.SaveChangesAsync();
        }

        using var commandCounter = new EfCommandCounter();
        using var warmup = await fixture.Client.GetAsync($"/api/sales/pos/products?storeLocationId={fixture.StoreId}&page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, warmup.StatusCode);
        commandCounter.Reset();

        var durations = new List<long>();
        var queryCounts = new List<int>();
        for (var sample = 0; sample < 20; sample++)
        {
            commandCounter.Reset();
            var stopwatch = Stopwatch.StartNew();
            using var response = await fixture.Client.GetAsync($"/api/sales/pos/products?storeLocationId={fixture.StoreId}&page=1&pageSize=50");
            stopwatch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            durations.Add(stopwatch.ElapsedMilliseconds);
            queryCounts.Add(commandCounter.Count);
        }

        durations.Sort();
        var p50 = durations[durations.Count / 2];
        var p95 = durations[(int)Math.Ceiling(durations.Count * 0.95) - 1];
        Console.WriteLine($"POS synthetic catalog performance: products=2000 pageSize=50 samples={durations.Count} p50Ms={p50} p95Ms={p95} queryCountPerRequest={string.Join(',', queryCounts)}");
        Assert.InRange(queryCounts.Max(), 1, 20);
    }

    [Fact]
    public async Task Checkout_accepts_the_supported_hundred_line_boundary_without_partial_stock_effects()
    {
        await using var fixture = await CreateFixtureAsync();
        await using (var seedScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForReturn);
            balance.Quantity = 500m;
            balance.ExactQuantityNumerator = "500";
            balance.ExactQuantityDenominator = "1";
            await db.SaveChangesAsync();
        }

        using var commandCounter = new EfCommandCounter();
        var durations = new List<long>();
        var queryCounts = new List<int>();
        for (var sample = 0; sample < 5; sample++)
        {
            commandCounter.Reset();
            var stopwatch = Stopwatch.StartNew();
            using var response = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
            {
                storeLocationId = fixture.StoreId,
                lines = Enumerable.Range(0, 100).Select(_ => new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" }).ToArray(),
                idempotencyKey = $"performance-100-lines-{sample}",
            });
            stopwatch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            durations.Add(stopwatch.ElapsedMilliseconds);
            queryCounts.Add(commandCounter.Count);
        }

        durations.Sort();
        var p50 = durations[durations.Count / 2];
        var p95 = durations[(int)Math.Ceiling(durations.Count * 0.95) - 1];
        Console.WriteLine($"POS 100-line checkout performance: samples={durations.Count} p50Ms={p50} p95Ms={p95} queryCountPerRequest={string.Join(',', queryCounts)}");
        var finalBalance = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("0", finalBalance.Numerator);
        Assert.Equal("1", finalBalance.Denominator);
    }

    [Fact]
    public async Task Customer_collection_allocates_one_payment_across_multiple_invoices_idempotently()
    {
        await using var fixture = await CreateFixtureAsync();
        using var firstResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new { storeLocationId = fixture.StoreId, customerId = fixture.CustomerId, lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } }, allocations = new[] { new { method = "Credit", amountText = "10" } }, idempotencyKey = "collection-sale-1" });
        using var secondResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new { storeLocationId = fixture.StoreId, customerId = fixture.CustomerId, lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForRace, quantityText = "1" } }, allocations = new[] { new { method = "Credit", amountText = "10" } }, idempotencyKey = "collection-sale-2" });
        var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var second = await secondResponse.Content.ReadFromJsonAsync<JsonElement>();
        using var collection = await fixture.Client.PostAsJsonAsync("/api/cash-financial/collections", new { customerId = fixture.CustomerId, storeLocationId = fixture.StoreId, amountText = "15", method = "CashDrawer", idempotencyKey = "collection-15", allocations = new[] { new { customerReceivableId = first.GetProperty("receivableId").GetGuid(), amountText = "5" }, new { customerReceivableId = second.GetProperty("receivableId").GetGuid(), amountText = "10" } } });
        Assert.Equal(HttpStatusCode.OK, collection.StatusCode);
        var collectionPayload = await collection.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, collectionPayload.GetProperty("allocations").GetArrayLength());
        using var duplicate = await fixture.Client.PostAsJsonAsync("/api/cash-financial/collections", new { customerId = fixture.CustomerId, storeLocationId = fixture.StoreId, amountText = "15", method = "CashDrawer", idempotencyKey = "collection-15", allocations = new[] { new { customerReceivableId = first.GetProperty("receivableId").GetGuid(), amountText = "5" }, new { customerReceivableId = second.GetProperty("receivableId").GetGuid(), amountText = "10" } } });
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Equal(collectionPayload.GetProperty("movementIds")[0].GetGuid(), (await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("movementIds")[0].GetGuid());
    }
    [Fact]
    public async Task Checkout_is_idempotent_and_last_stock_is_serialized_in_real_postgresql()
    {
        await using var fixture = await CreateFixtureAsync();
        using var client = fixture.Client;

        using var firstResponse = await CheckoutAsync(client, fixture, fixture.StockForReturn, "checkout-return");
        using var duplicateResponse = await CheckoutAsync(client, fixture, fixture.StockForReturn, "checkout-return");
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, duplicateResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var duplicate = await duplicateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(first.GetProperty("id").GetGuid(), duplicate.GetProperty("id").GetGuid());
        Assert.NotEqual(Guid.Empty, duplicate.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());

        using var changed = await client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "0.5" } },
            idempotencyKey = "checkout-return"
        });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        var requests = Enumerable.Range(0, 2).Select(index => CheckoutAsync(client, fixture, fixture.StockForRace, $"checkout-race-{index}"));
        var results = await Task.WhenAll(requests);
        Assert.Single(results, item => item.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, item => item.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForRace);
        Assert.Equal("0", balance.ExactQuantityNumerator);
        Assert.Equal("1", balance.ExactQuantityDenominator);
        Assert.Equal(1, await db.StockMovements.CountAsync(item => item.StockIdentityId == fixture.StockForRace && item.MovementType == StockMovementType.Sale && item.State == StockMovementState.Posted));
    }

    [Fact]
    public async Task Concurrent_returns_are_capped_and_quarantine_does_not_increase_available_stock()
    {
        await using var fixture = await CreateFixtureAsync();
        using var client = fixture.Client;

        var sale = await CheckoutAsync(client, fixture, fixture.StockForReturn, "return-sale");
        Assert.Equal(HttpStatusCode.OK, sale.StatusCode);
        var salePayload = await sale.Content.ReadFromJsonAsync<JsonElement>();
        var saleId = salePayload.GetProperty("id").GetGuid();
        var lineId = salePayload.GetProperty("lines")[0].GetProperty("id").GetGuid();

        var returns = Enumerable.Range(0, 2).Select(index => client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId,
            reason = "اختبار تزامن المرتجع",
            idempotencyKey = $"return-race-{index}",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "1", disposition = "Available", refundAmountText = "10" } }
        }));
        var responses = await Task.WhenAll(returns);
        if (!responses.Any(response => response.StatusCode == HttpStatusCode.OK))
        {
            var bodies = await Task.WhenAll(responses.Select(async response => $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}"));
            Assert.Fail(string.Join(Environment.NewLine, bodies));
        }
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

        var balanceAfterAvailableReturn = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("1", balanceAfterAvailableReturn.Numerator);
        Assert.Equal("1", balanceAfterAvailableReturn.Denominator);

        var saleAgain = await CheckoutAsync(client, fixture, fixture.StockForReturn, "quarantine-sale");
        Assert.Equal(HttpStatusCode.OK, saleAgain.StatusCode);
        var saleAgainPayload = await saleAgain.Content.ReadFromJsonAsync<JsonElement>();
        var quarantineReturn = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleAgainPayload.GetProperty("id").GetGuid(),
            reason = "اختبار الحجر",
            idempotencyKey = "quarantine-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = saleAgainPayload.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Quarantine", refundAmountText = "10" } }
        });
        Assert.Equal(HttpStatusCode.OK, quarantineReturn.StatusCode);
        var quarantinePayload = await quarantineReturn.Content.ReadFromJsonAsync<JsonElement>();
        using var duplicateQuarantine = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleAgainPayload.GetProperty("id").GetGuid(),
            reason = "اختبار الحجر",
            idempotencyKey = "quarantine-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = saleAgainPayload.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Quarantine", refundAmountText = "10" } }
        });
        Assert.Equal(HttpStatusCode.OK, duplicateQuarantine.StatusCode);
        Assert.Equal(quarantinePayload.GetProperty("id").GetGuid(), (await duplicateQuarantine.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        using var changedQuarantine = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleAgainPayload.GetProperty("id").GetGuid(),
            reason = "اختبار الحجر",
            idempotencyKey = "quarantine-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = saleAgainPayload.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "0.5", disposition = "Quarantine", refundAmountText = "5" } }
        });
        Assert.Equal(HttpStatusCode.Conflict, changedQuarantine.StatusCode);
        var balanceAfterQuarantine = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("0", balanceAfterQuarantine.Numerator);
        Assert.Equal("1", balanceAfterQuarantine.Denominator);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(2, await db.SaleReturns.CountAsync());
        Assert.Equal(2, await db.StockMovements.CountAsync(item => item.MovementType == StockMovementType.SalesReturn && item.State == StockMovementState.Posted));
        Assert.Equal(2, await db.AccountMovements.CountAsync(item => item.MovementType == FinancialMovementType.SaleRefund));
    }

    private static async Task<HttpResponseMessage> CheckoutAsync(HttpClient client, Fixture fixture, Guid stockIdentityId, string idempotencyKey)
        => await client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId, quantityText = "1" } },
            idempotencyKey
        });

    private static async Task<HttpClient> CreateIndependentClientAsync(Fixture fixture)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var owner = await db.UserAccounts.SingleAsync(item => item.Username == "sales-owner");
        var now = DateTimeOffset.UtcNow;
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        db.UserSessions.Add(new UserSession { Id = Guid.NewGuid(), UserAccountId = owner.Id, SessionTokenHash = SessionAuthenticationHandler.HashToken(token), CreatedAtUtc = now, LastSeenAtUtc = now, ExpiresAtUtc = now.AddHours(12) });
        await db.SaveChangesAsync();
        var client = fixture.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        client.DefaultRequestHeaders.Add("Cookie", $"pharmacore_session={token}");
        return client;
    }

    private sealed class EfCommandCounter : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly IDisposable subscription;
        private int count;

        public EfCommandCounter() => subscription = DiagnosticListener.AllListeners.Subscribe(this);

        public int Count => Volatile.Read(ref count);

        public void Reset() => Interlocked.Exchange(ref count, 0);

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == "Microsoft.EntityFrameworkCore") value.Subscribe(this);
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key == "Microsoft.EntityFrameworkCore.Database.Command.CommandExecuting") Interlocked.Increment(ref count);
        }

        public void Dispose() => subscription.Dispose();
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }

    private static async Task<(string Numerator, string Denominator)> ReadBalanceAsync(Fixture fixture, Guid stockIdentityId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == stockIdentityId);
        return (balance.ExactQuantityNumerator!, balance.ExactQuantityDenominator!);
    }

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE sale_checkout_attempts, sale_print_attempts, sale_return_lines, sale_returns, sale_payment_allocations, sale_lines, sale_documents, customer_collection_allocations, account_movements, customer_receivable_adjustments, customer_receivables, financial_accounts, stock_movements, stock_balances, stock_identities, store_locations, product_sale_prices, product_packaging_levels, product_packaging_definitions, product_identifiers, catalog_products, unit_definitions, customers, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IdentityCatalogSeeder>().SeedAsync();
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("sales-owner", "مالك اختبار المبيعات", "Sales1234!"));
        var owner = await db.UserAccounts.SingleAsync(item => item.Username == "sales-owner");
        var credential = await db.UserCredentials.SingleAsync(item => item.UserAccountId == owner.Id);
        credential.MustChangeOnNextLogin = false;

        var now = DateTimeOffset.UtcNow;
        var store = new StoreLocation { Id = Guid.NewGuid(), Code = "SALES-TEST", NameAr = "مخزن اختبار المبيعات", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "قطعة اختبار البيع", Code = "PCS-SALES", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = "صنف اختبار نقطة البيع", Lifecycle = ProductLifecycle.Active, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var packaging = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "MODERN", EffectiveFromUtc = now, CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        packaging.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = packaging.Id, UnitDefinitionId = unit.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true });
        var price = new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = unit.Id, Price = 10m, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = owner.Id, CreatedAtUtc = now };
        var stockA = NewStock(store, product, unit, "sales-stock-a", owner.Id, now);
        var stockB = NewStock(store, product, unit, "sales-stock-b", owner.Id, now);
        var otherStore = new StoreLocation { Id = Guid.NewGuid(), Code = "SALES-OTHER", NameAr = "مخزن اختبار آخر", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var otherStoreStock = NewStock(otherStore, product, unit, "sales-stock-other-store", owner.Id, now);
        var differentProduct = new CatalogProduct { Id = Guid.NewGuid(), NameAr = "صنف آخر لاختبار حدود المخزون", Lifecycle = ProductLifecycle.Active, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var differentProductStock = NewStock(store, differentProduct, unit, "sales-stock-other-product", owner.Id, now);
        var account = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = "درج نقدية اختبار المبيعات", IsDefault = true, IsActive = true, Currency = "EGP", CreatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var customer = new Customer { Id = Guid.NewGuid(), Code = "C-SALES-001", NameAr = "عميل اختبار المبيعات", IsActive = true, CreditEligible = true, CreditLimit = 1000m, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(store, otherStore, unit, product, differentProduct, packaging, price, stockA.Identity, stockA.Balance, stockB.Identity, stockB.Balance, otherStoreStock.Identity, otherStoreStock.Balance, differentProductStock.Identity, differentProductStock.Balance, account, customer);
        await db.SaveChangesAsync();

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        db.UserSessions.Add(new UserSession { Id = Guid.NewGuid(), UserAccountId = owner.Id, SessionTokenHash = SessionAuthenticationHandler.HashToken(token), CreatedAtUtc = now, LastSeenAtUtc = now, ExpiresAtUtc = now.AddHours(12) });
        await db.SaveChangesAsync();
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        client.DefaultRequestHeaders.Add("Cookie", $"pharmacore_session={token}");
        return new Fixture(factory, client, store.Id, otherStore.Id, product.Id, unit.Id, stockA.Identity.Id, stockB.Identity.Id, otherStoreStock.Identity.Id, differentProductStock.Identity.Id, customer.Id);
    }

    private static (StockIdentity Identity, StockBalance Balance) NewStock(StoreLocation store, CatalogProduct product, UnitDefinition unit, string key, Guid ownerId, DateTimeOffset now)
    {
        var identity = new StockIdentity { Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = unit.Id, StockIdentityKey = key, Provenance = "MODERN", BatchIdentityStatus = BatchIdentityStatus.Absent, CreatedByUserId = ownerId, UpdatedByUserId = ownerId, CreatedAtUtc = now, UpdatedAtUtc = now };
        return (identity, new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = 1m, ExactQuantityNumerator = "1", ExactQuantityDenominator = "1", Status = InventoryStockStatus.Available, EvidenceSource = "TEST_APPROVED_OPENING", AsOfUtc = now, UpdatedAtUtc = now });
    }

    private static async Task<Guid> AddIdentityAsync(Fixture fixture, BatchIdentityStatus batchStatus, DateOnly? expiryDate, bool withBalance, string key)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var now = DateTimeOffset.UtcNow;
        var identity = new StockIdentity { Id = Guid.NewGuid(), CatalogProductId = fixture.ProductId, StoreLocationId = fixture.StoreId, UnitDefinitionId = fixture.UnitId, ExpiryDate = expiryDate, BatchIdentityStatus = batchStatus, BatchReference = batchStatus == BatchIdentityStatus.Verified ? key : null, StockIdentityKey = key, Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now };
        db.StockIdentities.Add(identity);
        if (withBalance) db.StockBalances.Add(new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = 1m, ExactQuantityNumerator = "1", ExactQuantityDenominator = "1", Status = InventoryStockStatus.Available, EvidenceSource = "TEST_APPROVED_OPENING", AsOfUtc = now, UpdatedAtUtc = now });
        await db.SaveChangesAsync();
        return identity.Id;
    }

    private sealed record Fixture(PharmaCoreWebApplicationFactory Factory, HttpClient Client, Guid StoreId, Guid OtherStoreId, Guid ProductId, Guid UnitId, Guid StockForReturn, Guid StockForRace, Guid OtherStoreStockId, Guid DifferentProductStockId, Guid CustomerId) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }
}

[CollectionDefinition("SalesPosAcceptance", DisableParallelization = true)]
public sealed class SalesPosAcceptanceCollection : ICollectionFixture<object>
{
}
