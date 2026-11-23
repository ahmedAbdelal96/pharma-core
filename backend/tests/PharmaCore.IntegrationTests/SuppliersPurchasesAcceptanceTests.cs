using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class SuppliersPurchasesAcceptanceTests
{
    [Fact]
    public async Task Purchase_workflow_preserves_draft_boundary_partial_receipt_idempotency_and_return_limit()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var productResponse = await client.PostAsJsonAsync("/api/products", new { nameAr = "صنف مشتريات اختباري", identifiers = new[] { new { kind = "ProductCode", rawValue = "PUR-001" } } });
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "وحدة شراء اختبارية" });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var packaging = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitId, unitsPerReferenceUnit = "1", sellable = true, purchasable = true } } });
        var packagingBody = await packaging.Content.ReadFromJsonAsync<JsonElement>();
        var approvePackaging = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{packagingBody.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = packagingBody.GetProperty("concurrencyToken").GetUInt32(), reason = "تعريف عبوة شراء اختباري" });
        Assert.Equal(HttpStatusCode.OK, approvePackaging.StatusCode);

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "PUR-STORE", nameAr = "مخزن مشتريات اختباري" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        var activateStore = await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن الاختبار" });
        Assert.Equal(HttpStatusCode.OK, activateStore.StatusCode);

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = "SUP-001", nameAr = "مورد اختباري" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/suppliers/{supplierId}/products", new { catalogProductId = productId, lastBuyPrice = 12.5m })).StatusCode);

        var purchaseResponse = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-001", invoiceDate = "2026-11-23", idempotencyKey = "purchase-001", lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "3", unitCost = 12.5m } } });
        Assert.Equal(HttpStatusCode.Created, purchaseResponse.StatusCode);
        var purchase = await purchaseResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", purchase.GetProperty("status").GetString());
        Assert.Equal(37.5m, purchase.GetProperty("grandTotal").GetDecimal());
        var purchaseId = purchase.GetProperty("id").GetGuid();
        var purchaseLineId = purchase.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var changedPurchase = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-CHANGED", invoiceDate = "2026-11-23", idempotencyKey = "purchase-001", lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "3", unitCost = 12.5m } } });
        Assert.Equal(HttpStatusCode.Conflict, changedPurchase.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchases/{purchaseId}/approve", null)).StatusCode);

        var identityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "Absent" });
        var identity = await identityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var identityId = identity.GetProperty("id").GetGuid();
        var openingResponse = await client.PostAsJsonAsync("/api/inventory/opening-balances", new { stockIdentityId = identityId, unitDefinitionId = unitId, sourceType = "ManualModern", rawQuantityText = "0", mappingVersion = "purchase-test-v1", idempotencyKey = "purchase-opening-001" });
        var opening = await openingResponse.Content.ReadFromJsonAsync<JsonElement>();
        var approveOpening = await client.PostAsJsonAsync($"/api/inventory/opening-balances/{opening.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = opening.GetProperty("concurrencyToken").GetUInt32(), reason = "اعتماد رصيد الشراء" });
        var approvedOpening = await approveOpening.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/inventory/opening-balances/{opening.GetProperty("id").GetGuid()}/activate", new { concurrencyToken = approvedOpening.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل رصيد الشراء" })).StatusCode);

        var receiptResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-001", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "2" } } });
        Assert.Equal(HttpStatusCode.OK, receiptResponse.StatusCode);
        var receipt = await receiptResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(receipt.GetProperty("status").GetString() == "Posted", receipt.ToString());
        var receiptId = receipt.GetProperty("id").GetGuid();
        var receiptLineId = receipt.GetProperty("lines")[0].GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, receipt.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());
        var repeatedReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-001", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "2" } } });
        Assert.Equal(HttpStatusCode.OK, repeatedReceipt.StatusCode);
        Assert.Equal(receiptId, (await repeatedReceipt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        var changedReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-001", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } });
        Assert.Equal(HttpStatusCode.Conflict, changedReceipt.StatusCode);

        var returnResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new { idempotencyKey = "return-001", reason = "مرتجع اختبار", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        var returnBody = await returnResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(returnBody.GetProperty("status").GetString() == "Posted", returnBody.ToString());
        var changedReturn = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new { idempotencyKey = "return-001", reason = "سبب مختلف", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } });
        Assert.Equal(HttpStatusCode.Conflict, changedReturn.StatusCode);
        var overReturn = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new { idempotencyKey = "return-002", reason = "مرتجع زائد", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "2" } } });
        Assert.Equal(HttpStatusCode.Conflict, overReturn.StatusCode);

        using var concurrentClient = CreateClient(factory);
        Assert.Equal(HttpStatusCode.OK, (await concurrentClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!New"))).StatusCode);
        var concurrentPayload1 = new { idempotencyKey = "return-concurrent-001", reason = "مرتجع متزامن 1", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } };
        var concurrentPayload2 = new { idempotencyKey = "return-concurrent-002", reason = "مرتجع متزامن 2", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } };
        var concurrentResults = await Task.WhenAll(client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", concurrentPayload1), concurrentClient.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", concurrentPayload2));
        Assert.Equal(1, concurrentResults.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, concurrentResults.Count(response => response.StatusCode == HttpStatusCode.Conflict));
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE purchase_return_lines, purchase_return_documents, goods_receipt_lines, goods_receipts, purchase_lines, purchase_documents, supplier_product_associations, suppliers, stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_identifiers, product_packaging_levels, product_packaging_definitions, unit_definitions, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار المشتريات", "Owner1234!"));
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
