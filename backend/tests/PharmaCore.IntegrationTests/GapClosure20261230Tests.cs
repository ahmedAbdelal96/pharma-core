using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Reports.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>
/// Gap closure 2026-12-30: statement pagination/printing completeness,
/// legacy unitCost exact-text precision, all-or-nothing purchase return and
/// posted-purchase edit, and the Arabic PDF font guard. Runs only against a
/// verified disposable pharmacore_test_* database.
/// </summary>
public sealed class GapClosure20261230Tests
{
    private sealed record Seed(Guid UnitId, Guid ProductId, Guid StoreId, Guid SupplierId, Guid DrawerId);

    [Fact]
    public async Task Supplier_statement_pages_searches_and_account_print_includes_every_row()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var seed = await SeedAsync(client);

        for (var i = 1; i <= 30; i++)
        {
            var save = await client.PostAsJsonAsync("/api/purchases/save", new
            {
                supplierId = seed.SupplierId,
                storeLocationId = seed.StoreId,
                supplierInvoiceNumber = $"GAP-INV-{i}",
                paymentMode = "Credit",
                paidAmount = "0",
                idempotencyKey = $"gap-statement-{i}",
                lines = new[]
                {
                    new
                    {
                        catalogProductId = seed.ProductId, unitDefinitionId = seed.UnitId,
                        quantityText = "1", bonusQuantityText = "0",
                        publicPrice = "10", discountPercent = "0"
                    }
                }
            });
            Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        }

        var page1 = await client.GetFromJsonAsync<JsonElement>(
            $"/api/cash-financial/suppliers/{seed.SupplierId}/statement?page=1&pageSize=25");
        Assert.Equal(30, page1.GetProperty("totalItemCount").GetInt32());
        Assert.Equal(25, page1.GetProperty("items").GetArrayLength());
        // Totals cover all 30 payables, not just the visible page.
        Assert.Equal("300", page1.GetProperty("totalDueText").GetString());
        Assert.Equal("300", page1.GetProperty("balanceText").GetString());

        var page2 = await client.GetFromJsonAsync<JsonElement>(
            $"/api/cash-financial/suppliers/{seed.SupplierId}/statement?page=2&pageSize=25");
        Assert.Equal(30, page2.GetProperty("totalItemCount").GetInt32());
        Assert.Equal(5, page2.GetProperty("items").GetArrayLength());

        // Search by the supplier invoice number the employee knows.
        var searched = await client.GetFromJsonAsync<JsonElement>(
            $"/api/cash-financial/suppliers/{seed.SupplierId}/statement?search=GAP-INV-7");
        Assert.Equal(1, searched.GetProperty("totalItemCount").GetInt32());
        Assert.Equal("GAP-INV-7", searched.GetProperty("items")[0].GetProperty("invoiceNumber").GetString());
        Assert.Equal("300", searched.GetProperty("totalDueText").GetString());

        // Account picker search reaches accounts by name.
        var safe = await client.PostAsJsonAsync("/api/cash-financial/accounts",
            new { storeLocationId = seed.StoreId, type = "Safe", name = "خزنة بحث مميز", isDefault = false });
        Assert.True(safe.IsSuccessStatusCode, await safe.Content.ReadAsStringAsync());
        var accounts = await client.GetFromJsonAsync<JsonElement>(
            "/api/cash-financial/accounts?page=1&pageSize=100&search=" + Uri.EscapeDataString("مميز"));
        Assert.Equal(1, accounts.GetProperty("totalCount").GetInt32());
        Assert.Equal("خزنة بحث مميز", accounts.GetProperty("items")[0].GetProperty("name").GetString());

        // Print includes every filtered movement, not the 15-row display page.
        for (var i = 1; i <= 20; i++)
        {
            var deposit = await client.PostAsJsonAsync("/api/cash-financial/movements", new
            {
                accountId = seed.DrawerId, operation = "Deposit", amountText = "1",
                reason = "إيداع اختبار طباعة", idempotencyKey = $"gap-deposit-{i}"
            });
            Assert.Equal(HttpStatusCode.OK, deposit.StatusCode);
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var display = await client.GetFromJsonAsync<JsonElement>(
            $"/api/cash-financial/accounts/{seed.DrawerId}/statement?from=2026-01-01&to={today:yyyy-MM-dd}&page=1&pageSize=15");
        Assert.Equal(20, display.GetProperty("totalCount").GetInt32());
        Assert.Equal(15, display.GetProperty("items").GetArrayLength());
        var print = await client.GetFromJsonAsync<JsonElement>(
            $"/api/cash-financial/accounts/{seed.DrawerId}/statement/print?from=2026-01-01&to={today:yyyy-MM-dd}&page=1&pageSize=15");
        Assert.Equal(20, print.GetProperty("totalCount").GetInt32());
        Assert.Equal(20, print.GetProperty("items").GetArrayLength());
        Assert.Equal("20", print.GetProperty("closingBalanceText").GetString());
    }

    [Fact]
    public async Task Purchase_return_and_posted_edit_roll_back_fully_on_failure()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var seed = await SeedAsync(client);

        var save = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            supplierId = seed.SupplierId, storeLocationId = seed.StoreId,
            paymentMode = "Credit", paidAmount = "0", idempotencyKey = "gap-atomic-save",
            lines = new[]
            {
                new
                {
                    catalogProductId = seed.ProductId, unitDefinitionId = seed.UnitId,
                    quantityText = "10", bonusQuantityText = "0",
                    publicPrice = "100", discountPercent = "20"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await save.Content.ReadFromJsonAsync<JsonElement>();
        var purchaseId = saved.GetProperty("id").GetGuid();
        var purchaseLineId = saved.GetProperty("lines")[0].GetProperty("id").GetGuid();

        var receipts = await client.GetFromJsonAsync<JsonElement>(
            $"/api/purchases/{purchaseId}/receipts?page=1&pageSize=10");
        var receiptLine = receipts.GetProperty("items").EnumerateArray()
            .SelectMany(x => x.GetProperty("lines").EnumerateArray())
            .First(x => x.GetProperty("purchaseLineId").GetGuid() == purchaseLineId);

        object ReturnPayload() => new
        {
            idempotencyKey = "gap-return-1", reason = "مرتجع اختبار ذرية",
            lines = new[]
            {
                new
                {
                    originalPurchaseLineId = purchaseLineId,
                    originalReceiptLineId = receiptLine.GetProperty("id").GetGuid(),
                    stockIdentityId = receiptLine.GetProperty("stockIdentityId").GetGuid(),
                    unitDefinitionId = seed.UnitId, quantityText = "2"
                }
            }
        };

        // Fail at the supplier-credit payable write, after the return
        // document and stock movement were flushed inside the transaction.
        await InstallFailTriggerAsync(factory, "supplier_payables", "UPDATE");
        try
        {
            var failed = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", ReturnPayload());
            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        }
        finally
        {
            await DropFailTriggerAsync(factory, "supplier_payables");
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.PurchaseReturnDocuments.CountAsync());
            Assert.Equal(0, await db.PurchaseReturnLines.CountAsync());
            Assert.Equal(10m, await db.StockBalances.SumAsync(x => x.Quantity));
            Assert.Equal(800m, await db.SupplierPayables.SumAsync(x => x.OutstandingAmount));
        }

        // Same idempotency key retries cleanly and posts exactly once.
        var returned = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", ReturnPayload());
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        var repeat = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", ReturnPayload());
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await db.PurchaseReturnDocuments.CountAsync());
            Assert.Equal(8m, await db.StockBalances.SumAsync(x => x.Quantity));
            Assert.Equal(640m, await db.SupplierPayables.SumAsync(x => x.OutstandingAmount));
        }

        // Posted edit: fail at the supplier-memory write after stock/payable
        // adjustments; document, stock and payable must stay untouched.
        // A second purchase is used because editing an invoice that already
        // has a posted return is a business conflict by design.
        var editSave = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            supplierId = seed.SupplierId, storeLocationId = seed.StoreId,
            paymentMode = "Credit", paidAmount = "0", idempotencyKey = "gap-atomic-edit-save",
            lines = new[]
            {
                new
                {
                    catalogProductId = seed.ProductId, unitDefinitionId = seed.UnitId,
                    quantityText = "10", bonusQuantityText = "0",
                    publicPrice = "100", discountPercent = "20"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, editSave.StatusCode);
        var editSaved = await editSave.Content.ReadFromJsonAsync<JsonElement>();
        var editPurchaseId = editSaved.GetProperty("id").GetGuid();
        var editLineId = editSaved.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{editPurchaseId}");
        object EditPayload(uint token) => new
        {
            supplierId = seed.SupplierId, storeLocationId = seed.StoreId,
            paymentMode = "Credit", paidAmount = "0", concurrencyToken = token,
            reason = "تصحيح اختبار ذرية",
            lines = new[]
            {
                new
                {
                    id = editLineId, catalogProductId = seed.ProductId, unitDefinitionId = seed.UnitId,
                    quantityText = "9", bonusQuantityText = "0",
                    publicPrice = "110", discountPercent = "20"
                }
            }
        };
        await InstallFailTriggerAsync(factory, "supplier_product_associations", "UPDATE");
        try
        {
            var failedEdit = await client.PutAsJsonAsync(
                $"/api/purchases/{editPurchaseId}/posted",
                EditPayload(detail.GetProperty("concurrencyToken").GetUInt32()));
            Assert.Equal(HttpStatusCode.InternalServerError, failedEdit.StatusCode);
        }
        finally
        {
            await DropFailTriggerAsync(factory, "supplier_product_associations");
        }

        var afterFailure = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{editPurchaseId}");
        Assert.Equal(800m, afterFailure.GetProperty("grandTotal").GetDecimal());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(18m, await db.StockBalances.SumAsync(x => x.Quantity));
            Assert.Equal(1440m, await db.SupplierPayables.SumAsync(x => x.OutstandingAmount));
            var association = await db.SupplierProductAssociations.SingleAsync(x => x.SupplierId == seed.SupplierId);
            Assert.Equal(20m, association.LastDiscountPercent);
        }

        var edit = await client.PutAsJsonAsync(
            $"/api/purchases/{editPurchaseId}/posted",
            EditPayload(afterFailure.GetProperty("concurrencyToken").GetUInt32()));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var edited = await edit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(792m, edited.GetProperty("grandTotal").GetDecimal());
    }

    [Fact]
    public async Task Legacy_draft_unit_cost_is_exact_text_and_rejects_extra_precision()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var seed = await SeedAsync(client);

        object DraftPayload(string unitCost, string key) => new
        {
            supplierId = seed.SupplierId, storeLocationId = seed.StoreId,
            invoiceNumber = key, invoiceDate = "2026-12-30",
            idempotencyKey = key,
            lines = new[]
            {
                new
                {
                    catalogProductId = seed.ProductId, unitDefinitionId = seed.UnitId,
                    quantityText = "3", unitCost
                }
            }
        };

        var created = await client.PostAsJsonAsync("/api/purchases", DraftPayload("10.123456", "gap-legacy-1"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var line = draft.GetProperty("lines")[0];
        Assert.Equal("10.123456", line.GetProperty("unitCostText").GetString());
        Assert.Equal(10.123456m, line.GetProperty("unitCost").GetDecimal());

        // Seven decimal places would be silently rounded by numeric(20,6):
        // rejected with a clear validation error instead.
        var tooPrecise = await client.PostAsJsonAsync("/api/purchases", DraftPayload("10.1234567", "gap-legacy-2"));
        Assert.Equal(HttpStatusCode.BadRequest, tooPrecise.StatusCode);
        Assert.Contains("6", await tooPrecise.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Pdf_builder_rejects_missing_configured_arabic_font()
    {
        var previous = Environment.GetEnvironmentVariable("PHARMACORE_PDF_FONT_PATH");
        try
        {
            Environment.SetEnvironmentVariable("PHARMACORE_PDF_FONT_PATH", "/nonexistent/arabic-font.ttf");
            var error = Assert.Throws<ApplicationBlockedException>(() =>
                ExpiryReportPdfBuilder.Build("تقرير", "فلتر", "ملخص", ["الصنف"], [["صنف"]]));
            Assert.Contains("PHARMACORE_PDF_FONT_PATH", error.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PHARMACORE_PDF_FONT_PATH", previous);
        }
    }

    private static async Task<Seed> SeedAsync(HttpClient client)
    {
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "علبة إغلاق فجوات" });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var quickJson = $$"""
            {"nameAr":"صنف إغلاق فجوات","barcode":"622100000888","isExpiryTracked":false,"publicPrice":"100","units":[
              {"unitDefinitionId":"{{unitId}}","unitsPerReferenceUnit":"1","priceText":"100","priceKind":"Manual","baseUnitDefinitionId":null,"sellable":true,"purchasable":true}]}
            """;
        var quick = await client.PostAsync("/api/products/quick",
            new StringContent(quickJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, quick.StatusCode);
        var productId = (await quick.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores",
            new { code = "GAP-STORE", nameAr = "مخزن إغلاق فجوات" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(
            $"/api/inventory/stores/{storeId}/activate",
            new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل" })).StatusCode);

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new { code = "GAP-SUP", nameAr = "مورد إغلاق فجوات" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var drawerResponse = await client.PostAsJsonAsync("/api/cash-financial/accounts",
            new { storeLocationId = storeId, type = "CashDrawer", name = "درج إغلاق فجوات", isDefault = true });
        Assert.True(drawerResponse.IsSuccessStatusCode, await drawerResponse.Content.ReadAsStringAsync());
        var drawerId = (await drawerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        return new Seed(unitId, productId, storeId, supplierId, drawerId);
    }

    private static async Task InstallFailTriggerAsync(PharmaCoreWebApplicationFactory factory, string table, string operation)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE OR REPLACE FUNCTION gap_closure_fail() RETURNS trigger AS $$ " +
            "BEGIN RAISE EXCEPTION 'injected gap-closure failure'; END; $$ LANGUAGE plpgsql");
        // Literal SQL only (fixed test tables/operations, no interpolation).
        var sql = (table, operation) switch
        {
            ("supplier_payables", "UPDATE") =>
                "DROP TRIGGER IF EXISTS gap_closure_fail_trigger ON supplier_payables;" +
                "CREATE TRIGGER gap_closure_fail_trigger BEFORE UPDATE ON supplier_payables " +
                "FOR EACH ROW EXECUTE FUNCTION gap_closure_fail()",
            ("supplier_product_associations", "UPDATE") =>
                "DROP TRIGGER IF EXISTS gap_closure_fail_trigger ON supplier_product_associations;" +
                "CREATE TRIGGER gap_closure_fail_trigger BEFORE UPDATE ON supplier_product_associations " +
                "FOR EACH ROW EXECUTE FUNCTION gap_closure_fail()",
            _ => throw new ArgumentOutOfRangeException(nameof(table), table, "Fixed test trigger targets only.")
        };
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task DropFailTriggerAsync(PharmaCoreWebApplicationFactory factory, string table)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync(table switch
        {
            "supplier_payables" => "DROP TRIGGER IF EXISTS gap_closure_fail_trigger ON supplier_payables",
            "supplier_product_associations" => "DROP TRIGGER IF EXISTS gap_closure_fail_trigger ON supplier_product_associations",
            _ => throw new ArgumentOutOfRangeException(nameof(table), table, "Fixed test trigger targets only.")
        });
        await db.Database.ExecuteSqlRawAsync("DROP FUNCTION IF EXISTS gap_closure_fail()");
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE cash_balance_reconciliations, financial_opening_balances, supplier_payable_adjustments, supplier_payment_allocations, supplier_payables, account_movements, financial_accounts, purchase_return_lines, purchase_return_documents, goods_receipt_lines, goods_receipts, purchase_lines, purchase_documents, supplier_product_associations, suppliers, stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_sale_prices, product_identifiers, product_packaging_levels, product_packaging_definitions, unit_definitions, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>()
            .BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار", "Owner1234!"));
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
