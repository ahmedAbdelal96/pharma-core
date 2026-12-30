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

namespace PharmaCore.IntegrationTests;

/// <summary>
/// Owner slice 2026-12-30: quick-add, supplier-item memory, hold/save in one
/// button, expiry gate, supplier limit, posted edit and bonus return credit.
/// Runs only against a verified disposable pharmacore_test_* database.
/// </summary>
public sealed class OwnerProductsPurchasesAcceptanceTests
{
    [Fact]
    public async Task Owner_purchase_flow_quick_hold_save_limit_edit_and_bonus_return()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        async Task<Guid> CreateUnitAsync(string name)
        {
            var response = await client.PostAsJsonAsync("/api/products/units", new { nameAr = name });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        var boxUnitId = await CreateUnitAsync("علبة اختبارية");
        var stripUnitId = await CreateUnitAsync("شريط اختباري");
        var tabletUnitId = await CreateUnitAsync("قرص اختباري");

        // Exact frontend JSON shape: exact-text prices/factors, Manual|Derived.
        var quickJson = $$"""
            {"nameAr":"ديكانست اختباري","barcode":"622100000001","isExpiryTracked":true,"publicPrice":"100","units":[
              {"unitDefinitionId":"{{boxUnitId}}","unitsPerReferenceUnit":"1","priceText":"100","priceKind":"Manual","baseUnitDefinitionId":null,"sellable":true,"purchasable":true},
              {"unitDefinitionId":"{{stripUnitId}}","unitsPerReferenceUnit":"3","priceText":null,"priceKind":"Derived","baseUnitDefinitionId":"{{boxUnitId}}","sellable":true,"purchasable":true},
              {"unitDefinitionId":"{{tabletUnitId}}","unitsPerReferenceUnit":"30","priceText":null,"priceKind":"Derived","baseUnitDefinitionId":"{{boxUnitId}}","sellable":true,"purchasable":true}]}
            """;
        var quick = await client.PostAsync("/api/products/quick",
            new StringContent(quickJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, quick.StatusCode);
        var product = await quick.Content.ReadFromJsonAsync<JsonElement>();
        var productId = product.GetProperty("id").GetGuid();
        Assert.Equal(productId, product.GetProperty("productId").GetGuid());
        Assert.Equal("100", product.GetProperty("publicPrice").GetString());
        Assert.True(product.GetProperty("isExpiryTracked").GetBoolean());
        Assert.Equal("Manual", product.GetProperty("units")[0].GetProperty("priceKind").GetString());
        Assert.Equal("علبة اختبارية", product.GetProperty("units")[0].GetProperty("unitNameAr").GetString());
        var strip = product.GetProperty("units")[1];
        Assert.Equal("Derived", strip.GetProperty("priceKind").GetString());
        Assert.Equal("100", strip.GetProperty("exactPriceNumerator").GetString());
        Assert.Equal("3", strip.GetProperty("exactPriceDenominator").GetString());

        var duplicateBarcode = await client.PostAsJsonAsync("/api/products/quick", new
        {
            nameAr = "صنف مكرر", barcode = "622100000001", isExpiryTracked = false, publicPrice = "10",
            units = new[] { new { unitDefinitionId = boxUnitId, unitsPerReferenceUnit = "1", priceText = "10", priceKind = "Manual" } }
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateBarcode.StatusCode);

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "OWN-STORE", nameAr = "مخزن مالك اختباري" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(
            $"/api/inventory/stores/{storeId}/activate",
            new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل" })).StatusCode);

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new { code = "OWN-SUP", nameAr = "مخزن أدوية اختباري", maxPayableLimit = "1000" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplier = await supplierResponse.Content.ReadFromJsonAsync<JsonElement>();
        var supplierId = supplier.GetProperty("id").GetGuid();
        Assert.Equal("1000", supplier.GetProperty("maxPayableLimit").GetString());

        var lookup = await client.GetFromJsonAsync<JsonElement>(
            $"/api/purchases/supplier-product-lookup?supplierId={supplierId}&search=622100000001");
        var item = Assert.Single(lookup.GetProperty("items").EnumerateArray());
        Assert.Equal(100m, item.GetProperty("lastPublicPrice").GetDecimal());
        Assert.Equal("0", lookup.GetProperty("supplierBalance").GetString());
        Assert.Equal(productId, item.GetProperty("catalogProductId").GetGuid());
        Assert.Equal("100", item.GetProperty("publicPrice").GetString());
        Assert.Equal(boxUnitId, item.GetProperty("unitDefinitionId").GetGuid());

        object Line(string? expiry) => new
        {
            catalogProductId = productId,
            unitDefinitionId = boxUnitId,
            quantityText = "10",
            bonusQuantityText = "2",
            publicPrice = "100",
            discountPercent = "20",
            expiryDate = expiry
        };

        var hold = await client.PostAsJsonAsync("/api/purchases/hold", new
        {
            supplierId, storeLocationId = storeId, supplierInvoiceNumber = "SUP-INV-1",
            paymentMode = "آجل", paidAmount = "0", lines = new[] { Line(null) }
        });
        Assert.Equal(HttpStatusCode.OK, hold.StatusCode);
        var held = await hold.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Held", held.GetProperty("status").GetString());
        Assert.Equal(800m, held.GetProperty("grandTotal").GetDecimal());
        var heldId = held.GetProperty("id").GetGuid();
        var heldLineId = held.GetProperty("lines")[0].GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.StockMovements.CountAsync());
            Assert.Equal(0, await db.SupplierPayables.CountAsync());
        }

        var saveMissingExpiry = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            id = heldId, supplierId, storeLocationId = storeId, paymentMode = "Credit", paidAmount = "0",
            lines = new[] { new { id = heldLineId, catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "10", bonusQuantityText = "2", publicPrice = "100", discountPercent = "20", expiryDate = (string?)null } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, saveMissingExpiry.StatusCode);
        Assert.Contains("تاريخ الصلاحية", await saveMissingExpiry.Content.ReadAsStringAsync());

        var save = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            id = heldId, supplierId, storeLocationId = storeId, paymentMode = "Credit", paidAmount = "0",
            lines = new[] { new { id = heldLineId, catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "10", bonusQuantityText = "2", publicPrice = "100", discountPercent = "20", expiryDate = "2028-05-01" } }
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await save.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Posted", saved.GetProperty("status").GetString());
        Assert.Equal(800m, saved.GetProperty("grandTotal").GetDecimal());
        Assert.Equal("0", saved.GetProperty("supplierBalanceBefore").GetString());
        Assert.Equal("800", saved.GetProperty("supplierBalanceAfter").GetString());
        Assert.Equal("0", saved.GetProperty("paidAmount").GetString());
        Assert.Equal("مخزن أدوية اختباري", saved.GetProperty("supplierNameAr").GetString());
        Assert.Equal("100", saved.GetProperty("lines")[0].GetProperty("publicPrice").GetString());
        Assert.Equal("20", saved.GetProperty("lines")[0].GetProperty("discountPercent").GetString());
        Assert.True(saved.GetProperty("lines")[0].GetProperty("isExpiryTracked").GetBoolean());
        Assert.Equal("ديكانست اختباري", saved.GetProperty("lines")[0].GetProperty("productNameAr").GetString());
        Assert.Equal(1200m, saved.GetProperty("saleValueTotal").GetDecimal());
        var purchaseId = saved.GetProperty("id").GetGuid();
        var purchaseLineId = saved.GetProperty("lines")[0].GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var balance = await db.StockBalances.SingleAsync();
            Assert.Equal(12m, balance.Quantity);
            var association = await db.SupplierProductAssociations.SingleAsync(x => x.SupplierId == supplierId);
            Assert.Equal(100m, association.LastPublicPrice);
            Assert.Equal(20m, association.LastDiscountPercent);
        }

        var lookupAfter = await client.GetFromJsonAsync<JsonElement>(
            $"/api/purchases/supplier-product-lookup?supplierId={supplierId}&search=ديكانست");
        Assert.Equal("20", lookupAfter.GetProperty("items")[0].GetProperty("lastDiscountPercent").GetString());
        Assert.Equal("800", lookupAfter.GetProperty("supplierBalance").GetString());

        // Limit: another 800 credit would reach 1600 > 1000.
        var overLimit = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            supplierId, storeLocationId = storeId, paymentMode = "Credit", lines = new[] { Line("2028-05-01") }
        });
        Assert.Equal(HttpStatusCode.Conflict, overLimit.StatusCode);
        Assert.Contains("1600", await overLimit.Content.ReadAsStringAsync());

        var holdSecond = await client.PostAsJsonAsync("/api/purchases/hold", new
        {
            supplierId, storeLocationId = storeId, paymentMode = "Credit", lines = new[] { Line("2028-05-01") }
        });
        var heldSecond = await holdSecond.Content.ReadFromJsonAsync<JsonElement>();
        var heldSecondId = heldSecond.GetProperty("id").GetGuid();
        var heldSecondLineId = heldSecond.GetProperty("lines")[0].GetProperty("id").GetGuid();

        var supplierDetail = await client.GetFromJsonAsync<JsonElement>($"/api/suppliers/{supplierId}");
        var raiseLimit = await client.PutAsJsonAsync($"/api/suppliers/{supplierId}", new
        {
            code = "OWN-SUP", nameAr = "مخزن أدوية اختباري", lifecycle = "Active",
            maxPayableLimit = "2000", concurrencyToken = supplierDetail.GetProperty("concurrencyToken").GetUInt32()
        });
        Assert.Equal(HttpStatusCode.OK, raiseLimit.StatusCode);

        var saveSecond = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            id = heldSecondId, supplierId, storeLocationId = storeId, paymentMode = "Credit",
            lines = new[] { new { id = heldSecondLineId, catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "10", bonusQuantityText = "2", expiryDate = "2028-05-01" } }
        });
        Assert.Equal(HttpStatusCode.OK, saveSecond.StatusCode);
        var savedSecond = await saveSecond.Content.ReadFromJsonAsync<JsonElement>();
        // Memory supplied public price + discount when omitted.
        Assert.Equal(800m, savedSecond.GetProperty("grandTotal").GetDecimal());
        Assert.Equal("1600", savedSecond.GetProperty("supplierBalanceAfter").GetString());

        // Posted edit: 10 -> 9 paid boxes (bonus stays 2): grand 800 -> 720.
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{purchaseId}");
        var edit = await client.PutAsJsonAsync($"/api/purchases/{purchaseId}/posted", new
        {
            supplierId, storeLocationId = storeId, paymentMode = "Credit", paidAmount = "0",
            concurrencyToken = detail.GetProperty("concurrencyToken").GetUInt32(),
            reason = "تصحيح كمية",
            lines = new[] { new { id = purchaseLineId, catalogProductId = productId, unitDefinitionId = boxUnitId, quantityText = "9", bonusQuantityText = "2", publicPrice = "100", discountPercent = "20", expiryDate = "2028-05-01" } }
        });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var edited = await edit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(720m, edited.GetProperty("grandTotal").GetDecimal());
        Assert.Equal("1520", edited.GetProperty("supplierBalanceAfter").GetString());

        // Bonus-aware return credit: 720 spread over 11 received units.
        var receipts = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{purchaseId}/receipts?page=1&pageSize=10");
        var receiptLine = receipts.GetProperty("items").EnumerateArray()
            .SelectMany(x => x.GetProperty("lines").EnumerateArray())
            .First(x => x.GetProperty("purchaseLineId").GetGuid() == purchaseLineId
                        && x.GetProperty("quantityText").GetString() == "10");
        var returnResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new
        {
            idempotencyKey = "owner-return-1", reason = "مرتجع اختباري",
            lines = new[]
            {
                new
                {
                    originalPurchaseLineId = purchaseLineId,
                    originalReceiptLineId = receiptLine.GetProperty("id").GetGuid(),
                    stockIdentityId = receiptLine.GetProperty("stockIdentityId").GetGuid(),
                    unitDefinitionId = boxUnitId, quantityText = "1"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        var supplierAfter = await client.GetFromJsonAsync<JsonElement>($"/api/suppliers/{supplierId}");
        Assert.Equal(1520m - 65.4545m, supplierAfter.GetProperty("outstandingBalance").GetDecimal());
        Assert.Equal("1454.5455", supplierAfter.GetProperty("payableBalance").GetString());

        // Price contract: Manual smaller unit, then Derived restores exact price.
        var manualPrice = await client.PostAsJsonAsync($"/api/products/{productId}/prices",
            new { unitDefinitionId = stripUnitId, priceText = "40", priceKind = "Manual", baseUnitDefinitionId = (Guid?)null });
        Assert.Equal(HttpStatusCode.OK, manualPrice.StatusCode);
        var manualBody = await manualPrice.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Manual", manualBody.GetProperty("priceKind").GetString());
        Assert.True(manualBody.GetProperty("isManualFixedDifferentFromDerived").GetBoolean());
        var derivedPrice = await client.PostAsJsonAsync($"/api/products/{productId}/prices",
            new { unitDefinitionId = stripUnitId, priceText = "33.3333", priceKind = "Derived", baseUnitDefinitionId = boxUnitId });
        Assert.Equal(HttpStatusCode.OK, derivedPrice.StatusCode);
        Assert.Equal("Derived", (await derivedPrice.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("priceKind").GetString());
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE cash_balance_reconciliations, financial_opening_balances, supplier_payable_adjustments, supplier_payment_allocations, supplier_payables, account_movements, purchase_return_lines, purchase_return_documents, goods_receipt_lines, goods_receipts, purchase_lines, purchase_documents, supplier_product_associations, suppliers, stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_sale_prices, product_identifiers, product_packaging_levels, product_packaging_definitions, unit_definitions, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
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
