using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.IntegrationTests;

public sealed class SuppliersPurchasesAcceptanceTests
{
    [Fact]
    public async Task Purchase_workflow_preserves_draft_boundary_partial_receipt_idempotency_and_return_limit()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        await using (var schemaScope = factory.Services.CreateAsyncScope())
        {
            var schemaDb = schemaScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await schemaDb.Database.OpenConnectionAsync();
            await using var command = schemaDb.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM information_schema.columns WHERE table_name IN ('suppliers', 'supplier_product_associations', 'purchase_documents', 'goods_receipts', 'purchase_return_documents') AND column_name = 'xmin'";
            Assert.Equal(0L, Convert.ToInt64(await command.ExecuteScalarAsync()));
            await schemaDb.Database.CloseConnectionAsync();
        }

        var productResponse = await client.PostAsJsonAsync("/api/products", new { isExpiryTracked = false, nameAr = "صنف مشتريات اختباري", identifiers = new[] { new { kind = "ProductCode", rawValue = "PUR-001" } } });
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var unitResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "وحدة شراء اختبارية" });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unitId = (await unitResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var tabletResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "قرص شراء اختباري" });
        var tabletUnitId = (await tabletResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
          var stripResponse = await client.PostAsJsonAsync("/api/products/units", new { nameAr = "شريط شراء اختباري" });
          var stripUnitId = (await stripResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
          var packaging = await client.PostAsJsonAsync($"/api/products/{productId}/packaging", new { levels = new[] { new { levelOrder = 1, unitDefinitionId = unitId, unitsPerReferenceUnit = "1", sellable = true, purchasable = true }, new { levelOrder = 2, unitDefinitionId = stripUnitId, unitsPerReferenceUnit = "3", sellable = true, purchasable = false }, new { levelOrder = 3, unitDefinitionId = tabletUnitId, unitsPerReferenceUnit = "30", sellable = true, purchasable = false } } });
        var packagingBody = await packaging.Content.ReadFromJsonAsync<JsonElement>();
        var approvePackaging = await client.PostAsJsonAsync($"/api/products/{productId}/packaging/{packagingBody.GetProperty("id").GetGuid()}/approve", new { concurrencyToken = packagingBody.GetProperty("concurrencyToken").GetUInt32(), reason = "تعريف عبوة شراء اختباري" });
        Assert.Equal(HttpStatusCode.OK, approvePackaging.StatusCode);

        var storeResponse = await client.PostAsJsonAsync("/api/inventory/stores", new { code = "PUR-STORE", nameAr = "مخزن مشتريات اختباري" });
        var store = await storeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var storeId = store.GetProperty("id").GetGuid();
        var activateStore = await client.PostAsJsonAsync($"/api/inventory/stores/{storeId}/activate", new { concurrencyToken = store.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل مخزن الاختبار" });
        Assert.Equal(HttpStatusCode.OK, activateStore.StatusCode);
        var drawerResponse = await client.PostAsJsonAsync("/api/cash-financial/accounts", new CreateFinancialAccountRequest { StoreLocationId = storeId, Type = PharmaCore.Api.Modules.CashFinancial.Entities.FinancialAccountType.CashDrawer, Name = "درج مشتريات اختباري" });
        Assert.Equal(HttpStatusCode.OK, drawerResponse.StatusCode);
        var drawerId = (await drawerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = "SUP-001", nameAr = "مورد اختباري" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var modernSupplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/suppliers/{modernSupplierId}/products", new { catalogProductId = productId, lastBuyPrice = 12.5m })).StatusCode);
        var supplierDetail = await client.GetFromJsonAsync<JsonElement>($"/api/suppliers/{modernSupplierId}");
        Assert.Equal(1, supplierDetail.GetProperty("associationCount").GetInt32());
        var associationPage = await client.GetFromJsonAsync<JsonElement>($"/api/suppliers/{modernSupplierId}/products?page=1&pageSize=10");
        Assert.Equal(1, associationPage.GetProperty("totalCount").GetInt32());

        Guid supplierId;
        await using (var importScope = factory.Services.CreateAsyncScope())
        {
            var supplierImporter = importScope.ServiceProvider.GetRequiredService<ILegacySupplierImporter>();
            var importedSupplierResult = await supplierImporter.ImportAsync(
                [new LegacySupplierImportRow("purchase-workflow-fixture", "55", "verified-source-fingerprint", "LEG-55", "مورد مستورد اختباري", "Imported Test Supplier", null, null, null, null, "1", "0")],
                [], true);
            Assert.Equal(1, importedSupplierResult.SuppliersImported);
            var db = importScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var importedSupplier = await db.Suppliers.SingleAsync(x => x.LegacySourceSystem == "purchase-workflow-fixture" && x.LegacySourceId == "55");
            Assert.Equal(SupplierLifecycle.Active, importedSupplier.Lifecycle);
            supplierId = importedSupplier.Id;
        }

        var purchaseResponse = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-001", invoiceDate = "2026-11-23", idempotencyKey = "purchase-001", discountTotal = 1.5m, chargesTotal = 3m, lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "3", bonusQuantityText = "1", unitCost = 12.5m }, new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "1", bonusQuantityText = "0", unitCost = 12.5m } } });
        Assert.Equal(HttpStatusCode.Created, purchaseResponse.StatusCode);
        var purchase = await purchaseResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", purchase.GetProperty("status").GetString());
        Assert.Equal(51.5m, purchase.GetProperty("grandTotal").GetDecimal());
        var purchaseId = purchase.GetProperty("id").GetGuid();
        var purchaseLineId = purchase.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var secondPurchaseLineId = purchase.GetProperty("lines")[1].GetProperty("id").GetGuid();
          var shortageResponse = await client.PostAsJsonAsync("/api/inventory/shortages", new { productId, storeId, unitDefinitionId = tabletUnitId, requestedQuantityText = "165", preferredSupplierId = modernSupplierId, idempotencyKey = "purchase-workflow-shortage-1" });
        Assert.Equal(HttpStatusCode.Created, shortageResponse.StatusCode);
        var shortage = await shortageResponse.Content.ReadFromJsonAsync<JsonElement>();
        var shortageId = shortage.GetProperty("item").GetProperty("id").GetGuid();
        var linkBody = new[] { new { shortageId, purchaseDocumentId = purchaseId, purchaseLineId, quantityText = "3" } };
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/inventory/shortages/purchase-draft-links", linkBody)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/inventory/shortages/purchase-draft-links", linkBody)).StatusCode);
        var shortageList = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/shortages?storeId={storeId}&page=1&pageSize=25");
        var linkedShortage = Assert.Single(shortageList.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == shortageId);
        Assert.Equal(purchaseId, linkedShortage.GetProperty("purchaseDocumentId").GetGuid());
          Assert.Equal("165", linkedShortage.GetProperty("requestedQuantityText").GetString());
        await using (var draftEffectScope = factory.Services.CreateAsyncScope())
        {
            var draftEffectDb = draftEffectScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await draftEffectDb.StockMovements.CountAsync());
            Assert.Equal(0, await draftEffectDb.AccountMovements.CountAsync());
            var quantityLink = await draftEffectDb.InventoryShortagePurchaseLinks.SingleAsync(link => link.ShortageId == shortageId);
            Assert.Equal("90", quantityLink.PreparedQuantityNumerator);
            Assert.Equal("1", quantityLink.PreparedQuantityDenominator);
        }
        var purchaseToken = purchase.GetProperty("concurrencyToken").GetUInt32();
        Assert.True(purchaseToken > 0);
        var purchaseDetail = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{purchaseId}");
        Assert.False(string.IsNullOrWhiteSpace(purchaseDetail.GetProperty("lines")[0].GetProperty("packagingSnapshotJson").GetString()));
        await using (var tokenScope = factory.Services.CreateAsyncScope())
        {
            var tokenDb = tokenScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var databaseToken = await tokenDb.PurchaseDocuments.AsNoTracking().Where(item => item.Id == purchaseId).Select(item => EF.Property<uint>(item, "xmin")).SingleAsync();
            Assert.Equal(purchaseToken, databaseToken);
        }
        var editedPurchase = await client.PutAsJsonAsync($"/api/purchases/{purchaseId}", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-001-EDITED", invoiceDate = "2026-11-23", idempotencyKey = "purchase-001", concurrencyToken = purchaseToken, discountTotal = 1.5m, chargesTotal = 3m, lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "3", bonusQuantityText = "1", unitCost = 12.5m }, new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "1", bonusQuantityText = "0", unitCost = 12.5m } } });
        Assert.Equal(HttpStatusCode.OK, editedPurchase.StatusCode);
        var editedPurchaseBody = await editedPurchase.Content.ReadFromJsonAsync<JsonElement>();
        purchaseLineId = editedPurchaseBody.GetProperty("lines")[0].GetProperty("id").GetGuid();
        secondPurchaseLineId = editedPurchaseBody.GetProperty("lines")[1].GetProperty("id").GetGuid();
        var staleEdit = await client.PutAsJsonAsync($"/api/purchases/{purchaseId}", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-001-STALE", invoiceDate = "2026-11-23", idempotencyKey = "purchase-001", concurrencyToken = purchaseToken, lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "3", unitCost = 12.5m } } });
        Assert.Equal(HttpStatusCode.Conflict, staleEdit.StatusCode);
        var cancelDraft = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-CANCEL", invoiceDate = "2026-11-23", idempotencyKey = "purchase-cancel-001", lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "1", unitCost = 12.5m } } });
        var cancelDraftBody = await cancelDraft.Content.ReadFromJsonAsync<JsonElement>();
        var cancelResult = await client.PostAsJsonAsync($"/api/purchases/{cancelDraftBody.GetProperty("id").GetGuid()}/cancel", new { concurrencyToken = cancelDraftBody.GetProperty("concurrencyToken").GetUInt32(), reason = "مسودة اختبار الإلغاء" });
        Assert.Equal(HttpStatusCode.OK, cancelResult.StatusCode);
        Assert.Equal("Cancelled", (await cancelResult.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var changedPurchase = await client.PostAsJsonAsync("/api/purchases", new { supplierId, storeLocationId = storeId, invoiceNumber = "INV-PUR-CHANGED", invoiceDate = "2026-11-23", idempotencyKey = "purchase-001", lines = new[] { new { catalogProductId = productId, unitDefinitionId = unitId, quantityText = "3", unitCost = 12.5m } } });
        Assert.Equal(HttpStatusCode.Conflict, changedPurchase.StatusCode);
        var submitResponse = await client.PostAsync($"/api/purchases/{purchaseId}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);
        var reviewPurchase = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{purchaseId}");
        Assert.Equal("Review", reviewPurchase.GetProperty("status").GetString());

        var approveResponse = await client.PostAsync($"/api/purchases/{purchaseId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);

        // Test scoped Purchases-to-Inventory stock identity creation
        var scopedIdentityResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/stock-identities", new { purchaseLineId, expiryDate = "2028-12-31", batchReference = "BATCH-PUR-01" });
        Assert.Equal(HttpStatusCode.Created, scopedIdentityResponse.StatusCode);
        var scopedIdentity = await scopedIdentityResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(storeId, scopedIdentity.GetProperty("storeLocationId").GetGuid());
        Assert.Equal(productId, scopedIdentity.GetProperty("catalogProductId").GetGuid());
        Assert.Equal(unitId, scopedIdentity.GetProperty("unitDefinitionId").GetGuid());

        var eligibleIdentitiesResponse = await client.GetAsync($"/api/purchases/{purchaseId}/eligible-stock-identities");
        Assert.Equal(HttpStatusCode.OK, eligibleIdentitiesResponse.StatusCode);
        var eligibleIdentities = await eligibleIdentitiesResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(eligibleIdentities.GetArrayLength() >= 1);

        var identityResponse = await client.PostAsJsonAsync("/api/inventory/stock-identities", new { catalogProductId = productId, storeLocationId = storeId, unitDefinitionId = unitId, batchIdentityStatus = "Absent" });
        var identity = await identityResponse.Content.ReadFromJsonAsync<JsonElement>();
        var identityId = identity.GetProperty("id").GetGuid();
        var receiptResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-001", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "2", bonusQuantityText = "1" } } });
        Assert.True(receiptResponse.StatusCode == HttpStatusCode.OK, await receiptResponse.Content.ReadAsStringAsync());
        var receipt = await receiptResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(receipt.GetProperty("status").GetString() == "Posted", receipt.ToString());
        var receiptId = receipt.GetProperty("id").GetGuid();
        var receiptLineId = receipt.GetProperty("lines")[0].GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, receipt.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());
        Assert.Equal("2", receipt.GetProperty("lines")[0].GetProperty("returnableQuantityText").GetString());
        Assert.Equal("25.7500", receipt.GetProperty("lines")[0].GetProperty("costAmountText").GetString());
        var repeatedReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-001", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "2", bonusQuantityText = "1" } } });
        Assert.Equal(HttpStatusCode.OK, repeatedReceipt.StatusCode);
        Assert.Equal(receiptId, (await repeatedReceipt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        var changedReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-001", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1", bonusQuantityText = "1" } } });
        Assert.Equal(HttpStatusCode.Conflict, changedReceipt.StatusCode);
        var partialPurchase = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{purchaseId}");
        Assert.Equal("Receiving", partialPurchase.GetProperty("status").GetString());
        var firstLineCompletion = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-first-line-complete", lines = new[] { new { purchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1", bonusQuantityText = "0" } } });
        Assert.Equal(HttpStatusCode.OK, firstLineCompletion.StatusCode);
        var firstLineCompletionBody = await firstLineCompletion.Content.ReadFromJsonAsync<JsonElement>();
        await using (var permissionScope = factory.Services.CreateAsyncScope())
        {
            var permissionDb = permissionScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await permissionDb.UserAccounts.Select(item => item.Id).SingleAsync();
            var permissionId = await permissionDb.Permissions.Where(item => item.Code == "inventory.purchase.receive").Select(item => item.Id).SingleAsync();
            permissionDb.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = ownerId, PermissionId = permissionId, IsGranted = false, Reason = "اختبار منع ترحيل استلام المشتريات", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = ownerId });
            await permissionDb.SaveChangesAsync();
        }
        var deniedCompletion = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", new { idempotencyKey = "receipt-002", cashDrawerAccountId = drawerId, paymentAmountText = "12.5", lines = new[] { new { purchaseLineId = secondPurchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1", bonusQuantityText = "0" } } });
        Assert.Equal(HttpStatusCode.Forbidden, deniedCompletion.StatusCode);
        await using (var permissionScope = factory.Services.CreateAsyncScope())
        {
            var permissionDb = permissionScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await permissionDb.UserAccounts.Select(item => item.Id).SingleAsync();
            var permissionId = await permissionDb.Permissions.Where(item => item.Code == "inventory.purchase.receive").Select(item => item.Id).SingleAsync();
            var deny = await permissionDb.UserPermissionOverrides.SingleAsync(item => item.UserAccountId == ownerId && item.PermissionId == permissionId);
            permissionDb.UserPermissionOverrides.Remove(deny);
            await permissionDb.SaveChangesAsync();
        }
        var completionRequest = new { idempotencyKey = "receipt-002", cashDrawerAccountId = drawerId, paymentAmountText = "12.5", lines = new[] { new { purchaseLineId = secondPurchaseLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1", bonusQuantityText = "0" } } };
        var completionReceipt = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", completionRequest);
        Assert.True(completionReceipt.StatusCode == HttpStatusCode.OK, await completionReceipt.Content.ReadAsStringAsync());
        var repeatedCompletion = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/receipts", completionRequest);
        Assert.True(repeatedCompletion.StatusCode == HttpStatusCode.OK, await repeatedCompletion.Content.ReadAsStringAsync());
        var completionReceiptBody = await completionReceipt.Content.ReadFromJsonAsync<JsonElement>();
        var completionReceiptId = completionReceiptBody.GetProperty("id").GetGuid();
        var completedPurchase = await client.GetFromJsonAsync<JsonElement>($"/api/purchases/{purchaseId}");
        Assert.Equal("Posted", completedPurchase.GetProperty("status").GetString());
        await using (var financeScope = factory.Services.CreateAsyncScope())
        {
            var financeDb = financeScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var payable = await financeDb.SupplierPayables.SingleAsync(item => item.SourceDocumentId == purchaseId.ToString());
            Assert.Equal(51.5m, payable.OriginalAmount);
            Assert.Equal(39m, payable.OutstandingAmount);
            Assert.Equal(1, await financeDb.AccountMovements.CountAsync(item => item.MovementType == PharmaCore.Api.Modules.CashFinancial.Entities.FinancialMovementType.SupplierPayment && item.IdempotencyKey == $"purchase-receipt-payment:{completionReceiptId}"));
            Assert.Equal(0, await financeDb.AccountMovements.CountAsync(item => item.SourceModule == "Purchases"));
        }

        var returnResponse = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new { idempotencyKey = "return-001", reason = "مرتجع اختبار", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "2" } } });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        var returnBody = await returnResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(returnBody.GetProperty("status").GetString() == "Posted", returnBody.ToString());
        await using (var financeScope = factory.Services.CreateAsyncScope())
        {
            var financeDb = financeScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            // Diluted bonus cost: line paid 3 + 1 bonus, allocated 38.625 over
            // 4 units; returning 2 credits 19.3125, never money not paid.
            Assert.Equal(19.6875m, (await financeDb.SupplierPayables.SingleAsync(item => item.SourceDocumentId == purchaseId.ToString())).OutstandingAmount);
            Assert.Equal("SupplierCreditPosted", (await financeDb.PurchaseReturnDocuments.SingleAsync(item => item.Id == returnBody.GetProperty("id").GetGuid())).FinancialStatus);
        }
        var changedReturn = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new { idempotencyKey = "return-001", reason = "سبب مختلف", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } });
        Assert.Equal(HttpStatusCode.Conflict, changedReturn.StatusCode);
        var overReturn = await client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", new { idempotencyKey = "return-002", reason = "مرتجع زائد", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "3" } } });
        Assert.Equal(HttpStatusCode.Conflict, overReturn.StatusCode);

        using var concurrentClient = CreateClient(factory);
        Assert.Equal(HttpStatusCode.OK, (await concurrentClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!New"))).StatusCode);
        var concurrentPayload1 = new { idempotencyKey = "return-concurrent-001", reason = "مرتجع متزامن 1", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } };
        var concurrentPayload2 = new { idempotencyKey = "return-concurrent-002", reason = "مرتجع متزامن 2", lines = new[] { new { originalPurchaseLineId = purchaseLineId, originalReceiptLineId = receiptLineId, stockIdentityId = identityId, unitDefinitionId = unitId, quantityText = "1" } } };
        var concurrentResults = await Task.WhenAll(client.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", concurrentPayload1), concurrentClient.PostAsJsonAsync($"/api/purchases/{purchaseId}/returns", concurrentPayload2));
        Assert.Equal(1, concurrentResults.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, concurrentResults.Count(response => response.StatusCode == HttpStatusCode.Conflict));

        var costedSaleResponse = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = unitId, movementType = "Sale", quantityText = "2", sourceModule = "Sales", sourceDocumentId = "COST-RELEASE-SALE-001", sourceLineId = "COST-RELEASE-LINE-001", postingVersion = 1, idempotencyKey = "cost-release-sale-001", reason = "بيع اختبار تكلفة طبقتي الاستلام" });
        Assert.Equal(HttpStatusCode.OK, costedSaleResponse.StatusCode);
        var costedSale = await costedSaleResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Verified", costedSale.GetProperty("costStatus").GetString());
        Assert.Equal("25.7500", costedSale.GetProperty("costAmountText").GetString());

        var spoofedMovement = await client.PostAsJsonAsync("/api/inventory/movements", new { stockIdentityId = identityId, unitDefinitionId = unitId, movementType = "Receipt", quantityText = "1", sourceModule = "Purchases", sourceDocumentId = purchaseId.ToString(), sourceLineId = "spoofed", idempotencyKey = "spoofed-purchase-movement" });
        Assert.Equal(HttpStatusCode.Forbidden, spoofedMovement.StatusCode);

        await using (var dbScope = factory.Services.CreateAsyncScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(3, await db.StockMovements.CountAsync(item => item.CatalogProductId == productId && item.MovementType == StockMovementType.Receipt));
            Assert.Equal(2, await db.StockMovements.CountAsync(item => item.CatalogProductId == productId && item.MovementType == StockMovementType.PurchaseReturn));
            var costSaleMovementId = costedSale.GetProperty("id").GetGuid();
            var releases = await db.InventoryCostMovements.Where(item => item.StockMovementId == costSaleMovementId && item.Kind == PharmaCore.Api.Modules.Inventory.Entities.InventoryCostMovementKind.SaleIssue).ToArrayAsync();
            Assert.Equal(2, releases.Length);
            Assert.Equal(-25.75m, releases.Sum(item => item.Amount));
            var firstReceiptLayer = await db.InventoryCostLayers.SingleAsync(item => item.SourceStockMovementId == receipt.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());
            var laterPaidLayer = await db.InventoryCostLayers.SingleAsync(item => item.SourceStockMovementId == firstLineCompletionBody.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());
            var secondLineLayer = await db.InventoryCostLayers.SingleAsync(item => item.SourceStockMovementId == completionReceiptBody.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());
            Assert.Equal(25.75m, firstReceiptLayer.OriginalValue);
            Assert.Equal("3", firstReceiptLayer.OriginalQuantityNumerator);
            Assert.Equal(8.583333333333m, firstReceiptLayer.UnitCostScale12);
            Assert.Equal("0", firstReceiptLayer.RemainingQuantityNumerator);
            Assert.Equal(12.875m, laterPaidLayer.OriginalValue);
            Assert.Equal("0", laterPaidLayer.RemainingQuantityNumerator);
            Assert.Equal(12.875m, secondLineLayer.OriginalValue);
            Assert.Equal("0", secondLineLayer.RemainingQuantityNumerator);
            var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == identityId);
            Assert.Equal("0", balance.ExactQuantityNumerator);
            Assert.Equal("1", balance.ExactQuantityDenominator);
            Assert.Equal(0m, balance.Quantity);
        }
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE cash_balance_reconciliations, financial_opening_balances, supplier_payable_adjustments, supplier_payment_allocations, supplier_payables, account_movements, purchase_return_lines, purchase_return_documents, goods_receipt_lines, goods_receipts, purchase_lines, purchase_documents, supplier_product_associations, suppliers, stock_count_lines, legacy_stock_snapshots, opening_stock_baselines, stock_balances, stock_movements, stock_identities, stock_count_sessions, store_locations, product_identifiers, product_packaging_levels, product_packaging_definitions, unit_definitions, catalog_products, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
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
