using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.IntegrationTests;

/// <summary>
/// «حفظ» فاتورة الشراء ذري: Purchases + Inventory + CashFinancial + ذاكرة
/// آخر سعر/خصم مورد-صنف + Audit في Transaction واحدة All-or-Nothing.
/// A real PostgreSQL trigger injects a failure at the supplier-memory write,
/// after stock, payable and payment have already been flushed inside the
/// transaction; everything must roll back, and a retry with the same
/// idempotency key (or the same held invoice) must post exactly once.
/// Runs only against a verified disposable pharmacore_test_* database.
/// </summary>
public sealed class PurchaseSaveAtomicityTests
{
    private static readonly string[] PostingAuditEvents =
    [
        "PURCHASE_SAVED_POSTED", "PURCHASE_RECEIPT_POSTED", "INVENTORY_MOVEMENT_POSTED",
        "SUPPLIER_PAYABLE_POSTED", "SUPPLIER_PAYMENT_POSTED", "PURCHASE_STOCK_IDENTITY_CREATED",
        "INVENTORY_PURCHASE_POSITION_ESTABLISHED"
    ];

    [Fact]
    public async Task Purchase_save_rolls_back_everything_on_failure_and_retry_posts_exactly_once()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "علبة ذرية" });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var boxUnitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var quickJson = $$"""
            {"nameAr":"صنف ذري اختباري","barcode":"622100000777","isExpiryTracked":true,"publicPrice":"100","units":[
              {"unitDefinitionId":"{{boxUnitId}}","unitsPerReferenceUnit":"1","priceText":"100","priceKind":"Manual","baseUnitDefinitionId":null,"sellable":true,"purchasable":true}]}
            """;
        var quick = await client.PostAsync("/api/products/quick",
            new StringContent(quickJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, quick.StatusCode);
        var productId = (await quick.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "ATM-STORE", nameAr = "مخزن ذري اختباري" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(
            $"/api/inventory/stores/{storeId}/activate",
            new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل" })).StatusCode);

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new { code = "ATM-SUP", nameAr = "مورد ذري اختباري" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var drawerResponse = await client.PostAsJsonAsync("/api/cash-financial/accounts",
            new { storeLocationId = storeId, type = "CashDrawer", name = "درج ذري اختباري", isDefault = true });
        Assert.True(drawerResponse.IsSuccessStatusCode, await drawerResponse.Content.ReadAsStringAsync());
        var drawerId = (await drawerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        int priceRowsBefore;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            priceRowsBefore = await db.ProductSalePrices.CountAsync();
        }

        object PartialPayload() => new
        {
            supplierId, storeLocationId = storeId, paymentMode = "Partial", paidAmount = "300",
            cashDrawerAccountId = drawerId, idempotencyKey = "atomic-save-1",
            lines = new[]
            {
                new
                {
                    catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "10",
                    bonusQuantityText = "2", publicPrice = "100", discountPercent = "20", expiryDate = "2028-05-01"
                }
            }
        };

        // Failure injected at the supplier-memory INSERT: by then the
        // document, stock identity/movement/balance, payable and the 300
        // payment have all been flushed inside the transaction.
        await InstallFailTriggerAsync(factory, "INSERT");
        try
        {
            var failed = await client.PostAsJsonAsync("/api/purchases/save", PartialPayload());
            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        }
        finally
        {
            await DropFailTriggerAsync(factory);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.PurchaseDocuments.CountAsync());
            Assert.Equal(0, await db.PurchaseLines.CountAsync());
            Assert.Equal(0, await db.GoodsReceipts.CountAsync());
            Assert.Equal(0, await db.StockIdentities.CountAsync());
            Assert.Equal(0, await db.StockMovements.CountAsync());
            Assert.Equal(0, await db.StockBalances.CountAsync());
            Assert.Equal(0, await db.InventoryCostLayers.CountAsync());
            Assert.Equal(0, await db.SupplierPayables.CountAsync());
            Assert.Equal(0, await db.AccountMovements.CountAsync());
            Assert.Equal(0, await db.SupplierPaymentAllocations.CountAsync());
            Assert.Equal(0, await db.SupplierProductAssociations.CountAsync());
            Assert.Equal(priceRowsBefore, await db.ProductSalePrices.CountAsync());
            Assert.Equal(0, await db.SecurityAuditLogs.CountAsync(x => PostingAuditEvents.Contains(x.EventType)));
        }

        // Same key, same payload: posts exactly once.
        var save = await client.PostAsJsonAsync("/api/purchases/save", PartialPayload());
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await save.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Posted", saved.GetProperty("status").GetString());
        Assert.Equal(800m, saved.GetProperty("grandTotal").GetDecimal());
        Assert.Equal("300", saved.GetProperty("paidAmount").GetString());
        Assert.Equal("500", saved.GetProperty("supplierBalanceAfter").GetString());
        var purchaseId = saved.GetProperty("id").GetGuid();

        async Task AssertPostedOnceAsync(int documents, int receipts, int movements, decimal stock,
            int payables, decimal outstanding, int payments, decimal discount)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(documents, await db.PurchaseDocuments.CountAsync());
            Assert.Equal(receipts, await db.GoodsReceipts.CountAsync());
            Assert.Equal(movements, await db.StockMovements.CountAsync());
            Assert.Equal(stock, await db.StockBalances.SumAsync(x => x.Quantity));
            Assert.Equal(payables, await db.SupplierPayables.CountAsync(x => x.SupplierId == supplierId));
            Assert.Equal(outstanding, await db.SupplierPayables
                .Where(x => x.SupplierId == supplierId).SumAsync(x => x.OutstandingAmount));
            Assert.Equal(payments, await db.AccountMovements.CountAsync());
            var association = await db.SupplierProductAssociations.SingleAsync(x => x.SupplierId == supplierId);
            Assert.Equal(discount, association.LastDiscountPercent);
            Assert.Equal(100m, association.LastPublicPrice);
        }

        await AssertPostedOnceAsync(1, 1, 1, 12m, 1, 500m, 1, 20m);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await db.SecurityAuditLogs.CountAsync(x => x.EventType == "PURCHASE_SAVED_POSTED"));
            Assert.Equal(1, await db.SupplierPaymentAllocations.CountAsync());
            var receipt = await db.GoodsReceipts.SingleAsync();
            Assert.Equal("PayablePosted", receipt.FinancialStatus);
        }

        // Repeat with the same key returns the original, duplicates nothing.
        var repeat = await client.PostAsJsonAsync("/api/purchases/save", PartialPayload());
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        Assert.Equal(purchaseId, (await repeat.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        await AssertPostedOnceAsync(1, 1, 1, 12m, 1, 500m, 1, 20m);

        // Held invoice: a failure while saving it leaves it held, untouched.
        var hold = await client.PostAsJsonAsync("/api/purchases/hold", new
        {
            supplierId, storeLocationId = storeId, paymentMode = "Credit", paidAmount = "0",
            lines = new[]
            {
                new
                {
                    catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "5",
                    bonusQuantityText = "0", publicPrice = "100", discountPercent = "10", expiryDate = "2028-05-01"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, hold.StatusCode);
        var held = await hold.Content.ReadFromJsonAsync<JsonElement>();
        var heldId = held.GetProperty("id").GetGuid();
        var heldLineId = held.GetProperty("lines")[0].GetProperty("id").GetGuid();

        object HeldSavePayload() => new
        {
            id = heldId, supplierId, storeLocationId = storeId, paymentMode = "Credit", paidAmount = "0",
            lines = new[]
            {
                new
                {
                    id = heldLineId, catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "5",
                    bonusQuantityText = "0", publicPrice = "100", discountPercent = "10", expiryDate = "2028-05-01"
                }
            }
        };

        await InstallFailTriggerAsync(factory, "UPDATE");
        try
        {
            var failedHeldSave = await client.PostAsJsonAsync("/api/purchases/save", HeldSavePayload());
            Assert.Equal(HttpStatusCode.InternalServerError, failedHeldSave.StatusCode);
        }
        finally
        {
            await DropFailTriggerAsync(factory);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var heldDocument = await db.PurchaseDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == heldId);
            Assert.Equal(PurchaseDocumentStatus.Held, heldDocument.Status);
            Assert.Equal("5", Assert.Single(heldDocument.Lines).QuantityText);
            Assert.Equal(1, await db.SecurityAuditLogs.CountAsync(x => x.EventType == "PURCHASE_SAVED_POSTED"));
        }
        await AssertPostedOnceAsync(2, 1, 1, 12m, 1, 500m, 1, 20m);

        var heldSave = await client.PostAsJsonAsync("/api/purchases/save", HeldSavePayload());
        Assert.Equal(HttpStatusCode.OK, heldSave.StatusCode);
        var heldSaved = await heldSave.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Posted", heldSaved.GetProperty("status").GetString());
        Assert.Equal(450m, heldSaved.GetProperty("grandTotal").GetDecimal());
        Assert.Equal("950", heldSaved.GetProperty("supplierBalanceAfter").GetString());
        await AssertPostedOnceAsync(2, 2, 2, 17m, 2, 950m, 1, 10m);

        var heldRepeat = await client.PostAsJsonAsync("/api/purchases/save", HeldSavePayload());
        Assert.Equal(HttpStatusCode.OK, heldRepeat.StatusCode);
        Assert.Equal(heldId, (await heldRepeat.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        await AssertPostedOnceAsync(2, 2, 2, 17m, 2, 950m, 1, 10m);

        // Concurrent retries with the same key serialize: one posting only.
        using var secondClient = CreateClient(factory);
        Assert.Equal(HttpStatusCode.OK, (await secondClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("owner", "Owner1234!New"))).StatusCode);
        object ConcurrentPayload() => new
        {
            supplierId, storeLocationId = storeId, paymentMode = "Credit", paidAmount = "0",
            idempotencyKey = "atomic-save-concurrent",
            lines = new[]
            {
                new
                {
                    catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "1",
                    bonusQuantityText = "0", publicPrice = "100", discountPercent = "10", expiryDate = "2028-05-01"
                }
            }
        };
        var concurrent = await Task.WhenAll(
            client.PostAsJsonAsync("/api/purchases/save", ConcurrentPayload()),
            secondClient.PostAsJsonAsync("/api/purchases/save", ConcurrentPayload()));
        Assert.All(concurrent, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var concurrentIds = new List<Guid>();
        foreach (var response in concurrent)
            concurrentIds.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        Assert.Equal(concurrentIds[0], concurrentIds[1]);
        await AssertPostedOnceAsync(3, 3, 3, 18m, 3, 1040m, 1, 10m);

        // A cash invoice above the supplier limit still saves: the limit caps
        // what stays owed, and cash leaves nothing owed.
        var limitedSupplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new { code = "ATM-SUP-LIMIT", nameAr = "مورد محدود اختباري", maxPayableLimit = "100" });
        Assert.Equal(HttpStatusCode.Created, limitedSupplierResponse.StatusCode);
        var limitedSupplierId = (await limitedSupplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var cashSave = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            supplierId = limitedSupplierId, storeLocationId = storeId, paymentMode = "Cash", paidAmount = "0",
            cashDrawerAccountId = drawerId, idempotencyKey = "atomic-save-cash-limit",
            lines = new[]
            {
                new
                {
                    catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "10",
                    bonusQuantityText = "2", publicPrice = "100", discountPercent = "20", expiryDate = "2028-05-01"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, cashSave.StatusCode);
        var cashSaved = await cashSave.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Posted", cashSaved.GetProperty("status").GetString());
        Assert.Equal("800", cashSaved.GetProperty("paidAmount").GetString());
        Assert.Equal("0", cashSaved.GetProperty("supplierBalanceAfter").GetString());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0m, await db.SupplierPayables
                .Where(x => x.SupplierId == limitedSupplierId).SumAsync(x => x.OutstandingAmount));
            Assert.Equal(30m, await db.StockBalances.SumAsync(x => x.Quantity));
        }
    }

    private static async Task InstallFailTriggerAsync(PharmaCoreWebApplicationFactory factory, string operation)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE OR REPLACE FUNCTION purchase_atomic_fail() RETURNS trigger AS $$ " +
            "BEGIN RAISE EXCEPTION 'injected purchase-save failure'; END; $$ LANGUAGE plpgsql");
        await db.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS purchase_atomic_fail_trigger ON supplier_product_associations");
        await db.Database.ExecuteSqlRawAsync(operation switch
        {
            "INSERT" => "CREATE TRIGGER purchase_atomic_fail_trigger BEFORE INSERT ON supplier_product_associations " +
                        "FOR EACH ROW EXECUTE FUNCTION purchase_atomic_fail()",
            "UPDATE" => "CREATE TRIGGER purchase_atomic_fail_trigger BEFORE UPDATE ON supplier_product_associations " +
                        "FOR EACH ROW EXECUTE FUNCTION purchase_atomic_fail()",
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "INSERT or UPDATE only.")
        });
    }

    private static async Task DropFailTriggerAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync(
            "DROP TRIGGER IF EXISTS purchase_atomic_fail_trigger ON supplier_product_associations");
        await db.Database.ExecuteSqlRawAsync("DROP FUNCTION IF EXISTS purchase_atomic_fail()");
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE cash_balance_reconciliations, financial_opening_balances, supplier_payable_adjustments, supplier_payment_allocations, supplier_payables, account_movements, financial_accounts, purchase_return_lines, purchase_return_documents, goods_receipt_lines, goods_receipts, purchase_lines, purchase_documents, supplier_product_associations, suppliers, stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_sale_prices, product_identifiers, product_packaging_levels, product_packaging_definitions, unit_definitions, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار", "Owner1234!"));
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
