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
/// Owner priorities 2026-12-30: field acceptance, owner alerts, consolidated
/// shortage orders, bulk prices/labels, documented POS alternatives, and
/// duplicate cleanup. Disposable pharmacore_test_* PostgreSQL only.
/// </summary>
public sealed class OwnerPriorities20261230Tests
{
    private sealed record Seed(Guid UnitId, Guid ProductId, Guid AlternativeId, Guid StoreId, Guid SupplierId, Guid DrawerId);

    [Fact]
    public async Task Six_owner_priorities_work_end_to_end_without_delivery_or_insurance()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var seed = await SeedAsync(client);

        // 1) Field acceptance: automated evidence is honest, manual items stay
        // pending until the owner attests with a note; decision is No-Go.
        var acceptance = await client.GetFromJsonAsync<JsonElement>("/api/platform/field-acceptance");
        Assert.Equal("NoGo", acceptance.GetProperty("decision").GetString());
        Assert.Equal(10, acceptance.GetProperty("items").GetArrayLength());
        Assert.Contains(acceptance.GetProperty("items").EnumerateArray(),
            x => x.GetProperty("code").GetString() == "backup-offsite" &&
                 x.GetProperty("status").GetString() == "Unknown");
        var attest = await client.PutAsJsonAsync("/api/platform/field-acceptance/receipt-printer",
            new { result = "Passed", note = "جربت طابعة الفواتير على جهاز الاختبار وطلعت فاتورة واضحة" });
        Assert.Equal(HttpStatusCode.OK, attest.StatusCode);
        var automatedAttest = await client.PutAsJsonAsync("/api/platform/field-acceptance/backup-offsite",
            new { result = "Passed", note = "محاولة تأكيد يدوي لبند آلي" });
        Assert.Equal(HttpStatusCode.Conflict, automatedAttest.StatusCode);

        // 2) Owner alerts: backup unknown is visible, no cost/profit fields.
        var alerts = await client.GetFromJsonAsync<JsonElement>("/api/reports/owner-alerts");
        Assert.True(alerts.GetProperty("totalCount").GetInt32() >= 1);
        Assert.Contains(alerts.GetProperty("sections").EnumerateArray(),
            x => x.GetProperty("code").GetString() == "backup");
        Assert.DoesNotContain("cost", alerts.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("profit", alerts.GetRawText(), StringComparison.OrdinalIgnoreCase);

        // 4) Bulk price preview/apply is atomic, idempotent, and queues a label.
        var previewResponse = await client.PostAsJsonAsync("/api/products/prices/bulk/preview", new
        {
            rows = new[] { new { rowNumber = 1, productId = seed.ProductId, barcode = (string?)null, newPublicPriceText = "120" } }
        });
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        var previewRow = preview.GetProperty("rows")[0];
        Assert.True(previewRow.GetProperty("isValid").GetBoolean());
        Assert.Equal(1, preview.GetProperty("changedCount").GetInt32());
        var applyPayload = new
        {
            idempotencyKey = "owner-priorities-bulk-1",
            reason = "تحديث سعر الجمهور",
            rows = new[]
            {
                new
                {
                    rowNumber = 1, productId = seed.ProductId, barcode = (string?)null,
                    newPublicPriceText = "120",
                    expectedCurrentBasePriceId = previewRow.GetProperty("currentBasePriceId").GetGuid()
                }
            }
        };
        var applied = await client.PostAsJsonAsync("/api/products/prices/bulk/apply", applyPayload);
        Assert.Equal(HttpStatusCode.OK, applied.StatusCode);
        var appliedBody = await applied.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, appliedBody.GetProperty("changedCount").GetInt32());
        Assert.Equal(1, appliedBody.GetProperty("labelQueueItemIds").GetArrayLength());
        var replay = await client.PostAsJsonAsync("/api/products/prices/bulk/apply", applyPayload);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.True((await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("wasReplay").GetBoolean());
        var labels = await client.GetFromJsonAsync<JsonElement>("/api/products/label-queue?status=Pending&page=1&pageSize=25");
        Assert.Contains(labels.GetProperty("items").EnumerateArray(),
            x => x.GetProperty("productId").GetGuid() == seed.ProductId &&
                 x.GetProperty("priceText").GetString() == "120");

        // Purchase-context label snapshot carries item code + supplier code,
        // distinct from the scannable barcode; layout rides along for printing.
        await using (var seedScope = factory.Services.CreateAsyncScope())
        {
            var seedDb = seedScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            seedDb.ProductIdentifiers.Add(new PharmaCore.Api.Modules.ProductsCatalog.Entities.ProductIdentifier
            {
                Id = Guid.NewGuid(), CatalogProductId = seed.ProductId, Kind = "ProductCode",
                RawValue = "7758", NormalizedValue = "7758", Provenance = "LEGACY",
                ReviewState = "APPROVED", CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await seedDb.SaveChangesAsync();
        }
        var purchaseLabel = await client.PostAsJsonAsync("/api/products/label-queue", new
        {
            productId = seed.ProductId, unitDefinitionId = seed.UnitId, quantity = 1,
            expiryDate = "2029-06-01", source = "Purchase", sourceReferenceId = "label-test-purchase",
            supplierId = seed.SupplierId
        });
        Assert.Equal(HttpStatusCode.OK, purchaseLabel.StatusCode);
        var purchaseLabelBody = await purchaseLabel.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("7758", purchaseLabelBody.GetProperty("itemCode").GetString());
        Assert.Equal("OWNER-SUP", purchaseLabelBody.GetProperty("supplierCode").GetString());
        Assert.Equal("622100000901", purchaseLabelBody.GetProperty("barcodeValue").GetString());
        Assert.Equal(58, purchaseLabelBody.GetProperty("layout").GetProperty("widthMm").GetInt32());

        // CSV preview resolves by barcode and reports formula-like barcodes as row errors.
        using var csv = new MultipartFormDataContent();
        csv.Add(new StringContent("barcode,publicPrice\n622100000901,130\n=SUM(A1),10\n", Encoding.UTF8, "text/csv"), "file", "prices.csv");
        var csvPreviewResponse = await client.PostAsync("/api/products/prices/bulk/preview-csv", csv);
        Assert.Equal(HttpStatusCode.OK, csvPreviewResponse.StatusCode);
        var csvPreview = await csvPreviewResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, csvPreview.GetProperty("validCount").GetInt32());
        Assert.Equal(1, csvPreview.GetProperty("errorCount").GetInt32());

        // 5) Alternatives only after documented ingredient/strength/form.
        var undocumented = await client.GetFromJsonAsync<JsonElement>(
            $"/api/sales/pos/products/{seed.ProductId}/alternatives?storeLocationId={seed.StoreId}");
        Assert.Equal("NOT_DOCUMENTED", undocumented.GetProperty("status").GetString());
        foreach (var productId in new[] { seed.ProductId, seed.AlternativeId })
        {
            var update = await client.PutAsJsonAsync($"/api/products/{productId}/alternative-data", new
            {
                dosageFormCode = "Tablet", documented = true,
                ingredients = new[] { new { ingredientName = "Paracetamol", strengthValueText = "500", strengthUnitCode = "mg" } }
            });
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        }
        var purchaseAlternative = await client.PostAsJsonAsync("/api/purchases/save", new
        {
            supplierId = seed.SupplierId, storeLocationId = seed.StoreId,
            supplierInvoiceNumber = "ALT-1", paymentMode = "Credit", paidAmount = "0",
            idempotencyKey = "owner-priorities-alt-stock",
            lines = new[]
            {
                new
                {
                    catalogProductId = seed.AlternativeId, unitDefinitionId = seed.UnitId,
                    quantityText = "3", bonusQuantityText = "0", publicPrice = "110", discountPercent = "20"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, purchaseAlternative.StatusCode);
        var alternatives = await client.GetFromJsonAsync<JsonElement>(
            $"/api/sales/pos/products/{seed.ProductId}/alternatives?storeLocationId={seed.StoreId}");
        Assert.Equal("FOUND", alternatives.GetProperty("status").GetString());
        var alternativeItem = alternatives.GetProperty("items")[0];
        Assert.Equal(seed.AlternativeId, alternativeItem.GetProperty("product").GetProperty("product").GetProperty("id").GetGuid());
        Assert.Contains("مش إثبات تكافؤ علاجي", alternatives.GetRawText());

        // 3) Consolidated shortage order: suggestion, create, partial Save,
        // replay, Hold reservation, delete-held release, final Save.
        var shortage = await client.PostAsJsonAsync("/api/inventory/shortages", new
        {
            productId = seed.ProductId, storeId = seed.StoreId, unitDefinitionId = seed.UnitId,
            requestedQuantityText = "2",
            idempotencyKey = "owner-priorities-shortage-1"
        });
        Assert.True(shortage.IsSuccessStatusCode, await shortage.Content.ReadAsStringAsync());
        var shortageId = (await shortage.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("item").GetProperty("id").GetGuid();
        var suggestions = await client.GetFromJsonAsync<JsonElement>(
            $"/api/purchase-orders/suggestions?storeId={seed.StoreId}");
        Assert.Contains(suggestions.GetProperty("items").EnumerateArray(),
            x => x.GetProperty("shortageId").ValueKind != JsonValueKind.Null &&
                 x.GetProperty("shortageId").GetGuid() == shortageId);
        var createOrder = await client.PostAsJsonAsync("/api/purchase-orders", new
        {
            idempotencyKey = "owner-priorities-order-1", forceDuplicate = false,
            groups = new[]
            {
                new
                {
                    supplierId = seed.SupplierId, storeLocationId = seed.StoreId,
                    lines = new[]
                    {
                        new
                        {
                            catalogProductId = seed.ProductId, unitDefinitionId = seed.UnitId,
                            quantityText = "2", sourceKind = "Manual", shortageId,
                            sourceUnitDefinitionId = seed.UnitId, sourceQuantityText = "2"
                        }
                    }
                }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createOrder.StatusCode);
        var order = (await createOrder.Content.ReadFromJsonAsync<JsonElement>())[0];
        var orderId = order.GetProperty("id").GetGuid();
        var orderLineId = order.GetProperty("lines")[0].GetProperty("id").GetGuid();

        object ReceivePayload(string key, string mode, string quantity) => new
        {
            idempotencyKey = key, mode, supplierInvoiceNumber = $"ORD-{key}",
            paymentMode = "Credit", paidAmountText = "0",
            lines = new[]
            {
                new
                {
                    orderLineId, quantityText = quantity, bonusQuantityText = "0",
                    publicPriceText = "120", discountPercentText = "20"
                }
            }
        };
        var receive1 = await client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/receive",
            ReceivePayload("receive-1", "Save", "1"));
        Assert.Equal(HttpStatusCode.OK, receive1.StatusCode);
        var receive1Body = await receive1.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1", receive1Body.GetProperty("order").GetProperty("lines")[0].GetProperty("remainingQuantityText").GetString());
        var receiveReplay = await client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/receive",
            ReceivePayload("receive-1", "Save", "1"));
        Assert.Equal(HttpStatusCode.OK, receiveReplay.StatusCode);
        Assert.True((await receiveReplay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("wasReplay").GetBoolean());
        var overReceive = await client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/receive",
            ReceivePayload("receive-over", "Save", "2"));
        Assert.Equal(HttpStatusCode.Conflict, overReceive.StatusCode);

        var hold = await client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/receive",
            ReceivePayload("receive-hold", "Hold", "1"));
        Assert.Equal(HttpStatusCode.OK, hold.StatusCode);
        var holdBody = await hold.Content.ReadFromJsonAsync<JsonElement>();
        var heldPurchaseId = holdBody.GetProperty("purchaseDocumentId").GetGuid();
        Assert.Equal("1", holdBody.GetProperty("order").GetProperty("lines")[0].GetProperty("reservedQuantityText").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/purchases/{heldPurchaseId}/held")).StatusCode);
        var afterRelease = await client.GetFromJsonAsync<JsonElement>($"/api/purchase-orders/{orderId}");
        Assert.Equal("1", afterRelease.GetProperty("lines")[0].GetProperty("remainingQuantityText").GetString());
        Assert.Equal("0", afterRelease.GetProperty("lines")[0].GetProperty("reservedQuantityText").GetString());
        var receiveFinal = await client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/receive",
            ReceivePayload("receive-final", "Save", "1"));
        Assert.Equal(HttpStatusCode.OK, receiveFinal.StatusCode);
        Assert.Equal("Completed", (await receiveFinal.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("order").GetProperty("status").GetString());

        // 6) Duplicate customer review/preview/merge: loser is kept inactive,
        // history/identity is preserved in the merge record, replay is safe.
        var customer1 = await CreateCustomerAsync(client, "DUP-C1", "أحمد مكرر", "01012345678");
        var customer2 = await CreateCustomerAsync(client, "DUP-C2", "احمد مكرر", "+20 101 234 5678");
        var candidates = await client.GetFromJsonAsync<JsonElement>("/api/duplicates/candidates?entityType=Customer&limit=25");
        Assert.Contains(candidates.EnumerateArray(), x =>
            (x.GetProperty("left").GetProperty("id").GetGuid() == customer1 &&
             x.GetProperty("right").GetProperty("id").GetGuid() == customer2) ||
            (x.GetProperty("left").GetProperty("id").GetGuid() == customer2 &&
             x.GetProperty("right").GetProperty("id").GetGuid() == customer1));
        var duplicatePreview = await client.GetFromJsonAsync<JsonElement>(
            $"/api/duplicates/preview?entityType=Customer&loserId={customer2}&survivorId={customer1}");
        Assert.True(duplicatePreview.GetProperty("canMerge").GetBoolean(), duplicatePreview.GetRawText());
        var mergePayload = new
        {
            entityType = "Customer", loserId = customer2, survivorId = customer1,
            idempotencyKey = "owner-priorities-merge-1", reason = "نفس العميل اتسجل مرتين",
            previewFingerprint = duplicatePreview.GetProperty("previewFingerprint").GetString(),
            choices = duplicatePreview.GetProperty("conflicts").EnumerateArray()
                .Where(x => x.GetProperty("choiceRequired").GetBoolean())
                .ToDictionary(x => x.GetProperty("key").GetString()!, _ => "Survivor")
        };
        var merged = await client.PostAsJsonAsync("/api/duplicates/merge", mergePayload);
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        var mergedBody = await merged.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(mergedBody.GetProperty("wasReplay").GetBoolean());
        var mergeReplay = await client.PostAsJsonAsync("/api/duplicates/merge", mergePayload);
        Assert.Equal(HttpStatusCode.OK, mergeReplay.StatusCode);
        Assert.True((await mergeReplay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("wasReplay").GetBoolean());
        var loser = await client.GetFromJsonAsync<JsonElement>($"/api/customers/{customer2}");
        Assert.False(loser.GetProperty("isActive").GetBoolean());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1, await db.DuplicateMerges.CountAsync());
        Assert.True(await db.SecurityAuditLogs.AnyAsync(x => x.EventType == "DUPLICATE_MERGED"));
        Assert.True(await db.SecurityAuditLogs.AnyAsync(x => x.EventType == "FIELD_ACCEPTANCE_ATTESTED"));
        Assert.True(await db.ProductLabelPrintQueueItems.AnyAsync(x => x.CatalogProductId == seed.ProductId));
    }

    private static async Task<Guid> CreateCustomerAsync(HttpClient client, string code, string nameAr, string phone)
    {
        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            code, nameAr, phone, creditEligible = false
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Seed> SeedAsync(HttpClient client)
    {
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "علبة أولويات المالك" });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        async Task<Guid> QuickProduct(string nameAr, string barcode, string price)
        {
            var json = $$"""{"nameAr":"{{nameAr}}","barcode":"{{barcode}}","isExpiryTracked":false,"publicPrice":"{{price}}","units":[{"unitDefinitionId":"{{unitId}}","unitsPerReferenceUnit":"1","priceText":"{{price}}","priceKind":"Manual","baseUnitDefinitionId":null,"sellable":true,"purchasable":true}]}""";
            var response = await client.PostAsync("/api/products/quick",
                new StringContent(json, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        var productId = await QuickProduct("صنف أولويات المالك", "622100000901", "100");
        var alternativeId = await QuickProduct("بديل أولويات المالك", "622100000902", "110");

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores",
            new { code = "OWNER-STORE", nameAr = "مخزن أولويات المالك" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(
            $"/api/inventory/stores/{storeId}/activate",
            new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل" })).StatusCode);

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new { code = "OWNER-SUP", nameAr = "مورد أولويات المالك" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var drawerResponse = await client.PostAsJsonAsync("/api/cash-financial/accounts",
            new { storeLocationId = storeId, type = "CashDrawer", name = "درج أولويات المالك", isDefault = true });
        Assert.True(drawerResponse.IsSuccessStatusCode, await drawerResponse.Content.ReadAsStringAsync());
        var drawerId = (await drawerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        return new Seed(unitId, productId, alternativeId, storeId, supplierId, drawerId);
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE duplicate_merges, purchase_order_allocations, purchase_order_lines, purchase_orders, product_label_print_queue_items, product_price_bulk_batches, product_active_ingredients, field_acceptance_attestations, cash_balance_reconciliations, financial_opening_balances, supplier_payable_adjustments, supplier_payment_allocations, supplier_payables, account_movements, financial_accounts, purchase_return_lines, purchase_return_documents, goods_receipt_lines, goods_receipts, purchase_lines, purchase_documents, supplier_product_associations, suppliers, customers, inventory_shortage_purchase_links, inventory_shortages, product_store_minimum_stocks, stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_sale_prices, product_identifiers, product_packaging_levels, product_packaging_definitions, unit_definitions, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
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
