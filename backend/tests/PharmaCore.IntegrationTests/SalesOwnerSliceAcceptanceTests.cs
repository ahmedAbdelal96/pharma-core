using System.Net;
using System.Net.Http.Json;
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

/// <summary>Owner sales slice (2026-12-30): derived unit pricing, additional
/// charges, per-user discount limits, held sales, flexible returns, print switch.</summary>
[Collection("SalesPosAcceptance")]
public sealed class SalesOwnerSliceAcceptanceTests
{
    [Fact]
    public async Task Derived_strip_price_additional_charge_and_print_switch_reach_receipt()
    {
        await using var fixture = await CreateFixtureAsync();
        var receipt = await fixture.Client.PutAsJsonAsync("/api/system-settings/receipt-print", new
        {
            receiptPharmacyName = "صيدلية أحمد", receiptPharmacyPhone = "0100", headerText = "أهلاً", footerText = "شكراً",
            copiesPerTransaction = 1, concurrencyToken = (uint?)null, printSalesInvoices = true,
        });
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        var receiptPayload = await receipt.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(receiptPayload.GetProperty("printSalesInvoices").GetBoolean());

        var sale = await CheckoutOkAsync(fixture.Client, new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductAId, unitDefinitionId = fixture.StripUnitId, quantityText = "1" } },
            additionalCharges = new[] { new { description = "حقنة", amountText = "20" } },
            idempotencyKey = "owner-slice-strip-charge",
        });
        Assert.Equal("33.33", sale.GetProperty("subtotalText").GetString());
        Assert.Equal("20", sale.GetProperty("additionalChargeTotalText").GetString());
        Assert.Equal("53.33", sale.GetProperty("totalText").GetString());
        Assert.Equal("حقنة", sale.GetProperty("additionalCharges")[0].GetProperty("description").GetString());
        Assert.True(sale.GetProperty("printSalesInvoices").GetBoolean());
        Assert.Equal(1, sale.GetProperty("lines")[0].GetProperty("stockAllocations").GetArrayLength());
        var snapshot = JsonDocument.Parse(sale.GetProperty("receiptSnapshotJson").GetString()!).RootElement;
        Assert.Equal("صيدلية أحمد", snapshot.GetProperty("receiptPharmacyName").GetString());
        Assert.Equal("صيدلية أحمد", snapshot.GetProperty("pharmacyNameAr").GetString());
        Assert.True(snapshot.GetProperty("printSalesInvoices").GetBoolean());
        Assert.Equal("حقنة", snapshot.GetProperty("additionalCharges")[0].GetProperty("description").GetString());

        var twoStrips = await CheckoutOkAsync(fixture.Client, new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductAId, unitDefinitionId = fixture.StripUnitId, quantityText = "2" } },
            idempotencyKey = "owner-slice-two-strips",
        });
        Assert.Equal("66.67", twoStrips.GetProperty("totalText").GetString());
        var threeStrips = await CheckoutOkAsync(fixture.Client, new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductAId, unitDefinitionId = fixture.StripUnitId, quantityText = "3" } },
            idempotencyKey = "owner-slice-three-strips",
        });
        Assert.Equal("100", threeStrips.GetProperty("totalText").GetString());

        // Print attempt outcomes are validated against the known set.
        var saleId = sale.GetProperty("id").GetGuid();
        var badPrint = await fixture.Client.PostAsJsonAsync($"/api/sales/{saleId}/print-attempts", new { outcome = "WHATEVER" });
        Assert.Equal(HttpStatusCode.BadRequest, badPrint.StatusCode);
        var goodPrint = await fixture.Client.PostAsJsonAsync($"/api/sales/{saleId}/print-attempts", new { outcome = "print_requested", clientReference = "browser:test" });
        Assert.Equal(HttpStatusCode.OK, goodPrint.StatusCode);
    }

    [Fact]
    public async Task Cashier_discount_limits_block_single_and_split_discounts_with_numbers()
    {
        await using var fixture = await CreateFixtureAsync();
        // Cashier limits: 10% and 5 EGP (seeded in fixture).
        var overAmount = await fixture.CashierClient.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", discountKind = "Percentage", discountValueText = "10" } },
            idempotencyKey = "owner-slice-discount-over-amount",
        });
        Assert.Equal(HttpStatusCode.BadRequest, overAmount.StatusCode);
        Assert.Contains("5 جنيه", await overAmount.Content.ReadAsStringAsync());

        var split = await fixture.CashierClient.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", discountKind = "Fixed", discountValueText = "4" } },
            invoiceDiscountKind = "Fixed", invoiceDiscountValueText = "4",
            idempotencyKey = "owner-slice-discount-split",
        });
        Assert.Equal(HttpStatusCode.BadRequest, split.StatusCode);
        Assert.Contains("8 جنيه", await split.Content.ReadAsStringAsync());

        var within = await CheckoutOkAsync(fixture.CashierClient, new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", discountKind = "Fixed", discountValueText = "5" } },
            idempotencyKey = "owner-slice-discount-within",
        });
        Assert.Equal("95", within.GetProperty("totalText").GetString());
    }

    [Fact]
    public async Task Held_sale_has_no_stock_or_account_effect_until_completed_once()
    {
        await using var fixture = await CreateFixtureAsync();
        var heldResponse = await fixture.Client.PostAsJsonAsync("/api/sales/held", new
        {
            storeLocationId = fixture.StoreId, customerId = fixture.CustomerId, paymentMethod = "CashDrawer",
            notes = "العميل نسي الفلوس", idempotencyKey = "owner-slice-held-1",
            allocations = new object[]
            {
                new { method = "CashDrawer", amountText = "60" },
                new { method = "VodafoneCash", amountText = "50", accountId = fixture.VodafoneAccountId, operatorReference = "VF-HELD-50" },
            },
            additionalCharges = new[] { new { description = "خدمة قياس ضغط", amountText = "10" } },
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", unitPriceText = "100" } },
        });
        Assert.Equal(HttpStatusCode.OK, heldResponse.StatusCode);
        var held = await heldResponse.Content.ReadFromJsonAsync<JsonElement>();
        var heldId = held.GetProperty("id").GetGuid();
        Assert.Equal("Held", held.GetProperty("status").GetString());
        Assert.Equal("110", held.GetProperty("estimatedTotalText").GetString());

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(0, await db.SaleDocuments.CountAsync());
            Assert.Equal(0, await db.StockMovements.CountAsync(x => x.MovementType == StockMovementType.Sale));
            Assert.Equal(0, await db.AccountMovements.CountAsync());
            var balance = await db.StockBalances.SingleAsync(x => x.StockIdentityId == fixture.StockBId);
            Assert.Equal("5", balance.ExactQuantityNumerator);
        }

        Assert.Equal(2, held.GetProperty("allocations").GetArrayLength());
        Assert.Equal("CashDrawer", held.GetProperty("allocations")[0].GetProperty("method").GetString());
        Assert.Equal("60", held.GetProperty("allocations")[0].GetProperty("amountText").GetString());
        Assert.Equal("VodafoneCash", held.GetProperty("allocations")[1].GetProperty("method").GetString());
        Assert.Equal("50", held.GetProperty("allocations")[1].GetProperty("amountText").GetString());
        Assert.Equal(fixture.VodafoneAccountId, held.GetProperty("allocations")[1].GetProperty("accountId").GetGuid());
        Assert.Equal("VF-HELD-50", held.GetProperty("allocations")[1].GetProperty("operatorReference").GetString());
        var reopened = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/sales/held/{heldId}");
        Assert.Equal(2, reopened.GetProperty("allocations").GetArrayLength());
        Assert.Equal(fixture.VodafoneAccountId, reopened.GetProperty("allocations")[1].GetProperty("accountId").GetGuid());
        Assert.Equal("VF-HELD-50", reopened.GetProperty("allocations")[1].GetProperty("operatorReference").GetString());
        Assert.Equal("عميل اختبار شريحة البيع", held.GetProperty("customerNameAr").GetString());
        var list = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/sales/held?storeLocationId={fixture.StoreId}");
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        var summary = list.GetProperty("items")[0];
        Assert.Equal("عميل اختبار شريحة البيع", summary.GetProperty("customerNameAr").GetString());
        Assert.False(string.IsNullOrWhiteSpace(summary.GetProperty("createdByNameAr").GetString()));
        Assert.Equal("صنف علبة شريطين", summary.GetProperty("firstProductNameAr").GetString());

        var updated = await fixture.Client.PutAsJsonAsync($"/api/sales/held/{heldId}", new
        {
            storeLocationId = fixture.StoreId, customerId = fixture.CustomerId, paymentMethod = "CashDrawer",
            allocations = new object[]
            {
                new { method = "CashDrawer", amountText = "110" },
                new { method = "VodafoneCash", amountText = "100", accountId = fixture.VodafoneAccountId, operatorReference = "VF-HELD-100" },
            },
            additionalCharges = new[] { new { description = "خدمة قياس ضغط", amountText = "10" } },
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "2", unitPriceText = "100" } },
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("210", (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estimatedTotalText").GetString());

        var complete = await fixture.Client.PostAsJsonAsync($"/api/sales/held/{heldId}/complete", new { idempotencyKey = "owner-slice-held-complete-1" });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var sale = await complete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("210", sale.GetProperty("totalText").GetString());
        Assert.Equal(heldId, sale.GetProperty("heldSaleId").GetGuid());
        // Completion without new allocations must use the exact parked split/account.
        Assert.Equal(2, sale.GetProperty("allocations").GetArrayLength());
        Assert.Contains(sale.GetProperty("allocations").EnumerateArray(), x =>
            x.GetProperty("method").GetString() == "VodafoneCash" &&
            x.GetProperty("amountText").GetString() == "100" &&
            x.GetProperty("accountId").GetGuid() == fixture.VodafoneAccountId &&
            x.GetProperty("operatorReference").GetString() == "VF-HELD-100");

        var completeAgain = await fixture.Client.PostAsJsonAsync($"/api/sales/held/{heldId}/complete", new { idempotencyKey = "owner-slice-held-complete-2" });
        Assert.Equal(HttpStatusCode.OK, completeAgain.StatusCode);
        Assert.Equal(sale.GetProperty("id").GetGuid(), (await completeAgain.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        var second = await fixture.Client.PostAsJsonAsync("/api/sales/held", new
        {
            storeLocationId = fixture.StoreId, idempotencyKey = "owner-slice-held-2",
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", unitPriceText = "100" } },
        });
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var cancelled = await fixture.Client.DeleteAsync($"/api/sales/held/{secondId}");
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Cancelled", (await cancelled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        await using var verify = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1, await verifyDb.SaleDocuments.CountAsync(x => x.Status == SaleDocumentStatus.Posted));
        Assert.True(await verifyDb.SecurityAuditLogs.AnyAsync(x => x.EventType == "SALE_HELD_CREATED"));
        Assert.True(await verifyDb.SecurityAuditLogs.AnyAsync(x => x.EventType == "SALE_HELD_UPDATED"));
        Assert.True(await verifyDb.SecurityAuditLogs.AnyAsync(x => x.EventType == "SALE_HELD_COMPLETED"));
        Assert.True(await verifyDb.SecurityAuditLogs.AnyAsync(x => x.EventType == "SALE_HELD_CANCELLED"));
    }

    [Fact]
    public async Task Return_search_is_mine_by_default_and_smaller_unit_refunds_net_paid()
    {
        await using var fixture = await CreateFixtureAsync();
        var sale = await CheckoutOkAsync(fixture.Client, new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1" } },
            invoiceDiscountKind = "Percentage", invoiceDiscountValueText = "10",
            idempotencyKey = "owner-slice-return-sale",
        });
        Assert.Equal("90", sale.GetProperty("totalText").GetString());
        var saleId = sale.GetProperty("id").GetGuid();
        var lineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid();

        // Cashier cannot see or return the owner's sale by default.
        var cashierSearch = await fixture.CashierClient.GetFromJsonAsync<JsonElement>("/api/sales/returns/search?search=6221001");
        Assert.Equal(0, cashierSearch.GetProperty("totalCount").GetInt32());
        var cashierEligibility = await fixture.CashierClient.GetAsync($"/api/sales/{saleId}/return-eligibility");
        Assert.Equal(HttpStatusCode.Forbidden, cashierEligibility.StatusCode);

        // Owner finds it by barcode; eligibility exposes smaller-unit options.
        var ownerSearch = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/sales/returns/search?search=6221001");
        Assert.Equal(1, ownerSearch.GetProperty("totalCount").GetInt32());
        var searchLine = ownerSearch.GetProperty("items")[0].GetProperty("lines")[0];
        Assert.Equal("90", searchLine.GetProperty("maximumRefundText").GetString());
        Assert.True(searchLine.GetProperty("availableUnits").GetArrayLength() >= 2);

        // One strip of a 2-strip box sold net 90 refunds exactly 45, computed automatically.
        var firstReturn = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "العميل رجع شريط", idempotencyKey = "owner-slice-return-strip-1",
            lines = new[] { new { originalSaleLineId = lineId, unitDefinitionId = fixture.StripUnitId, quantityText = "1", disposition = "Available" } },
        });
        Assert.True(firstReturn.StatusCode == HttpStatusCode.OK, await firstReturn.Content.ReadAsStringAsync());
        var firstPayload = await firstReturn.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("45", firstPayload.GetProperty("totalRefundAmountText").GetString());
        Assert.Equal("45", firstPayload.GetProperty("lines")[0].GetProperty("refundAmountText").GetString());

        var secondReturn = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "العميل رجع الشريط التاني", idempotencyKey = "owner-slice-return-strip-2",
            lines = new[] { new { originalSaleLineId = lineId, unitDefinitionId = fixture.StripUnitId, quantityText = "1", disposition = "Available" } },
        });
        Assert.Equal(HttpStatusCode.OK, secondReturn.StatusCode);
        Assert.Equal("45", (await secondReturn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalRefundAmountText").GetString());

        // A separate cash-paid sale for a registered customer can refund into
        // the customer's account (له credit) instead of being rejected.
        var creditSale = await CheckoutOkAsync(fixture.Client, new
        {
            storeLocationId = fixture.StoreId, customerId = fixture.CustomerId,
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1" } },
            idempotencyKey = "owner-slice-return-credit-sale",
        });
        var creditReturn = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = creditSale.GetProperty("id").GetGuid(), reason = "رد لحساب العميل", idempotencyKey = "owner-slice-return-to-credit",
            refundMethod = "CustomerCredit",
            lines = new[] { new { originalSaleLineId = creditSale.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Available" } },
        });
        Assert.True(creditReturn.StatusCode == HttpStatusCode.OK, await creditReturn.Content.ReadAsStringAsync());
        Assert.Equal("100", (await creditReturn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalRefundAmountText").GetString());

        var thirdReturn = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "زيادة", idempotencyKey = "owner-slice-return-strip-3",
            lines = new[] { new { originalSaleLineId = lineId, unitDefinitionId = fixture.StripUnitId, quantityText = "1", disposition = "Available" } },
        });
        Assert.Equal(HttpStatusCode.Conflict, thirdReturn.StatusCode);
    }

    [Fact]
    public async Task No_invoice_return_posts_stock_and_refund_without_original_sale()
    {
        await using var fixture = await CreateFixtureAsync();
        // Item known to be from the pharmacy (label on it), invoice not found:
        // the operation must not stop. Available stock and cash refund post.
        var returned = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = (Guid?)null, storeLocationId = fixture.StoreId, reason = "صنف معروف من الصيدلية وعليه الليبل",
            idempotencyKey = "owner-slice-return-no-invoice",
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", disposition = "Available" } },
        });
        Assert.True(returned.StatusCode == HttpStatusCode.OK, await returned.Content.ReadAsStringAsync());
        var payload = await returned.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("originalSaleId").ValueKind);
        Assert.Equal("100", payload.GetProperty("totalRefundAmountText").GetString());
        Assert.True(payload.GetProperty("inventoryMovementIds").GetArrayLength() >= 1);
        Assert.True(payload.GetProperty("financialMovementIds").GetArrayLength() >= 1);

        // Idempotent replay returns the same return without double posting.
        var replay = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = (Guid?)null, storeLocationId = fixture.StoreId, reason = "صنف معروف من الصيدلية وعليه الليبل",
            idempotencyKey = "owner-slice-return-no-invoice",
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", disposition = "Available" } },
        });
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(payload.GetProperty("id").GetGuid(), (await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        // Rejected + no refund needs no stock/cash effect and is recorded with audit.
        var recorded = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = (Guid?)null, storeLocationId = fixture.StoreId, reason = "علبة تالفة بدون رد",
            idempotencyKey = "owner-slice-return-no-invoice-rejected",
            lines = new[] { new { productId = fixture.ProductBId, unitDefinitionId = fixture.BoxUnitId, quantityText = "1", disposition = "Rejected", noRefund = true } },
        });
        Assert.True(recorded.StatusCode == HttpStatusCode.OK, await recorded.Content.ReadAsStringAsync());
        var rejectedPayload = await recorded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, rejectedPayload.GetProperty("originalSaleId").ValueKind);
        Assert.Equal("0", rejectedPayload.GetProperty("totalRefundAmountText").GetString());
    }

    private static async Task<JsonElement> CheckoutOkAsync(HttpClient client, object payload)
    {
        using var response = await client.PostAsJsonAsync("/api/sales/checkout", payload);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE held_sale_lines, held_sales, sale_line_stock_allocations, sale_checkout_attempts, sale_print_attempts, sale_return_lines, sale_returns, sale_payment_allocations, sale_lines, sale_documents, customer_collection_allocations, account_movements, customer_receivable_adjustments, customer_receivables, financial_accounts, stock_movements, stock_balances, stock_identities, store_locations, product_sale_prices, product_packaging_levels, product_packaging_definitions, product_identifiers, catalog_products, unit_definitions, customers, receipt_print_configs, barcode_label_configs, pharmacy_profiles, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IdentityCatalogSeeder>().SeedAsync();
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner-slice-owner", "مالك اختبار شريحة البيع", "Sales1234!"));
        var owner = await db.UserAccounts.SingleAsync(x => x.Username == "owner-slice-owner");
        (await db.UserCredentials.SingleAsync(x => x.UserAccountId == owner.Id)).MustChangeOnNextLogin = false;

        var now = DateTimeOffset.UtcNow;
        var store = new StoreLocation { Id = Guid.NewGuid(), Code = "OWNER-SLICE", NameAr = "مخزن اختبار شريحة البيع", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة", Code = "BOX-OWNER", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "شريط", Code = "STRIP-OWNER", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };

        CatalogProduct Product(string name) => new() { Id = Guid.NewGuid(), NameAr = name, Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var productA = Product("صنف علبة ثلاث شرائط");
        var productB = Product("صنف علبة شريطين");
        ProductPackagingDefinition Packaging(CatalogProduct product, decimal stripsPerBox)
        {
            var definition = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "MODERN", EffectiveFromUtc = now, CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
            definition.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = box.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true });
            definition.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = strip.Id, LevelOrder = 2, UnitsPerReferenceUnit = stripsPerBox, Sellable = true, Purchasable = true });
            return definition;
        }
        ProductSalePrice Price(CatalogProduct product) => new() { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = box.Id, Price = 100m, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = owner.Id, CreatedAtUtc = now };
        (StockIdentity Identity, StockBalance Balance) Stock(CatalogProduct product, string key, decimal quantity)
        {
            var identity = new StockIdentity { Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = box.Id, StockIdentityKey = key, Provenance = "MODERN", BatchIdentityStatus = BatchIdentityStatus.Absent, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
            return (identity, new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = quantity, ExactQuantityNumerator = quantity.ToString("0"), ExactQuantityDenominator = "1", Status = InventoryStockStatus.Available, EvidenceSource = "TEST_APPROVED_OPENING", AsOfUtc = now, UpdatedAtUtc = now });
        }
        var stockA = Stock(productA, "owner-slice-a", 10m);
        var stockB = Stock(productB, "owner-slice-b", 5m);
        var account = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = "درج اختبار شريحة البيع", IsDefault = true, IsActive = true, Currency = "EGP", CreatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var vodafoneAccount = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.VodafoneCash, Name = "فودافون كاش اختبار شريحة البيع", IsDefault = true, IsActive = true, Currency = "EGP", CreatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var customer = new Customer { Id = Guid.NewGuid(), Code = "C-OWNER-001", NameAr = "عميل اختبار شريحة البيع", IsActive = true, CreditEligible = true, CreditLimit = 1000m, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var barcode = new ProductIdentifier { Id = Guid.NewGuid(), CatalogProductId = productB.Id, Kind = "PrintBarcode", RawValue = "6221001", NormalizedValue = "6221001", Provenance = "MODERN", ReviewState = "APPROVED", CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(store, box, strip, productA, productB, Packaging(productA, 3m), Packaging(productB, 2m), Price(productA), Price(productB),
            stockA.Identity, stockA.Balance, stockB.Identity, stockB.Balance, account, vodafoneAccount, customer, barcode);

        var cashier = new UserAccount { Id = Guid.NewGuid(), Username = "owner-slice-cashier", NormalizedUsername = "OWNER-SLICE-CASHIER", DisplayName = "كاشير اختبار", Status = AccountStatus.Active, MaxSalesDiscountPercent = 10m, MaxSalesDiscountAmount = 5m, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.UserAccounts.Add(cashier);
        await db.SaveChangesAsync();
        var cashierRole = await db.Roles.SingleAsync(x => x.Code == "CASHIER");
        db.UserRoles.Add(new UserRole { UserAccountId = cashier.Id, RoleId = cashierRole.Id, AssignedAtUtc = now, AssignedByUserId = owner.Id });

        HttpClient ClientFor(Guid userId)
        {
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            db.UserSessions.Add(new UserSession { Id = Guid.NewGuid(), UserAccountId = userId, SessionTokenHash = SessionAuthenticationHandler.HashToken(token), CreatedAtUtc = now, LastSeenAtUtc = now, ExpiresAtUtc = now.AddHours(12) });
            var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            client.DefaultRequestHeaders.Add("Cookie", $"pharmacore_session={token}");
            return client;
        }
        var ownerClient = ClientFor(owner.Id);
        var cashierClient = ClientFor(cashier.Id);
        await db.SaveChangesAsync();
        return new Fixture(factory, ownerClient, cashierClient, store.Id, box.Id, strip.Id, productA.Id, productB.Id, stockB.Identity.Id, customer.Id, vodafoneAccount.Id);
    }

    private sealed record Fixture(PharmaCoreWebApplicationFactory Factory, HttpClient Client, HttpClient CashierClient, Guid StoreId, Guid BoxUnitId, Guid StripUnitId, Guid ProductAId, Guid ProductBId, Guid StockBId, Guid CustomerId, Guid VodafoneAccountId) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            CashierClient.Dispose();
            await Factory.DisposeAsync();
        }
    }
}
