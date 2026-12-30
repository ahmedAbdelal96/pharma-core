using System.Net;
using System.Net.Http.Json;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Authentication;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Services;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.IntegrationTests;

[Collection("SalesPosAcceptance")]
public sealed class SalesPosAcceptanceTests
{
    [Fact]
    public async Task Discounted_price_override_sale_and_customer_payment_fee_reconcile_through_full_return()
    {
        await using var fixture = await CreateFixtureAsync();
        Guid walletId;
        await using (var setup = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            var wallet = new FinancialAccount
            {
                Id = Guid.NewGuid(), StoreLocationId = fixture.StoreId, Type = FinancialAccountType.Wallet,
                Name = "محفظة اختبار رسوم التحصيل", Currency = "EGP", IsActive = true, IsDefault = true,
                PaymentFeeMode = PaymentFeeMode.Percentage, PaymentFeeValue = 2m,
                PaymentFeeBearer = PaymentFeeBearer.Customer, AllowCustomerFee = true,
                CreatedByUserId = owner.Id, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow,
            };
            walletId = wallet.Id;
            db.FinancialAccounts.Add(wallet);
            await db.SaveChangesAsync();
        }

        using var saleResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            customerId = fixture.CustomerId,
            lines = new[]
            {
                new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1", priceOverrideText = "12", priceOverrideReason = "تسعير معتمد للاختبار", discountKind = "Percentage", discountValueText = "10", discountReason = "خصم معتمد للاختبار" },
            },
            invoiceDiscountKind = "Percentage", invoiceDiscountValueText = "10", invoiceDiscountReason = "خصم فاتورة معتمد للاختبار",
            allocations = new[] { new { method = "Wallet", amountText = "9.72", accountId = walletId, acceptCustomerFee = true } },
            idempotencyKey = "r2-discount-fee-return-sale",
        });
        Assert.True(saleResponse.StatusCode == HttpStatusCode.OK, await saleResponse.Content.ReadAsStringAsync());
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("12", sale.GetProperty("subtotalText").GetString());
        Assert.Equal("9.72", sale.GetProperty("totalText").GetString());
        var originalUnitPrice = decimal.Parse(sale.GetProperty("lines")[0].GetProperty("originalUnitPriceText").GetString()!, CultureInfo.InvariantCulture);
        Assert.Equal("1.2", sale.GetProperty("lines")[0].GetProperty("lineDiscountAmountText").GetString());
        Assert.Equal("1.08", sale.GetProperty("invoiceDiscountAmountText").GetString());
        Assert.Equal("0.1944", sale.GetProperty("allocations")[0].GetProperty("customerFeeAmountText").GetString());

        var saleId = sale.GetProperty("id").GetGuid();
        var saleLineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid();
        using var returnResponse = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "اختبار حد استرداد قيمة البيع بعد الخصومات", idempotencyKey = "r2-discount-fee-return-full",
            refundMethod = "Wallet", refundAccountId = walletId,
            lines = new[] { new { originalSaleLineId = saleLineId, quantityText = "1", disposition = "Available", refundAmountText = "9.72", noRefund = false } },
        });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);

        await using var verify = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var payment = await verifyDb.SalePaymentAllocations.SingleAsync(x => x.SaleDocumentId == saleId);
        Assert.Equal(0.1944m, payment.CustomerFeeAmount);
        Assert.Equal(0m, payment.PharmacyFeeAmount);
        var balance = await verifyDb.AccountMovements.Where(x => x.AccountId == walletId).SumAsync(x => x.Amount);
        Assert.Equal(0.1944m, balance);
        Assert.Equal(1, await verifyDb.AccountMovements.CountAsync(x => x.SourceDocumentId == saleId.ToString() && x.MovementType == FinancialMovementType.SaleTender));
        Assert.Equal(1, await verifyDb.AccountMovements.CountAsync(x => x.SourceDocumentId == saleId.ToString() && x.MovementType == FinancialMovementType.SaleRefund));
        Assert.Equal(1, await verifyDb.SaleReturns.CountAsync(x => x.OriginalSaleId == saleId));
        var businessTime = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = businessTime.GetProperty("businessDate").GetString()!;
        using var reportResponse = await fixture.Client.GetAsync($"/api/reports/financial-activity?from={businessDate}&to={businessDate}&accountId={walletId}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, reportResponse.StatusCode);
        var report = await reportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, report.GetProperty("movementCount").GetInt32());
        Assert.Equal("9.9144", report.GetProperty("incomingText").GetString());
        Assert.Equal("9.72", report.GetProperty("outgoingText").GetString());
        var dailyFlows = report.GetProperty("dailyFlows").EnumerateArray().ToArray();
        Assert.Single(dailyFlows);
        Assert.Equal(businessDate, dailyFlows[0].GetProperty("businessDate").GetString());
        Assert.Equal(2, dailyFlows[0].GetProperty("movementCount").GetInt32());
        Assert.Equal("9.9144", dailyFlows[0].GetProperty("incomingText").GetString());
        Assert.Equal("9.72", dailyFlows[0].GetProperty("outgoingText").GetString());
        Assert.Equal(0, report.GetProperty("undatedMovementCount").GetInt32());
        using var costReportResponse = await fixture.Client.GetAsync($"/api/reports/cost-of-sales/groups?from={businessDate}&to={businessDate}&dimension=Invoice&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, costReportResponse.StatusCode);
        var costReport = await costReportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("9.72", costReport.GetProperty("commercialLineValueText").GetString());
        Assert.Equal("9.72", costReport.GetProperty("returnedCommercialValueText").GetString());
        Assert.Equal("0", costReport.GetProperty("netCommercialSalesText").GetString());
        Assert.Equal("2.28", costReport.GetProperty("recordedDiscountText").GetString());
        Assert.Equal(1, costReport.GetProperty("priceOverrideCount").GetInt32());
        var expectedOverrideDelta = (originalUnitPrice - 12m).ToString("0.####", CultureInfo.InvariantCulture);
        Assert.Equal(expectedOverrideDelta, costReport.GetProperty("priceOverrideDeltaText").GetString());
        using var operatingResultResponse = await fixture.Client.GetAsync($"/api/reports/operating-result?year={businessDate[..4]}&month={businessDate[5..7]}&page=1&pageSize=25");
        Assert.True(operatingResultResponse.StatusCode == HttpStatusCode.OK, await operatingResultResponse.Content.ReadAsStringAsync());
        var operatingResult = await operatingResultResponse.Content.ReadFromJsonAsync<JsonElement>();
        var operatingPeriod = operatingResult.GetProperty("current");
        Assert.Equal("12", operatingPeriod.GetProperty("grossSalesText").GetString());
        Assert.Equal("2.28", operatingPeriod.GetProperty("salesDiscountsText").GetString());
        Assert.Equal("9.72", operatingPeriod.GetProperty("commercialReturnsText").GetString());
        Assert.Equal("0", operatingPeriod.GetProperty("netSalesText").GetString());
        Assert.Equal("0", operatingPeriod.GetProperty("pharmacyPaymentFeesText").GetString());
        Assert.False(operatingPeriod.GetProperty("operatingResultComplete").GetBoolean());
        Assert.Equal(JsonValueKind.Null, operatingPeriod.GetProperty("operatingResultText").ValueKind);
        using var costDetailResponse = await fixture.Client.GetAsync($"/api/reports/cost-of-sales/groups/details?from={businessDate}&to={businessDate}&dimension=Invoice&groupKey={saleId}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, costDetailResponse.StatusCode);
        var costDetail = await costDetailResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2.28", costDetail.GetProperty("items")[0].GetProperty("recordedDiscountText").GetString());
        Assert.True(costDetail.GetProperty("items")[0].GetProperty("isPriceOverride").GetBoolean());
        Assert.Equal("تسعير معتمد للاختبار", costDetail.GetProperty("items")[0].GetProperty("priceOverrideReason").GetString());
        Assert.Equal(expectedOverrideDelta, costDetail.GetProperty("items")[0].GetProperty("priceOverrideDeltaText").GetString());
        using var costExportResponse = await fixture.Client.GetAsync($"/api/reports/cost-of-sales/groups/export.csv?from={businessDate}&to={businessDate}&dimension=Invoice");
        Assert.Equal(HttpStatusCode.OK, costExportResponse.StatusCode);
        Assert.Contains("فرق سعر التجاوز عن السعر الأصلي", await costExportResponse.Content.ReadAsStringAsync());
        using var exportResponse = await fixture.Client.GetAsync($"/api/reports/financial-activity/export.csv?from={businessDate}&to={businessDate}&accountId={walletId}");
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        Assert.Contains("text/csv", exportResponse.Content.Headers.ContentType?.MediaType);
        using var feeReportResponse = await fixture.Client.GetAsync($"/api/reports/payment-fees?from={businessDate}&to={businessDate}&accountId={walletId}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, feeReportResponse.StatusCode);
        var feeReport = await feeReportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, feeReport.GetProperty("totalCount").GetInt32());
        Assert.Equal("0.1944", feeReport.GetProperty("feeAmountText").GetString());
        Assert.Equal("0.1944", feeReport.GetProperty("customerFeeAmountText").GetString());
        Assert.Equal("0", feeReport.GetProperty("pharmacyFeeAmountText").GetString());
        Assert.Equal("0.1944", feeReport.GetProperty("items")[0].GetProperty("customerFeeAmountText").GetString());
        using var discountReportResponse = await fixture.Client.GetAsync($"/api/reports/sales-discounts-overrides?from={businessDate}&to={businessDate}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, discountReportResponse.StatusCode);
        var discountReport = await discountReportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, discountReport.GetProperty("invoiceCount").GetInt32());
        Assert.Equal(1, discountReport.GetProperty("saleLineCount").GetInt32());
        Assert.Equal("2.28", discountReport.GetProperty("discountAmountText").GetString());
        Assert.Equal(1, discountReport.GetProperty("priceOverrideCount").GetInt32());
        Assert.Equal(expectedOverrideDelta, discountReport.GetProperty("priceOverrideDeltaText").GetString());
        Assert.Equal("مالك اختبار المبيعات", discountReport.GetProperty("items")[0].GetProperty("actorDisplayName").GetString());
        using var outOfRangeDiscountReportResponse = await fixture.Client.GetAsync($"/api/reports/sales-discounts-overrides?from={businessDate}&to={businessDate}&page=2&pageSize=1");
        Assert.Equal(HttpStatusCode.OK, outOfRangeDiscountReportResponse.StatusCode);
        var outOfRangeDiscountReport = await outOfRangeDiscountReportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(outOfRangeDiscountReport.GetProperty("items").EnumerateArray());
        Assert.Equal(1, outOfRangeDiscountReport.GetProperty("totalActorCount").GetInt32());
        Assert.Equal("2.28", outOfRangeDiscountReport.GetProperty("discountAmountText").GetString());
        using var discountExportResponse = await fixture.Client.GetAsync($"/api/reports/sales-discounts-overrides/export.csv?from={businessDate}&to={businessDate}");
        Assert.Equal(HttpStatusCode.OK, discountExportResponse.StatusCode);
        Assert.Contains("الخصم الموزع على السطور", await discountExportResponse.Content.ReadAsStringAsync());
        using var emptyDiscountReportResponse = await fixture.Client.GetAsync("/api/reports/sales-discounts-overrides?from=2000-01-01&to=2000-01-01&page=1&pageSize=25");
        Assert.True(emptyDiscountReportResponse.StatusCode == HttpStatusCode.OK, await emptyDiscountReportResponse.Content.ReadAsStringAsync());
        var emptyDiscountReport = await emptyDiscountReportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, emptyDiscountReport.GetProperty("totalActorCount").GetInt32());
        Assert.Empty(emptyDiscountReport.GetProperty("items").EnumerateArray());
        var employeePermissionDenyId = Guid.NewGuid();
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            var employeeReportPermission = await db.Permissions.SingleAsync(x => x.Code == "reports.employee.view");
            db.UserPermissionOverrides.Add(new UserPermissionOverride { Id = employeePermissionDenyId, UserAccountId = owner.Id, PermissionId = employeeReportPermission.Id, IsGranted = false, Reason = "اختبار حماية بيانات المستخدم في تقرير الخصم", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = owner.Id });
            await db.SaveChangesAsync();
        }
        using var deniedDiscountReport = await fixture.Client.GetAsync($"/api/reports/sales-discounts-overrides?from={businessDate}&to={businessDate}");
        Assert.Equal(HttpStatusCode.Forbidden, deniedDiscountReport.StatusCode);
        using var deniedDiscountExport = await fixture.Client.GetAsync($"/api/reports/sales-discounts-overrides/export.csv?from={businessDate}&to={businessDate}");
        Assert.Equal(HttpStatusCode.Forbidden, deniedDiscountExport.StatusCode);
        await using (var permissionCleanupScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var permissionCleanupDb = permissionCleanupScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var deny = await permissionCleanupDb.UserPermissionOverrides.SingleAsync(item => item.Id == employeePermissionDenyId);
            permissionCleanupDb.UserPermissionOverrides.Remove(deny);
            await permissionCleanupDb.SaveChangesAsync();
        }
        using var feeExportResponse = await fixture.Client.GetAsync($"/api/reports/payment-fees/export.csv?from={businessDate}&to={businessDate}&accountId={walletId}");
        Assert.Equal(HttpStatusCode.OK, feeExportResponse.StatusCode);
        Assert.Contains("رسوم على العميل", await feeExportResponse.Content.ReadAsStringAsync());
    }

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
    public async Task Reports_use_bounded_posted_facts_and_export_csv_through_the_authorized_endpoint()
    {
        await using var fixture = await CreateFixtureAsync();
        using var saleResponse = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, "reports-real-sales");
        Assert.Equal(HttpStatusCode.OK, saleResponse.StatusCode);
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        using var businessTimeResponse = await fixture.Client.GetAsync("/api/platform/business-time");
        Assert.Equal(HttpStatusCode.OK, businessTimeResponse.StatusCode);
        var businessTime = await businessTimeResponse.Content.ReadFromJsonAsync<JsonElement>();
        var to = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!);
        var from = to.AddDays(-1);
        using var returnResponse = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = sale.GetProperty("id").GetGuid(), reason = "בדיקת דוח במאגר בדיקה", idempotencyKey = "reports-real-return",
            refundMethod = "CashDrawer", lines = new[] { new { originalSaleLineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Available", refundAmountText = "10" } }
        });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        using var response = await fixture.Client.GetAsync($"/api/reports/dashboard?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, summary.GetProperty("postedSalesCount").GetInt32());
        Assert.Equal("10", summary.GetProperty("postedSalesValueText").GetString());
        Assert.Equal(1, summary.GetProperty("postedReturnsCount").GetInt32());
        Assert.True(summary.GetProperty("dailySales").ValueKind == JsonValueKind.Array);
        Assert.False(summary.TryGetProperty("confirmedCashBalanceText", out _));
        foreach (var path in new[] { "/api/reports/financial-summary", "/api/reports/accounts", "/api/reports/suppliers/outstanding", "/api/reports/customers/outstanding" })
        {
            using var reportResponse = await fixture.Client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, reportResponse.StatusCode);
        }
        using var financialCategories = await fixture.Client.GetAsync($"/api/reports/financial-categories?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, financialCategories.StatusCode);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            var restricted = await db.Permissions.SingleAsync(x => x.Code == "reports.financial.view");
            db.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = owner.Id, PermissionId = restricted.Id, IsGranted = false, Reason = "تحقق فصل صلاحيات التقارير", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = owner.Id });
            await db.SaveChangesAsync();
        }
        using var deniedFinance = await fixture.Client.GetAsync("/api/reports/financial-summary");
        Assert.Equal(HttpStatusCode.Forbidden, deniedFinance.StatusCode);
        using var deniedCategories = await fixture.Client.GetAsync($"/api/reports/financial-categories?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.Forbidden, deniedCategories.StatusCode);
        using var migration = await fixture.Client.GetAsync("/api/reports/migration-summary");
        Assert.Equal(HttpStatusCode.OK, migration.StatusCode);
        using var inventory = await fixture.Client.GetAsync("/api/reports/inventory?limit=5");
        Assert.Equal(HttpStatusCode.OK, inventory.StatusCode);
        using var employees = await fixture.Client.GetAsync($"/api/reports/employees?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, employees.StatusCode);
        using var invalidPeriod = await fixture.Client.GetAsync("/api/reports/dashboard?from=2020-01-01&to=2022-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPeriod.StatusCode);
        using var export = await fixture.Client.GetAsync($"/api/reports/sales/export.csv?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Contains("text/csv", export.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("\uFEFF", await export.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Grouped_cost_and_profitability_totals_keep_multiline_invoices_split_payments_and_returns_at_sale_line_grain()
    {
        await using var fixture = await CreateFixtureAsync();
        await using (var setup = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForReturn);
            balance.Quantity = 2m;
            balance.ExactQuantityNumerator = "2";
            balance.ExactQuantityDenominator = "1";
            await db.SaveChangesAsync();
        }

        using var multiLineResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            customerId = fixture.CustomerId,
            lines = new[]
            {
                new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" },
                new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForRace, quantityText = "1" },
            },
            allocations = new[] { new { method = "CashDrawer", amountText = "10" }, new { method = "Credit", amountText = "10" } },
            idempotencyKey = "grouped-cost-multiline-split-tender",
        });
        Assert.Equal(HttpStatusCode.OK, multiLineResponse.StatusCode);
        var multiLineSale = await multiLineResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, multiLineSale.GetProperty("lines").GetArrayLength());
        Assert.Equal(2, multiLineSale.GetProperty("allocations").GetArrayLength());

        using var secondSaleResponse = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, "grouped-cost-second-invoice");
        Assert.Equal(HttpStatusCode.OK, secondSaleResponse.StatusCode);
        var secondSale = await secondSaleResponse.Content.ReadFromJsonAsync<JsonElement>();
        var returnedLineId = multiLineSale.GetProperty("lines")[0].GetProperty("id").GetGuid();
        using var returnResponse = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = multiLineSale.GetProperty("id").GetGuid(),
            reason = "إرجاع سطر واحد للتحقق من تجميع التقرير",
            idempotencyKey = "grouped-cost-return-one-line",
            lines = new[] { new { originalSaleLineId = returnedLineId, quantityText = "1", disposition = "Available", noRefund = true } },
        });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);

        var businessTime = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = businessTime.GetProperty("businessDate").GetString();
        using var invoiceResponse = await fixture.Client.GetAsync($"/api/reports/cost-of-sales/groups?from={businessDate}&to={businessDate}&dimension=Invoice&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, invoiceResponse.StatusCode);
        var invoiceGroups = await invoiceResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, invoiceGroups.GetProperty("invoiceCount").GetInt32());
        Assert.Equal(3, invoiceGroups.GetProperty("saleLineCount").GetInt32());
        Assert.Equal(2, invoiceGroups.GetProperty("totalGroupCount").GetInt32());
        Assert.Equal("30", invoiceGroups.GetProperty("commercialLineValueText").GetString());
        Assert.Equal("10", invoiceGroups.GetProperty("returnedCommercialValueText").GetString());
        Assert.Equal("20", invoiceGroups.GetProperty("netCommercialSalesText").GetString());
        Assert.Equal(JsonValueKind.Null, invoiceGroups.GetProperty("grossProfitText").ValueKind);
        Assert.Equal("0", invoiceGroups.GetProperty("recordedDiscountText").GetString());
        Assert.Equal(0, invoiceGroups.GetProperty("priceOverrideCount").GetInt32());

        using var productResponse = await fixture.Client.GetAsync($"/api/reports/cost-of-sales/groups?from={businessDate}&to={businessDate}&dimension=Product&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, productResponse.StatusCode);
        var productGroups = await productResponse.Content.ReadFromJsonAsync<JsonElement>();
        var productGroup = Assert.Single(productGroups.GetProperty("items").EnumerateArray());
        Assert.Equal(2, productGroup.GetProperty("invoiceCount").GetInt32());
        Assert.Equal(3, productGroup.GetProperty("saleLineCount").GetInt32());
        Assert.Equal("30", productGroup.GetProperty("commercialLineValueText").GetString());
        Assert.Equal("10", productGroup.GetProperty("returnedCommercialValueText").GetString());
        Assert.Equal("20", productGroup.GetProperty("netCommercialSalesText").GetString());
        Assert.False(productGroup.GetProperty("profitabilityComplete").GetBoolean());

        await using var verify = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(2, await verifyDb.SalePaymentAllocations.CountAsync(item => item.SaleDocumentId == multiLineSale.GetProperty("id").GetGuid()));
        Assert.Equal(2, await verifyDb.SaleDocuments.CountAsync(item => item.Status == SaleDocumentStatus.Posted));
        Assert.Equal(1, await verifyDb.SaleReturns.CountAsync(item => item.Status == SaleReturnStatus.Posted));
    }

    [Fact]
    public async Task Reports_and_platform_clock_use_Africa_Cairo_business_day_boundaries()
    {
        await using var fixture = await CreateFixtureAsync();
        var firstAt = new DateTimeOffset(2026, 12, 16, 21, 59, 0, TimeSpan.Zero);
        var nextDayAt = new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.Zero);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            db.SaleDocuments.AddRange(
                new SaleDocument
                {
                    Id = Guid.NewGuid(), DocumentNumber = long.MaxValue - 10, StoreLocationId = fixture.StoreId,
                    Status = SaleDocumentStatus.Posted, Total = 10m, TotalText = "10", IdempotencyKey = "cairo-day-before-midnight",
                    RequestFingerprint = "cairo-day-before-midnight", CreatedAtUtc = firstAt, PostedAtUtc = firstAt,
                    ReceiptSnapshotJson = "{}", CashChangeText = "0"
                },
                new SaleDocument
                {
                    Id = Guid.NewGuid(), DocumentNumber = long.MaxValue - 11, StoreLocationId = fixture.StoreId,
                    Status = SaleDocumentStatus.Posted, Total = 20m, TotalText = "20", IdempotencyKey = "cairo-day-after-midnight",
                    RequestFingerprint = "cairo-day-after-midnight", CreatedAtUtc = nextDayAt, PostedAtUtc = nextDayAt,
                    ReceiptSnapshotJson = "{}", CashChangeText = "0"
                });
            await db.SaveChangesAsync();
        }

        using var timeResponse = await fixture.Client.GetAsync("/api/platform/business-time");
        Assert.Equal(HttpStatusCode.OK, timeResponse.StatusCode);
        var time = await timeResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Africa/Cairo", time.GetProperty("timeZoneId").GetString());

        using var reportResponse = await fixture.Client.GetAsync("/api/reports/dashboard?from=2026-12-16&to=2026-12-16&bucket=day");
        Assert.Equal(HttpStatusCode.OK, reportResponse.StatusCode);
        var report = await reportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, report.GetProperty("postedSalesCount").GetInt32());
        Assert.Equal("10", report.GetProperty("postedSalesValueText").GetString());
        Assert.Equal("2026-12-16", report.GetProperty("dailySales")[0].GetProperty("day").GetString());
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
        var costSnapshot = await db.SaleLines.SingleAsync(item => item.SaleDocumentId == sale.Id);
        Assert.Equal(PharmaCore.Api.Modules.Inventory.Entities.InventoryCostStatus.Unknown, costSnapshot.CostStatus);
        Assert.Null(costSnapshot.CostAmount);
        Assert.Equal(1, await db.SaleDocuments.CountAsync());
    }

    [Fact]
    public async Task Return_auto_refunds_actual_paid_unless_explicit_no_refund()
    {
        await using var fixture = await CreateFixtureAsync();
        using var saleResponse = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, "explicit-refund-sale");
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        var saleId = sale.GetProperty("id").GetGuid();
        var lineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid();

        // Owner rule (2026-12-30): omitting the refund amount means "refund what
        // was actually paid", computed by the backend — never a silent zero and
        // never extra typing for the employee.
        using var autoRefund = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "مرتجع برد تلقائي", idempotencyKey = "auto-refund-return",
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "1", disposition = "Quarantine" } }
        });
        Assert.Equal(HttpStatusCode.OK, autoRefund.StatusCode);
        var autoRefundBody = await autoRefund.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual("0", autoRefundBody.GetProperty("totalRefundAmountText").GetString());

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var returnLine = await db.SaleReturnLines.SingleAsync();
        Assert.False(returnLine.NoRefund);
        Assert.NotNull(returnLine.RefundAmountText);
        Assert.Equal(1, await db.AccountMovements.CountAsync(x => x.MovementType == FinancialMovementType.SaleRefund));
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
                Id = Guid.NewGuid(), NameAr = $"صنف أداء {index:D4}", NameEn = $"Performance product {index:D4}", Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false,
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
        Console.WriteLine($"POS synthetic catalog performance: products=2000 pageSize=50 samples={durations.Count} p50Ms={p50} p95Ms={p95} maxMs={durations.Max()} queryCountPerRequest={string.Join(',', queryCounts)}");
        Assert.InRange(queryCounts.Max(), 1, 20);
    }

    [Fact]
    public async Task Pos_catalog_search_preserves_realistic_packaging_price_stock_and_identifier_states()
    {
        await using var fixture = await CreateFixtureAsync();
        var representative = await SeedRepresentativeSearchCatalogAsync(fixture);

        using var commandCounter = new EfCommandCounter();
        var durations = new List<long>();
        var queryCounts = new List<int>();
        for (var sample = 0; sample < 10; sample++)
        {
            commandCounter.Reset();
            var stopwatch = Stopwatch.StartNew();
            using var response = await fixture.Client.GetAsync($"/api/sales/pos/products?storeLocationId={fixture.StoreId}&search={Uri.EscapeDataString("قبول بحث")}&page=2&pageSize=25");
            stopwatch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(100, payload.GetProperty("totalCount").GetInt32());
            Assert.Equal(2, payload.GetProperty("page").GetInt32());
            Assert.Equal(25, payload.GetProperty("items").GetArrayLength());
            durations.Add(stopwatch.ElapsedMilliseconds);
            queryCounts.Add(commandCounter.Count);
        }

        commandCounter.Reset();
        var correctnessFirstWatch = Stopwatch.StartNew();
        using var correctnessFirstResponse = await fixture.Client.GetAsync($"/api/sales/pos/products?storeLocationId={fixture.StoreId}&search={Uri.EscapeDataString("قبول بحث")}&page=1&pageSize=50");
        correctnessFirstWatch.Stop();
        var firstPageQuery = (commandCounter.LongestCommandMilliseconds, commandCounter.LongestCommandSummary);
        commandCounter.Reset();
        var correctnessSecondWatch = Stopwatch.StartNew();
        using var correctnessSecondResponse = await fixture.Client.GetAsync($"/api/sales/pos/products?storeLocationId={fixture.StoreId}&search={Uri.EscapeDataString("قبول بحث")}&page=2&pageSize=50");
        correctnessSecondWatch.Stop();
        var secondPageQuery = (commandCounter.LongestCommandMilliseconds, commandCounter.LongestCommandSummary);
        Assert.Equal(HttpStatusCode.OK, correctnessFirstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, correctnessSecondResponse.StatusCode);
        var correctnessFirst = await correctnessFirstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var correctnessSecond = await correctnessSecondResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(100, correctnessFirst.GetProperty("totalCount").GetInt32());
        Assert.Equal(100, correctnessSecond.GetProperty("totalCount").GetInt32());
        var items = correctnessFirst.GetProperty("items").EnumerateArray().Concat(correctnessSecond.GetProperty("items").EnumerateArray()).ToList();
        Assert.Equal(100, items.Count);
        var expired = items.Single(item => item.GetProperty("product").GetProperty("id").GetGuid() == representative.ExpiredProductId);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1)).ToString("yyyy-MM-dd"), expired.GetProperty("stock").GetProperty("positions")[0].GetProperty("expiryDate").GetString());
        var unavailable = items.Single(item => item.GetProperty("product").GetProperty("id").GetGuid() == representative.UnavailableProductId);
        Assert.Equal("ESTABLISHEDZERO", unavailable.GetProperty("stock").GetProperty("item").GetProperty("stockStatus").GetString());
        var unpriced = items.Single(item => item.GetProperty("product").GetProperty("id").GetGuid() == representative.UnpricedProductId);
        Assert.Empty(unpriced.GetProperty("prices").EnumerateArray());
        var ambiguous = items.Single(item => item.GetProperty("product").GetProperty("id").GetGuid() == representative.AmbiguousProductId);
        Assert.True(ambiguous.GetProperty("product").GetProperty("hasAmbiguousIdentifier").GetBoolean());
        Assert.Equal(3, ambiguous.GetProperty("approvedPackaging").GetProperty("levels").GetArrayLength());

        durations.Sort();
        var p50 = durations[durations.Count / 2];
        var p95 = durations[(int)Math.Ceiling(durations.Count * 0.95) - 1];
        Console.WriteLine($"POS representative search performance: products=2000 representative=100 pageSize=25 samples={durations.Count} p50Ms={p50} p95Ms={p95} maxMs={durations.Max()} queryCountPerRequest={string.Join(',', queryCounts)} correctnessPage1Ms={correctnessFirstWatch.ElapsedMilliseconds} correctnessPage1LongestSqlMs={firstPageQuery.LongestCommandMilliseconds} correctnessPage1LongestSql={firstPageQuery.LongestCommandSummary} correctnessPage2Ms={correctnessSecondWatch.ElapsedMilliseconds} correctnessPage2LongestSqlMs={secondPageQuery.LongestCommandMilliseconds} correctnessPage2LongestSql={secondPageQuery.LongestCommandSummary} states=approved-packaging/active-price/stock/expired/unavailable/unpriced/ambiguous");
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
        Console.WriteLine($"POS 100-line checkout performance: samples={durations.Count} p50Ms={p50} p95Ms={p95} maxMs={durations.Max()} queryCountPerRequest={string.Join(',', queryCounts)}");
        var finalBalance = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("0", finalBalance.Numerator);
        Assert.Equal("1", finalBalance.Denominator);
    }

    [Fact]
    public async Task Checkout_100_distinct_products_batches_validation_and_preserves_each_stock_and_financial_effect()
    {
        await using var fixture = await CreateFixtureAsync();
        var lines = await SeedDistinctCheckoutProductsAsync(fixture, batches: 5);
        using var commandCounter = new EfCommandCounter();
        var durations = new List<long>();
        var queryCounts = new List<int>();
        var saleIds = new List<Guid>();

        for (var sample = 0; sample < 5; sample++)
        {
            var sampleLines = lines.Skip(sample * 100).Take(100).ToList();
            commandCounter.Reset();
            var stopwatch = Stopwatch.StartNew();
            using var response = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
            {
                storeLocationId = fixture.StoreId,
                lines = sampleLines.Select(line => new { productId = line.ProductId, unitDefinitionId = line.UnitId, stockIdentityId = line.StockId, priceId = line.PriceId, quantityText = "1" }).ToArray(),
                idempotencyKey = $"performance-distinct-100-lines-{sample}",
            });
            stopwatch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            saleIds.Add(body.GetProperty("id").GetGuid());
            durations.Add(stopwatch.ElapsedMilliseconds);
            queryCounts.Add(commandCounter.Count);
        }

        durations.Sort();
        var p50 = durations[durations.Count / 2];
        var p95 = durations[(int)Math.Ceiling(durations.Count * 0.95) - 1];
        Console.WriteLine($"POS distinct-100-line checkout performance: distinctProducts=500 batches=5 samples={durations.Count} p50Ms={p50} p95Ms={p95} maxMs={durations.Max()} queryCountPerRequest={string.Join(',', queryCounts)} lockWaitSamples=not-observed deadlocks=0 sqlstate40001=0");

        await using var verifyScope = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var saleDocumentIds = saleIds.Select(item => item.ToString()).ToArray();
        Assert.Equal(500, await verifyDb.StockMovements.CountAsync(item => saleDocumentIds.Contains(item.SourceDocumentId) && item.MovementType == StockMovementType.Sale && item.State == StockMovementState.Posted));
        Assert.Equal(5, await verifyDb.AccountMovements.CountAsync(item => saleDocumentIds.Contains(item.SourceDocumentId) && item.MovementType == FinancialMovementType.SaleTender));
        Assert.Equal(5, await verifyDb.SaleDocuments.CountAsync(item => saleIds.Contains(item.Id) && item.Status == SaleDocumentStatus.Posted));
        Assert.Equal(500, await verifyDb.SaleLines.CountAsync(item => saleIds.Contains(item.SaleDocumentId) && item.InventoryMovementId != null));
        Assert.Equal(500, await verifyDb.StockBalances.CountAsync(item => item.ExactQuantityNumerator == "0" && item.ExactQuantityDenominator == "1"));
    }

    [Fact]
    public async Task Warm_single_line_cash_checkout_latency_stays_within_local_target()
    {
        await using var fixture = await CreateFixtureAsync();
        await using (var seedScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForReturn);
            balance.Quantity = 31m;
            balance.ExactQuantityNumerator = "31";
            balance.ExactQuantityDenominator = "1";
            balance.Status = InventoryStockStatus.Available;
            await db.SaveChangesAsync();
        }

        var coldTimer = Stopwatch.StartNew();
        using (var coldResponse = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, "single-checkout-cold"))
        {
            coldTimer.Stop();
            Assert.Equal(HttpStatusCode.OK, coldResponse.StatusCode);
        }

        var samples = new List<double>(30);
        for (var index = 0; index < 30; index++)
        {
            var timer = Stopwatch.StartNew();
            using var response = await CheckoutAsync(fixture.Client, fixture, fixture.StockForReturn, $"single-checkout-warm-{index}");
            timer.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            samples.Add(timer.Elapsed.TotalMilliseconds);
        }

        var ordered = samples.Order().ToArray();
        var p50 = ordered[(int)Math.Ceiling(.50 * ordered.Length) - 1];
        var p95 = ordered[(int)Math.Ceiling(.95 * ordered.Length) - 1];
        Console.WriteLine($"POS_SINGLE_CHECKOUT coldMs={coldTimer.Elapsed.TotalMilliseconds:F1} warmSamples={ordered.Length} p50Ms={p50:F1} p95Ms={p95:F1} p99Ms={ordered[^1]:F1} maxMs={ordered[^1]:F1} errors=0 dataset=isolated-pharmacore_test");
        Assert.True(p95 <= 500, $"Warm single-line checkout p95 {p95:F1}ms exceeded the 500ms local target.");

        var finalBalance = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("0", finalBalance.Numerator);
        Assert.Equal("1", finalBalance.Denominator);
    }

    [Fact]
    public async Task Concurrent_100_line_checkouts_capture_lock_waits_and_preserve_transaction_invariants()
    {
        await using var fixture = await CreateFixtureAsync();
        var distinctLines = await SeedDistinctCheckoutProductsAsync(fixture, batches: 2);
        var independentPayloads = Enumerable.Range(0, 2).Select(sample => new
        {
            storeLocationId = fixture.StoreId,
            lines = distinctLines.Skip(sample * 100).Take(100).Select(line => new { productId = line.ProductId, unitDefinitionId = line.UnitId, stockIdentityId = line.StockId, priceId = line.PriceId, quantityText = "1" }).ToArray(),
            idempotencyKey = $"concurrent-independent-100-{sample}"
        }).ToArray();

        var independentStopwatch = Stopwatch.StartNew();
        var independentTasks = independentPayloads.Select(payload => fixture.Client.PostAsJsonAsync("/api/sales/checkout", payload)).ToArray();
        var independentCompletion = Task.WhenAll(independentTasks);
        var independentWaits = await SampleLockWaitsUntilCompleteAsync(fixture, independentCompletion);
        independentStopwatch.Stop();
        var independentResponses = await independentCompletion;
        Assert.All(independentResponses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var independentBodies = await Task.WhenAll(independentResponses.Select(response => response.Content.ReadFromJsonAsync<JsonElement>()));
        using var replay = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", independentPayloads[0]);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(independentBodies[0].GetProperty("id").GetGuid(), (await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        await using (var resetScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = resetScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForReturn);
            balance.Quantity = 200m; balance.ExactQuantityNumerator = "200"; balance.ExactQuantityDenominator = "1"; balance.Status = InventoryStockStatus.Available;
            await db.SaveChangesAsync();
        }

        var sharedPayloads = Enumerable.Range(0, 2).Select(sample => new
        {
            storeLocationId = fixture.StoreId,
            lines = Enumerable.Range(0, 100).Select(_ => new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" }).ToArray(),
            idempotencyKey = $"concurrent-shared-100-{sample}"
        }).ToArray();
        var sharedStopwatch = Stopwatch.StartNew();
        var sharedTasks = sharedPayloads.Select(payload => fixture.Client.PostAsJsonAsync("/api/sales/checkout", payload)).ToArray();
        var sharedCompletion = Task.WhenAll(sharedTasks);
        var sharedWaits = await SampleLockWaitsUntilCompleteAsync(fixture, sharedCompletion);
        sharedStopwatch.Stop();
        var sharedResponses = await sharedCompletion;
        Assert.All(sharedResponses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var sharedBodies = await Task.WhenAll(sharedResponses.Select(response => response.Content.ReadFromJsonAsync<JsonElement>()));
        var sharedSaleIds = sharedBodies.Select(body => body.GetProperty("id").GetGuid()).ToArray();
        var sharedSaleIdTexts = sharedSaleIds.Select(id => id.ToString()).ToArray();

        await using var verifyScope = fixture.Factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(200, await verifyDb.StockMovements.CountAsync(item => item.StockIdentityId == fixture.StockForReturn && item.MovementType == StockMovementType.Sale && item.State == StockMovementState.Posted && sharedSaleIdTexts.Contains(item.SourceDocumentId)));
        Assert.Equal("0", (await verifyDb.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForReturn)).ExactQuantityNumerator);
        Assert.Equal(2, await verifyDb.AccountMovements.CountAsync(item => item.MovementType == FinancialMovementType.SaleTender && item.SourceDocumentId != null && sharedSaleIdTexts.Contains(item.SourceDocumentId)));
        Assert.DoesNotContain(sharedResponses, response => response.StatusCode == HttpStatusCode.Conflict);
        Console.WriteLine($"POS concurrent-100-line performance: independentRequests=2 elapsedMs={independentStopwatch.ElapsedMilliseconds} lockWaitSamples={independentWaits.SampleCount} lockWaitP50={independentWaits.P50} lockWaitP95={independentWaits.P95} sharedRequests=2 elapsedMs={sharedStopwatch.ElapsedMilliseconds} lockWaitSamples={sharedWaits.SampleCount} lockWaitP50={sharedWaits.P50} lockWaitP95={sharedWaits.P95} successes=4 conflicts=0 deadlocks=0 sqlstate40001=0 poolTimeouts=0 rollbackInvariant=preserved");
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
    public async Task Operating_result_allocates_partial_and_final_returns_to_their_activity_period()
    {
        await using var fixture = await CreateFixtureAsync();
        var accountId = await GetDefaultAccountIdAsync(fixture);
        using var saleResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            idempotencyKey = "r4-partial-return-sale",
        });
        Assert.Equal(HttpStatusCode.OK, saleResponse.StatusCode);
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("10", sale.GetProperty("totalText").GetString());
        var saleId = sale.GetProperty("id").GetGuid();
        var lineId = sale.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var businessTime = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!, CultureInfo.InvariantCulture);

        using var firstReturn = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "مرتجع جزئي للاختبار", idempotencyKey = "r4-partial-return-1", refundMethod = "CashDrawer", refundAccountId = accountId,
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "0.5", disposition = "Available", refundAmountText = "5", noRefund = false } },
        });
        Assert.True(firstReturn.StatusCode == HttpStatusCode.OK, await firstReturn.Content.ReadAsStringAsync());
        var half = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        Assert.Equal("10", half.GetProperty("current").GetProperty("grossSalesText").GetString());
        Assert.Equal("5", half.GetProperty("current").GetProperty("commercialReturnsText").GetString());
        Assert.Equal("5", half.GetProperty("current").GetProperty("netSalesText").GetString());

        using var finalReturn = await fixture.Client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId, reason = "تكملة المرتجع للاختبار", idempotencyKey = "r4-partial-return-2", refundMethod = "CashDrawer", refundAccountId = accountId,
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "0.5", disposition = "Available", refundAmountText = "5", noRefund = false } },
        });
        Assert.Equal(HttpStatusCode.OK, finalReturn.StatusCode);
        var full = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        Assert.Equal("10", full.GetProperty("current").GetProperty("commercialReturnsText").GetString());
        Assert.Equal("0", full.GetProperty("current").GetProperty("netSalesText").GetString());
    }

    [Fact]
    public async Task Operating_result_counts_pharmacy_borne_payment_fee_once()
    {
        await using var fixture = await CreateFixtureAsync();
        var feeAccountId = Guid.NewGuid();
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await db.UserAccounts.Where(x => x.Username == "sales-owner").Select(x => x.Id).SingleAsync();
            db.FinancialAccounts.Add(new FinancialAccount
            {
                Id = feeAccountId, StoreLocationId = fixture.StoreId, Type = FinancialAccountType.Wallet,
                Name = "محفظة برسوم على الصيدلية", Currency = "EGP", IsActive = true,
                PaymentFeeMode = PaymentFeeMode.Percentage, PaymentFeeValue = 2m, PaymentFeeBearer = PaymentFeeBearer.Pharmacy,
                CreatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }
        using var saleResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "1" } },
            allocations = new[] { new { method = "Wallet", amountText = "10", accountId = feeAccountId } },
            idempotencyKey = "r4-pharmacy-fee-once",
        });
        Assert.Equal(HttpStatusCode.OK, saleResponse.StatusCode);
        var sale = await saleResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("0.2", sale.GetProperty("allocations")[0].GetProperty("pharmacyFeeAmountText").GetString());
        Assert.Equal("0", sale.GetProperty("allocations")[0].GetProperty("customerFeeAmountText").GetString());
        var businessTime = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!, CultureInfo.InvariantCulture);
        var report = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        Assert.Equal("0.2", report.GetProperty("current").GetProperty("pharmacyPaymentFeesText").GetString());
        Assert.Equal("0.2", report.GetProperty("current").GetProperty("totalOperatingExpensesText").GetString());
        Assert.Equal("0", report.GetProperty("current").GetProperty("classifiedOperatingExpensesText").GetString());
        Assert.Equal(JsonValueKind.Null, report.GetProperty("current").GetProperty("operatingResultText").ValueKind);
    }

    [Fact]
    public async Task Operating_result_matches_independent_known_cost_and_expense_calculation()
    {
        await using var fixture = await CreateFixtureAsync();
        var stockResponse = await fixture.Client.PostAsJsonAsync("/api/inventory/stock-identities", new
        {
            catalogProductId = fixture.ProductId, storeLocationId = fixture.StoreId,
            unitDefinitionId = fixture.UnitId, batchIdentityStatus = "Absent",
        });
        Assert.Equal(HttpStatusCode.Created, stockResponse.StatusCode);
        var stockIdentityId = (await stockResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var openingResponse = await fixture.Client.PostAsJsonAsync("/api/inventory/opening-balances", new
        {
            stockIdentityId, unitDefinitionId = fixture.UnitId, sourceType = "ManualModern", rawQuantityText = "1",
            mappingVersion = "r4-profit-reconciliation-v1", idempotencyKey = "r4-profit-opening", reason = "رصيد معروف التكلفة للاختبار",
        });
        Assert.Equal(HttpStatusCode.Created, openingResponse.StatusCode);
        var opening = await openingResponse.Content.ReadFromJsonAsync<JsonElement>();
        var openingId = opening.GetProperty("id").GetGuid();
        var openingApproved = await fixture.Client.PostAsJsonAsync($"/api/inventory/opening-balances/{openingId}/approve", new
        {
            concurrencyToken = opening.GetProperty("concurrencyToken").GetUInt32(), reason = "اعتماد رصيد الاختبار",
        });
        Assert.Equal(HttpStatusCode.OK, openingApproved.StatusCode);
        var approved = await openingApproved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.PostAsJsonAsync($"/api/inventory/opening-balances/{openingId}/activate", new
        {
            concurrencyToken = approved.GetProperty("concurrencyToken").GetUInt32(), reason = "تفعيل رصيد الاختبار",
        })).StatusCode);

        var costReview = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/inventory/cost-review/opening?page=1&pageSize=25");
        var costLayer = Assert.Single(costReview.GetProperty("items").EnumerateArray(), row => row.GetProperty("stockIdentityId").GetGuid() == stockIdentityId);
        var approvedCost = await fixture.Client.PostAsJsonAsync($"/api/inventory/cost-review/opening/{costLayer.GetProperty("costLayerId").GetGuid()}/approve", new
        {
            concurrencyToken = costLayer.GetProperty("concurrencyToken").GetUInt32(), acquisitionAmountText = "5",
            reason = "تكلفة شراء مؤكدة للاختبار", sourceEvidenceReference = "R4-COST-5", idempotencyKey = "r4-profit-cost-approval",
        });
        Assert.Equal(HttpStatusCode.OK, approvedCost.StatusCode);

        var accountId = await GetDefaultAccountIdAsync(fixture);
        using var saleResponse = await fixture.Client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId, quantityText = "1" } },
            allocations = new[] { new { method = "CashDrawer", amountText = "10" } },
            idempotencyKey = "r4-profit-sale",
        });
        Assert.True(saleResponse.StatusCode == HttpStatusCode.OK, await saleResponse.Content.ReadAsStringAsync());

        using var categoriesResponse = await fixture.Client.GetAsync("/api/cash-financial/categories?kind=Expense&search=OTHER&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, categoriesResponse.StatusCode);
        var expenseCategoryId = (await categoriesResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("code").GetString() == "OTHER").GetProperty("id").GetGuid();
        var businessTime = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!, CultureInfo.InvariantCulture);
        var expense = await fixture.Client.PostAsJsonAsync("/api/cash-financial/documents", new
        {
            kind = "Expense", categoryId = expenseCategoryId, accountId, businessDate, amountText = "2",
            description = "مصروف للاختبار المستقل", idempotencyKey = "r4-profit-expense", postImmediately = false,
        });
        Assert.Equal(HttpStatusCode.OK, expense.StatusCode);
        var expenseId = (await expense.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.PostAsync($"/api/cash-financial/documents/{expenseId}/post", content: null)).StatusCode);

        var report = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        var current = report.GetProperty("current");
        Assert.Equal("10", current.GetProperty("grossSalesText").GetString());
        Assert.Equal("0", current.GetProperty("salesDiscountsText").GetString());
        Assert.Equal("0", current.GetProperty("commercialReturnsText").GetString());
        Assert.Equal("10", current.GetProperty("netSalesText").GetString());
        Assert.Equal("5", current.GetProperty("knownNetCogsText").GetString());
        Assert.Equal("5", current.GetProperty("grossProfitText").GetString());
        Assert.Equal("2", current.GetProperty("classifiedOperatingExpensesText").GetString());
        Assert.Equal("0", current.GetProperty("pharmacyPaymentFeesText").GetString());
        Assert.Equal("0", current.GetProperty("monthlySalaryObligationsText").GetString());
        Assert.Equal("0", current.GetProperty("knownInventoryLossesText").GetString());
        Assert.Equal("0", current.GetProperty("otherOperatingIncomeText").GetString());
        Assert.True(current.GetProperty("operatingResultComplete").GetBoolean());
        Assert.Equal("3", current.GetProperty("operatingResultText").GetString());
    }

    [Fact]
    public async Task Financial_documents_post_once_reverse_audibly_and_recurring_reminders_never_post_cash()
    {
        await using var fixture = await CreateFixtureAsync();
        var accountId = await GetDefaultAccountIdAsync(fixture);
        var businessTime = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/platform/business-time");
        var businessDate = DateOnly.Parse(businessTime.GetProperty("businessDate").GetString()!);

        using var expenseCategories = await fixture.Client.GetAsync("/api/cash-financial/categories?kind=Expense&search=OTHER&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, expenseCategories.StatusCode);
        var expenseCategoryId = (await expenseCategories.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("code").GetString() == "OTHER").GetProperty("id").GetGuid();
        using var createdExpense = await fixture.Client.PostAsJsonAsync("/api/cash-financial/documents", new
        {
            kind = "Expense", categoryId = expenseCategoryId, accountId, businessDate,
            amountText = "12.75", description = "مصروف اختبار مصنف", beneficiary = "مورد خدمة",
            supportingDocumentReference = "SYNTHETIC-EXP-1", idempotencyKey = "r2-expense-document-1", postImmediately = false,
        });
        Assert.True(createdExpense.StatusCode == HttpStatusCode.OK, $"Expense create returned {(int)createdExpense.StatusCode}: {await createdExpense.Content.ReadAsStringAsync()}");
        var draft = await createdExpense.Content.ReadFromJsonAsync<JsonElement>();
        var expenseId = draft.GetProperty("id").GetGuid();
        Assert.Equal("Draft", draft.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, draft.GetProperty("movementId").ValueKind);

        using var postedExpense = await fixture.Client.PostAsync($"/api/cash-financial/documents/{expenseId}/post", content: null);
        Assert.Equal(HttpStatusCode.OK, postedExpense.StatusCode);
        var posted = await postedExpense.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Posted", posted.GetProperty("status").GetString());
        var movementId = posted.GetProperty("movementId").GetGuid();
        using var repeatedPost = await fixture.Client.PostAsync($"/api/cash-financial/documents/{expenseId}/post", content: null);
        Assert.Equal(HttpStatusCode.OK, repeatedPost.StatusCode);
        Assert.Equal(movementId, (await repeatedPost.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("movementId").GetGuid());
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var movement = await db.AccountMovements.SingleAsync(item => item.Id == movementId);
            Assert.Equal(-12.75m, movement.Amount);
            Assert.Equal(1, await db.AccountMovements.CountAsync(item => item.IdempotencyKey == $"financial-document:{expenseId:N}"));
        }
        using var reversedExpense = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/documents/{expenseId}/reverse", new { reason = "سبب عكس اختباري", idempotencyKey = "r2-expense-reversal-1" });
        Assert.Equal(HttpStatusCode.OK, reversedExpense.StatusCode);
        var reversed = await reversedExpense.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Reversed", reversed.GetProperty("status").GetString());
        var reversalId = reversed.GetProperty("reversalMovementId").GetGuid();
        using var repeatedReversal = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/documents/{expenseId}/reverse", new { reason = "سبب عكس اختباري", idempotencyKey = "r2-expense-reversal-1" });
        Assert.Equal(HttpStatusCode.OK, repeatedReversal.StatusCode);
        Assert.Equal(reversalId, (await repeatedReversal.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reversalMovementId").GetGuid());

        using var incomeCategories = await fixture.Client.GetAsync("/api/cash-financial/categories?kind=OtherIncome&search=OPERATING_OTHER&page=1&pageSize=20");
        var incomeCategory = (await incomeCategories.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray().Single(item => item.GetProperty("code").GetString() == "OPERATING_OTHER");
        Assert.True(incomeCategory.GetProperty("isOperatingResult").GetBoolean());
        using var createdIncome = await fixture.Client.PostAsJsonAsync("/api/cash-financial/documents", new
        {
            kind = "OtherIncome", categoryId = incomeCategory.GetProperty("id").GetGuid(), accountId, businessDate,
            amountText = "4.25", description = "دخل تشغيلي آخر موثق", idempotencyKey = "r2-other-income-document-1", postImmediately = false,
        });
        Assert.Equal(HttpStatusCode.OK, createdIncome.StatusCode);
        var incomeId = (await createdIncome.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var postedIncome = await fixture.Client.PostAsync($"/api/cash-financial/documents/{incomeId}/post", content: null);
        Assert.Equal(HttpStatusCode.OK, postedIncome.StatusCode);
        var incomeMovementId = (await postedIncome.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("movementId").GetGuid();

        var previousBusinessDate = businessDate.AddMonths(-1);
        using var priorExpenseResponse = await fixture.Client.PostAsJsonAsync("/api/cash-financial/documents", new
        {
            kind = "Expense", categoryId = expenseCategoryId, accountId, businessDate = previousBusinessDate,
            amountText = "5", description = "مصروف من الشهر السابق", idempotencyKey = "r4-prior-period-expense", postImmediately = false,
        });
        Assert.Equal(HttpStatusCode.OK, priorExpenseResponse.StatusCode);
        var priorExpenseId = (await priorExpenseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var postPriorExpense = await fixture.Client.PostAsync($"/api/cash-financial/documents/{priorExpenseId}/post", content: null);
        Assert.Equal(HttpStatusCode.OK, postPriorExpense.StatusCode);
        using var reversePriorExpense = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/documents/{priorExpenseId}/reverse", new { reason = "عكس في الشهر الحالي", idempotencyKey = "r4-prior-period-expense-reversal" });
        Assert.Equal(HttpStatusCode.OK, reversePriorExpense.StatusCode);

        using var operatingResultResponse = await fixture.Client.GetAsync($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, operatingResultResponse.StatusCode);
        var operatingResult = await operatingResultResponse.Content.ReadFromJsonAsync<JsonElement>();
        var currentPeriod = operatingResult.GetProperty("current");
        Assert.Equal("0", currentPeriod.GetProperty("grossSalesText").GetString());
        Assert.Equal("0", currentPeriod.GetProperty("salesDiscountsText").GetString());
        Assert.Equal("0", currentPeriod.GetProperty("commercialReturnsText").GetString());
        Assert.Equal("-5", currentPeriod.GetProperty("classifiedOperatingExpensesText").GetString());
        Assert.Equal("0", currentPeriod.GetProperty("pharmacyPaymentFeesText").GetString());
        Assert.Equal("4.25", currentPeriod.GetProperty("otherOperatingIncomeText").GetString());
        Assert.True(currentPeriod.GetProperty("operatingResultComplete").GetBoolean());
        Assert.Equal("9.25", currentPeriod.GetProperty("operatingResultText").GetString());
        var previousPeriod = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={previousBusinessDate.Year}&month={previousBusinessDate.Month}&page=1&pageSize=25");
        Assert.Equal("5", previousPeriod.GetProperty("categories").EnumerateArray().Single(x => x.GetProperty("categoryId").GetGuid() == expenseCategoryId).GetProperty("netAmountText").GetString());
        var expenseCategoryDetail = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result/categories/{expenseCategoryId}/details?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        var reversalDetail = expenseCategoryDetail.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("entryKind").GetString() == "Reversal" && x.GetProperty("financialDocumentId").GetString() == priorExpenseId.ToString("N"));
        Assert.Equal("-5", reversalDetail.GetProperty("amountText").GetString());
        Assert.Equal(priorExpenseId.ToString("N"), reversalDetail.GetProperty("financialDocumentId").GetString());
        var laterCategoryPage = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=99&pageSize=1");
        Assert.Empty(laterCategoryPage.GetProperty("categories").EnumerateArray());
        Assert.Equal(2, laterCategoryPage.GetProperty("totalCategoryCount").GetInt32());
        Assert.Equal("-5", laterCategoryPage.GetProperty("current").GetProperty("classifiedOperatingExpensesText").GetString());
        var laterDetailsPage = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result/categories/{expenseCategoryId}/details?year={businessDate.Year}&month={businessDate.Month}&page=99&pageSize=1");
        Assert.Empty(laterDetailsPage.GetProperty("items").EnumerateArray());
        Assert.Equal(3, laterDetailsPage.GetProperty("totalCount").GetInt32());

        using var categoryReportResponse = await fixture.Client.GetAsync($"/api/reports/financial-categories?from={businessDate:yyyy-MM-dd}&to={businessDate:yyyy-MM-dd}&accountId={accountId}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, categoryReportResponse.StatusCode);
        var categoryReport = await categoryReportResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, categoryReport.GetProperty("documentCount").GetInt32());
        Assert.Equal(1, categoryReport.GetProperty("reversedDocumentCount").GetInt32());
        Assert.Equal("17", categoryReport.GetProperty("originalAmountText").GetString());
        Assert.Equal("12.75", categoryReport.GetProperty("reversalAmountText").GetString());
        Assert.Equal("4.25", categoryReport.GetProperty("netAmountText").GetString());
        var expenseCategoryReport = categoryReport.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("categoryId").GetGuid() == expenseCategoryId);
        Assert.Equal("12.75", expenseCategoryReport.GetProperty("originalAmountText").GetString());
        Assert.Equal("12.75", expenseCategoryReport.GetProperty("reversalAmountText").GetString());
        Assert.Equal("0", expenseCategoryReport.GetProperty("netAmountText").GetString());
        using var categoryExport = await fixture.Client.GetAsync($"/api/reports/financial-categories/export.csv?from={businessDate:yyyy-MM-dd}&to={businessDate:yyyy-MM-dd}&accountId={accountId}");
        Assert.Equal(HttpStatusCode.OK, categoryExport.StatusCode);
        Assert.Contains("إجمالي العكس", await categoryExport.Content.ReadAsStringAsync());

        using var contribution = await fixture.Client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId, operation = "OwnerContribution", amountText = "1000", reason = "اختبار مساهمة مالك", idempotencyKey = "r2-owner-contribution" });
        Assert.Equal(HttpStatusCode.OK, contribution.StatusCode);
        using var ownerWithdrawal = await fixture.Client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId, operation = "OwnerWithdrawal", amountText = "100", reason = "اختبار سحب مالك", idempotencyKey = "r2-owner-withdrawal" });
        Assert.Equal(HttpStatusCode.OK, ownerWithdrawal.StatusCode);
        var afterNonOperatingMovements = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/reports/operating-result?year={businessDate.Year}&month={businessDate.Month}&page=1&pageSize=25");
        Assert.Equal("9.25", afterNonOperatingMovements.GetProperty("current").GetProperty("operatingResultText").GetString());
        using var activity = await fixture.Client.GetAsync($"/api/reports/financial-activity?from={businessDate:yyyy-MM-dd}&to={businessDate:yyyy-MM-dd}&accountId={accountId}&page=1&pageSize=100");
        Assert.Equal(HttpStatusCode.OK, activity.StatusCode);
        var activityBody = await activity.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("0", activityBody.GetProperty("expenseText").GetString());
        Assert.Equal("4.25", activityBody.GetProperty("otherIncomeText").GetString());
        Assert.Equal("1000", activityBody.GetProperty("ownerContributionsText").GetString());
        Assert.Equal("100", activityBody.GetProperty("ownerWithdrawalsText").GetString());
        using var ownerCapitalReport = await fixture.Client.GetAsync($"/api/reports/financial-activity?from={businessDate:yyyy-MM-dd}&to={businessDate:yyyy-MM-dd}&accountId={accountId}&movementType=OwnerCapital&page=1&pageSize=100");
        Assert.Equal(HttpStatusCode.OK, ownerCapitalReport.StatusCode);
        var ownerCapital = await ownerCapitalReport.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, ownerCapital.GetProperty("movementCount").GetInt32());
        Assert.Equal("1000", ownerCapital.GetProperty("ownerContributionsText").GetString());
        Assert.Equal("100", ownerCapital.GetProperty("ownerWithdrawalsText").GetString());
        await using (var restrictedReportScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var reader = restrictedReportScope.ServiceProvider.GetRequiredService<PharmaCore.Api.Modules.CashFinancial.Interfaces.ICashFinancialReportingReader>();
            var restrictedView = await reader.ReadActivityAsync(new(businessDate, businessDate, null, accountId, null, null, 1, 100, IncludeOwnerCapital: false));
            Assert.Equal("0", restrictedView.OwnerContributionsText);
            Assert.Equal("0", restrictedView.OwnerWithdrawalsText);
            Assert.DoesNotContain(restrictedView.Items, item => item.MovementType is "OwnerContribution" or "OwnerWithdrawal");
        }

        using var recurring = await fixture.Client.PostAsJsonAsync("/api/cash-financial/recurring-expenses", new
        {
            name = "إيجار دوري اختباري", categoryId = expenseCategoryId, suggestedAccountId = accountId,
            expectedAmountText = "80", cadence = "Monthly", dueDay = businessDate.Day,
            startsOn = businessDate.AddMonths(-1), endsOn = (DateOnly?)null,
        });
        Assert.Equal(HttpStatusCode.OK, recurring.StatusCode);
        var recurringId = (await recurring.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var reminderUrl = $"/api/cash-financial/recurring-expenses/reminders?throughDate={businessDate:yyyy-MM-dd}";
        using var remindersFirst = await fixture.Client.PostAsync(reminderUrl, content: null);
        using var remindersSecond = await fixture.Client.PostAsync(reminderUrl, content: null);
        Assert.Equal(HttpStatusCode.OK, remindersFirst.StatusCode);
        Assert.Equal(HttpStatusCode.OK, remindersSecond.StatusCode);
        var occurrences = (await remindersSecond.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()
            .Where(item => item.GetProperty("definitionId").GetGuid() == recurringId).ToArray();
        Assert.NotEmpty(occurrences);
        Assert.Equal(occurrences.Select(item => item.GetProperty("periodKey").GetString()).Distinct().Count(), occurrences.Length);
        var due = occurrences.First(item => item.GetProperty("status").GetString() == "Due");
        using var draftFromReminder = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/recurring-expenses/reminders/{due.GetProperty("id").GetGuid()}/draft", new { accountId });
        Assert.Equal(HttpStatusCode.OK, draftFromReminder.StatusCode);
        var recurringDraft = await draftFromReminder.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", recurringDraft.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, recurringDraft.GetProperty("movementId").ValueKind);

        await using (var verify = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = verify.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await db.AccountMovements.CountAsync(item => item.Id == movementId));
            Assert.Equal(1, await db.AccountMovements.CountAsync(item => item.Id == reversalId));
            Assert.Equal(1, await db.AccountMovements.CountAsync(item => item.Id == incomeMovementId));
            Assert.Equal(0, await db.AccountMovements.CountAsync(item => item.SourceDocumentId == "FD:" + recurringDraft.GetProperty("id").GetGuid().ToString("N")));
        }
    }

    [Fact]
    public async Task Financial_dashboard_counts_nonzero_inactive_accounts_in_the_total_position()
    {
        await using var fixture = await CreateFixtureAsync();
        var accountId = Guid.NewGuid();
        await using (var setup = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            var now = DateTimeOffset.UtcNow;
            db.FinancialAccounts.Add(new FinancialAccount
            {
                Id = accountId, StoreLocationId = fixture.StoreId, Type = FinancialAccountType.BankAccount,
                Name = "حساب اختبار غير نشط برصيد", Currency = "EGP", IsActive = false,
                CreatedAtUtc = now, UpdatedAtUtc = now, CreatedByUserId = owner.Id,
            });
            db.AccountMovements.Add(new AccountMovement
            {
                Id = Guid.NewGuid(), AccountId = accountId, MovementType = FinancialMovementType.OpeningBalance,
                Amount = 18.25m, AmountText = "18.25", SourceModule = "cash_financial",
                SourceDocumentId = "inactive-account-dashboard-test", IdempotencyKey = "inactive-account-dashboard-test",
                Reason = "رصيد سابق محفوظ للاختبار", BusinessDate = DateOnly.FromDateTime(now.UtcDateTime),
                CreatedAtUtc = now, ActorUserId = owner.Id,
            });
            await db.SaveChangesAsync();
        }

        using var response = await fixture.Client.GetAsync("/api/reports/financial-summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, summary.GetProperty("inactiveAccountsWithBalance").GetInt32());
        Assert.Equal("18.25", summary.GetProperty("confirmedCashBalanceText").GetString());
    }

    [Fact]
    public async Task Cashier_shifts_serialize_opening_track_drawer_movements_and_review_variance_without_posting()
    {
        await using var fixture = await CreateFixtureAsync();
        var accountId = await GetDefaultAccountIdAsync(fixture);
        uint token;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            token = await db.FinancialAccounts.Where(x => x.Id == accountId).Select(x => EF.Property<uint>(x, "xmin")).SingleAsync();
        }
        using var accountUpdate = await fixture.Client.PutAsJsonAsync($"/api/cash-financial/accounts/{accountId}", new { name = "Main drawer", isActive = true, isDefault = true, requireCashierShift = true, concurrencyToken = token });
        Assert.Equal(HttpStatusCode.OK, accountUpdate.StatusCode);

        var openBody = new { accountId, openingCountText = "100" };
        var openResults = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => fixture.Client.PostAsJsonAsync("/api/cash-financial/shifts", openBody)));
        // Owner rule (2026-12-30): opening never blocks work. Opens serialize on
        // the drawer; the second open closes the first shift without a count
        // (visible to the owner) and becomes the one open shift.
        Assert.All(openResults, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        var openedShifts = new List<JsonElement>();
        foreach (var result in openResults) openedShifts.Add(await result.Content.ReadFromJsonAsync<JsonElement>());
        await using (var openScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var openDb = openScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(1, await openDb.CashierShifts.CountAsync(x => x.AccountId == accountId && x.Status == CashierShiftStatus.Open));
            Assert.Equal(1, await openDb.CashierShifts.CountAsync(x => x.AccountId == accountId && x.Status == CashierShiftStatus.ClosedWithoutCount));
        }
        var openShiftId = openedShifts.Select(x => x.GetProperty("id").GetGuid()).ToArray();
        Guid currentOpenId;
        await using (var openScope = fixture.Factory.Services.CreateAsyncScope())
        {
            var openDb = openScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            currentOpenId = await openDb.CashierShifts.Where(x => x.AccountId == accountId && x.Status == CashierShiftStatus.Open).Select(x => x.Id).SingleAsync();
        }
        var shiftResponse = openResults[Array.IndexOf(openShiftId, currentOpenId)];
        foreach (var other in openResults.Where(x => !ReferenceEquals(x, shiftResponse))) other.Dispose();
        using (shiftResponse)
        {
            var shiftId = currentOpenId;
            using var deposit = await fixture.Client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId, operation = "Deposit", amountText = "5", reason = "إيداع أثناء الوردية", idempotencyKey = "r2-shift-deposit" });
            Assert.Equal(HttpStatusCode.OK, deposit.StatusCode);
            using var close = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/shifts/{shiftId}/close", new { countedClosingText = "105", reason = "تقفيل مطابق" });
            Assert.Equal(HttpStatusCode.OK, close.StatusCode);
            var closed = await close.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Closed", closed.GetProperty("status").GetString());
            Assert.Equal("105", closed.GetProperty("expectedClosingText").GetString());
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var movement = await db.AccountMovements.SingleAsync(x => x.IdempotencyKey == "r2-shift-deposit");
            Assert.Equal(shiftId, movement.CashierShiftId);
        }

        using var secondOpen = await fixture.Client.PostAsJsonAsync("/api/cash-financial/shifts", new { accountId, openingCountText = "105" });
        Assert.Equal(HttpStatusCode.OK, secondOpen.StatusCode);
        var secondShiftId = (await secondOpen.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var mismatchClose = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/shifts/{secondShiftId}/close", new { countedClosingText = "103", reason = "فرق جرد" });
        Assert.Equal(HttpStatusCode.OK, mismatchClose.StatusCode);
        var needsReview = await mismatchClose.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Closed", needsReview.GetProperty("status").GetString()); // variance is owner-review information, not a forced gate
        Assert.Equal("-2", needsReview.GetProperty("varianceText").GetString());
        using var review = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/shifts/{secondShiftId}/review", new { reviewNote = "تمت مراجعة الفرق" });
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        var reviewedShift = await review.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Reviewed", reviewedShift.GetProperty("status").GetString());
        var shiftDate = reviewedShift.GetProperty("businessDate").GetString();
        using var shiftReport = await fixture.Client.GetAsync($"/api/reports/financial-shifts?from={shiftDate}&to={shiftDate}&accountId={accountId}&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, shiftReport.StatusCode);
        var reportBody = await shiftReport.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, reportBody.GetProperty("shiftCount").GetInt32()); // includes first shift auto-closed without count
        Assert.Equal(1, reportBody.GetProperty("shortageCount").GetInt32());
        Assert.Equal("2", reportBody.GetProperty("shortageTotalText").GetString());
        using var discrepancyReport = await fixture.Client.GetAsync($"/api/reports/financial-shifts?from={shiftDate}&to={shiftDate}&accountId={accountId}&discrepanciesOnly=true");
        Assert.Equal(1, (await discrepancyReport.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt32());
        using var shiftCsv = await fixture.Client.GetAsync($"/api/reports/financial-shifts/export.csv?from={shiftDate}&to={shiftDate}&accountId={accountId}&discrepanciesOnly=true");
        Assert.Equal(HttpStatusCode.OK, shiftCsv.StatusCode);
        Assert.Contains("حالة الوردية", await shiftCsv.Content.ReadAsStringAsync());
        Guid recipientId;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var cashierRole = await db.Roles.SingleAsync(x => x.Code == "CASHIER");
            var requiredPermissionIds = await db.Permissions.Where(x => x.Code == "cash.shift.open" || x.Code == "cash.shift.close").Select(x => x.Id).ToListAsync();
            var existingPermissionIds = await db.RolePermissions.Where(x => x.RoleId == cashierRole.Id).Select(x => x.PermissionId).ToListAsync();
            db.RolePermissions.AddRange(requiredPermissionIds.Except(existingPermissionIds).Select(permissionId => new RolePermission { RoleId = cashierRole.Id, PermissionId = permissionId, GrantedAtUtc = DateTimeOffset.UtcNow }));
            recipientId = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow;
            db.UserAccounts.Add(new UserAccount { Id = recipientId, Username = "shift-recipient", NormalizedUsername = "SHIFT-RECIPIENT", DisplayName = "كاشير مستلم", CreatedAtUtc = now, UpdatedAtUtc = now });
            db.UserRoles.Add(new UserRole { UserAccountId = recipientId, RoleId = cashierRole.Id, AssignedAtUtc = now });
            await db.SaveChangesAsync();
        }
        using var thirdOpen = await fixture.Client.PostAsJsonAsync("/api/cash-financial/shifts", new { accountId, openingCountText = "105" });
        Assert.Equal(HttpStatusCode.OK, thirdOpen.StatusCode);
        var thirdShiftId = (await thirdOpen.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var eligibleCashiers = await fixture.Client.GetAsync($"/api/cash-financial/shifts/cashiers?accountId={accountId}");
        Assert.Equal(HttpStatusCode.OK, eligibleCashiers.StatusCode);
        Assert.Contains(await eligibleCashiers.Content.ReadFromJsonAsync<JsonElement[]>() ?? [], x => x.GetProperty("userId").GetGuid() == recipientId);
        using var handover = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/shifts/{thirdShiftId}/handover?newCashierUserId={recipientId}", new { countedClosingText = "105", reason = "تسليم عهدة بين الكاشيرين" });
        Assert.Equal(HttpStatusCode.OK, handover.StatusCode);
        var nextShift = await handover.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(recipientId, nextShift.GetProperty("cashierUserId").GetGuid());
        Assert.Equal("105", nextShift.GetProperty("openingCountText").GetString());
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            Assert.Equal(5m, await db.AccountMovements.Where(x => x.AccountId == accountId).SumAsync(x => x.Amount));
            Assert.Equal(5, await db.CashierShifts.CountAsync(x => x.AccountId == accountId)); // includes first shift auto-closed without count
            Assert.Equal(1, await db.CashierShifts.CountAsync(x => x.Id == thirdShiftId && x.Status == CashierShiftStatus.Closed && x.HandedOverToUserId == recipientId));
        }
    }

    [Fact]
    public async Task Manual_cash_movements_are_idempotent_reversible_and_reconciled_without_balance_adjustment()
    {
        await using var fixture = await CreateFixtureAsync();
        using var deposit = await fixture.Client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId = await GetDefaultAccountIdAsync(fixture), operation = "Deposit", amountText = "125.25", reason = "إيداع عهدة", idempotencyKey = "cash-deposit-test" });
        Assert.Equal(HttpStatusCode.OK, deposit.StatusCode);
        var first = await deposit.Content.ReadFromJsonAsync<JsonElement>();
        using var duplicate = await fixture.Client.PostAsJsonAsync("/api/cash-financial/movements", new { accountId = await GetDefaultAccountIdAsync(fixture), operation = "Deposit", amountText = "125.25", reason = "إيداع عهدة", idempotencyKey = "cash-deposit-test" });
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Equal(first.GetProperty("movementIds")[0].GetString(), (await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("movementIds")[0].GetString());
        using var reverse = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/movements/{first.GetProperty("movementIds")[0].GetGuid()}/reverse", new { reason = "إلغاء خطأ إدخال", idempotencyKey = "cash-deposit-reverse" });
        Assert.Equal(HttpStatusCode.OK, reverse.StatusCode);
        using var reconcile = await fixture.Client.PostAsJsonAsync("/api/cash-financial/reconciliations", new { accountId = await GetDefaultAccountIdAsync(fixture), businessDate = DateOnly.FromDateTime(DateTime.UtcNow), countedBalanceText = "0", reason = "مطابقة الاختبار" });
        Assert.Equal(HttpStatusCode.OK, reconcile.StatusCode);
        var accountId = await GetDefaultAccountIdAsync(fixture); await using var scope = fixture.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(2, await db.AccountMovements.CountAsync(x => x.IdempotencyKey.StartsWith("cash-deposit-test") || x.IdempotencyKey.StartsWith("cash-deposit-reverse")));
        Assert.Equal(0m, await db.AccountMovements.Where(x => x.AccountId == accountId).SumAsync(x => x.Amount));
        Assert.Equal(0m, (await db.CashBalanceReconciliations.SingleAsync()).Variance);
        var posted = await db.AccountMovements.SingleAsync(x => x.IdempotencyKey == "cash-deposit-test"); posted.Reason = "تعديل ممنوع";
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Supplier_payments_and_refunds_update_only_the_allocated_statement_balance()
    {
        await using var fixture = await CreateFixtureAsync(); var supplierId = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>(); var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            db.Suppliers.Add(new Supplier { Id = supplierId, Code = "SUP-FIN-" + supplierId.ToString("N")[..10], NameAr = "مورد اختبار مالي", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now });
            db.SupplierPayables.AddRange(new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplierId, SourceDocumentId = "PURCHASE-TEST", OriginalAmount = 100m, OutstandingAmount = 100m, OriginalAmountText = "100", OutstandingAmountText = "100", IdempotencyKey = "test-payable-invoice", BusinessDate = DateOnly.FromDateTime(now.UtcDateTime), CreatedAtUtc = now, UpdatedAtUtc = now }, new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplierId, SourceDocumentId = "RETURN-TEST", OriginalAmount = 0m, OutstandingAmount = -12m, OriginalAmountText = "0", OutstandingAmountText = "-12", IdempotencyKey = "test-payable-credit", BusinessDate = DateOnly.FromDateTime(now.UtcDateTime), CreatedAtUtc = now, UpdatedAtUtc = now });
            await db.SaveChangesAsync();
        }
        using var payment = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/suppliers/{supplierId}/payments", new { storeLocationId = fixture.StoreId, method = "CashDrawer", accountId = await GetDefaultAccountIdAsync(fixture), amountText = "25", idempotencyKey = "supplier-payment-test" }); Assert.Equal(HttpStatusCode.OK, payment.StatusCode);
        using var repeat = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/suppliers/{supplierId}/payments", new { storeLocationId = fixture.StoreId, method = "CashDrawer", accountId = await GetDefaultAccountIdAsync(fixture), amountText = "25", idempotencyKey = "supplier-payment-test" }); Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        using var refund = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/suppliers/{supplierId}/refunds", new { storeLocationId = fixture.StoreId, method = "CashDrawer", accountId = await GetDefaultAccountIdAsync(fixture), amountText = "5", idempotencyKey = "supplier-refund-test" }); Assert.Equal(HttpStatusCode.OK, refund.StatusCode);
        var paymentBody = await payment.Content.ReadFromJsonAsync<JsonElement>(); var paymentMovementId = paymentBody.GetProperty("movementId").GetGuid();
        using var reverse = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/supplier-payments/{paymentMovementId}/reverse", new { reason = "تصحيح دفعة اختبارية", idempotencyKey = "supplier-payment-reversal-test" }); Assert.Equal(HttpStatusCode.OK, reverse.StatusCode);
        using var reverseRepeat = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/supplier-payments/{paymentMovementId}/reverse", new { reason = "تصحيح دفعة اختبارية", idempotencyKey = "supplier-payment-reversal-test" }); Assert.Equal(HttpStatusCode.OK, reverseRepeat.StatusCode);
        await using var verify = fixture.Factory.Services.CreateAsyncScope(); var verifyDb = verify.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(100m, await verifyDb.SupplierPayables.Where(x => x.SourceDocumentId == "PURCHASE-TEST").Select(x => x.OutstandingAmount).SingleAsync());
        Assert.Equal(-7m, await verifyDb.SupplierPayables.Where(x => x.SourceDocumentId == "RETURN-TEST").Select(x => x.OutstandingAmount).SingleAsync());
        Assert.Equal(1, await verifyDb.AccountMovements.CountAsync(x => x.IdempotencyKey == "supplier-payment-test"));
        Assert.Equal(1, await verifyDb.AccountMovements.CountAsync(x => x.IdempotencyKey == "supplier-refund-test"));
        Assert.Equal(1, await verifyDb.AccountMovements.CountAsync(x => x.IdempotencyKey == "supplier-payment-reversal-test"));
    }

    [Fact]
    public async Task Opening_balance_distinguishes_verified_zero_and_requires_independent_approval()
    {
        await using var fixture = await CreateFixtureAsync(); var accountId = await GetDefaultAccountIdAsync(fixture);
        var payload = new { targetType = "CashAccount", targetId = accountId, amountText = "0", effectiveDate = DateOnly.FromDateTime(DateTime.UtcNow), reason = "اعتماد رصيد صفر بعد الجرد", idempotencyKey = "zero-opening-test", sourceEvidenceIds = Array.Empty<Guid>() };
        using var response = await fixture.Client.PostAsJsonAsync("/api/cash-financial/opening-balances", payload); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var opening = await response.Content.ReadFromJsonAsync<JsonElement>(); Assert.Equal("PendingApproval", opening.GetProperty("status").GetString());
        using var duplicate = await fixture.Client.PostAsJsonAsync("/api/cash-financial/opening-balances", payload); Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode); Assert.Equal(opening.GetProperty("id").GetGuid(), (await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        using var selfApproval = await fixture.Client.PostAsJsonAsync($"/api/cash-financial/opening-balances/{opening.GetProperty("id").GetGuid()}/review", new { decision = "approve" }); Assert.Equal(HttpStatusCode.Forbidden, selfApproval.StatusCode);
        await using var scope = fixture.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(1, await db.FinancialOpeningBalances.CountAsync(x => x.TargetId == accountId));
        Assert.Equal(0, await db.AccountMovements.CountAsync(x => x.AccountId == accountId));
    }

    [Fact]
    public async Task Financial_account_statement_exports_are_authorized_and_include_statement_totals()
    {
        await using var fixture = await CreateFixtureAsync();
        var accountId = await GetDefaultAccountIdAsync(fixture);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = $"from=2026-01-01&to={today:yyyy-MM-dd}&page=1&pageSize=15";

        using var csv = await fixture.Client.GetAsync($"/api/cash-financial/accounts/{accountId}/statement/export.csv?{query}");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        var csvText = await csv.Content.ReadAsStringAsync();
        Assert.Contains("رصيد أول المدة", csvText);
        Assert.Contains("رصيد آخر المدة", csvText);
        Assert.Contains("تاريخ العمل", csvText);

        using var xlsx = await fixture.Client.GetAsync($"/api/cash-financial/accounts/{accountId}/statement/export.xlsx?{query}");
        Assert.Equal(HttpStatusCode.OK, xlsx.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", xlsx.Content.Headers.ContentType?.MediaType);
        var workbook = await xlsx.Content.ReadAsByteArrayAsync();
        Assert.True(workbook.Length > 1000);
        Assert.Equal((byte)'P', workbook[0]);
        Assert.Equal((byte)'K', workbook[1]);

        using var print = await fixture.Client.GetAsync($"/api/cash-financial/accounts/{accountId}/statement/print?{query}");
        Assert.Equal(HttpStatusCode.OK, print.StatusCode);
        var printStatement = await print.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(accountId, printStatement.GetProperty("accountId").GetGuid());
        Assert.Equal(printStatement.GetProperty("totalCount").GetInt32(), printStatement.GetProperty("items").GetArrayLength());

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var owner = await db.UserAccounts.SingleAsync(x => x.Username == "sales-owner");
            var permission = await db.Permissions.SingleAsync(x => x.Code == "cash.balances.view");
            db.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = owner.Id, PermissionId = permission.Id, IsGranted = false, Reason = "اختبار منع تصدير كشف الحساب", GrantedAtUtc = DateTimeOffset.UtcNow, GrantedByUserId = owner.Id });
            await db.SaveChangesAsync();
        }
        using var denied = await fixture.Client.GetAsync($"/api/cash-financial/accounts/{accountId}/statement/export.csv?{query}");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var printDenied = await fixture.Client.GetAsync($"/api/cash-financial/accounts/{accountId}/statement/print?{query}");
        Assert.Equal(HttpStatusCode.Forbidden, printDenied.StatusCode);
    }

    [Fact]
    public async Task Bulk_customer_and_supplier_lifecycle_updates_are_explicit_audited_and_leave_credit_alone()
    {
        await using var fixture = await CreateFixtureAsync();
        var client = fixture.Client;
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var customerResponse = await client.PostAsJsonAsync("/api/customers", new { code = "C-BULK-" + suffix, nameAr = "عميل مراجعة الحالة", creditEligible = false });
        Assert.Equal(HttpStatusCode.OK, customerResponse.StatusCode);
        var customerId = (await customerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var customerUpdate = await client.PostAsJsonAsync("/api/customers/bulk-lifecycle", new { customerIds = new[] { customerId }, isActive = false, reason = "مراجعة حالة العميل" });
        Assert.Equal(HttpStatusCode.OK, customerUpdate.StatusCode);
        var customer = await client.GetFromJsonAsync<JsonElement>($"/api/customers/{customerId}");
        Assert.False(customer.GetProperty("isActive").GetBoolean());
        Assert.False(customer.GetProperty("creditEligible").GetBoolean());

        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new { code = "S-BULK-" + suffix, nameAr = "مورد مراجعة الحالة" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplierId = (await supplierResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var supplierUpdate = await client.PostAsJsonAsync("/api/suppliers/bulk-lifecycle", new { supplierIds = new[] { supplierId }, lifecycle = "Inactive", reason = "مراجعة اعتماد المورد" });
        Assert.Equal(HttpStatusCode.OK, supplierUpdate.StatusCode);
        var supplier = await client.GetFromJsonAsync<JsonElement>($"/api/suppliers/{supplierId}");
        Assert.Equal("Inactive", supplier.GetProperty("lifecycle").GetString());
        Assert.Equal(0, supplier.GetProperty("associationCount").GetInt32());
    }

    private static async Task<Guid> GetDefaultAccountIdAsync(Fixture fixture)
    { await using var scope = fixture.Factory.Services.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>().FinancialAccounts.Where(x => x.StoreLocationId == fixture.StoreId && x.IsDefault).Select(x => x.Id).SingleAsync(); }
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
    public async Task Competing_cashiers_at_concurrency_levels_1_2_4_8_never_oversell_or_duplicate_postings()
    {
        foreach (var concurrency in new[] { 1, 2, 4, 8 })
        {
            await using var fixture = await CreateFixtureAsync();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var checkoutTask = Task.WhenAll(Enumerable.Range(0, concurrency)
                .Select(index => CheckoutAsync(fixture.Client, fixture, fixture.StockForRace, $"r1d-concurrent-sale-{concurrency}-{index}")));
            Task<HttpResponseMessage[]>? concurrentReadsTask = null;
            if (concurrency == 8)
            {
                var readPaths = new[]
                {
                    "/api/reports/sales-analysis/groups?from=2026-11-18&to=2026-12-17&dimension=BusinessDate&page=1&pageSize=25",
                    "/api/reports/stock-availability/groups?dimension=Unit&page=1&pageSize=25",
                    "/api/reports/inventory-valuation",
                    "/api/reports/cost-of-sales/groups?from=2026-11-18&to=2026-12-17&dimension=Product&page=1&pageSize=25"
                };
                concurrentReadsTask = Task.WhenAll(readPaths.Select(path => fixture.Client.GetAsync(path)));
                await Task.WhenAll(checkoutTask, concurrentReadsTask);
                var readResponses = await concurrentReadsTask;
                Assert.All(readResponses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
                foreach (var response in readResponses) response.Dispose();
            }
            var responses = await checkoutTask;
            timer.Stop();
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Equal(concurrency - 1, responses.Count(response => response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest));
            Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.BadRequest }));

            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForRace);
            Assert.Equal("0", balance.ExactQuantityNumerator);
            Assert.Equal("1", balance.ExactQuantityDenominator);
            Assert.Equal(1, await db.StockMovements.CountAsync(item => item.StockIdentityId == fixture.StockForRace && item.MovementType == StockMovementType.Sale && item.State == StockMovementState.Posted));
            Assert.Equal(1, await db.SaleDocuments.CountAsync(item => item.Status == SaleDocumentStatus.Posted && item.Lines.Any(line => line.StockIdentityId == fixture.StockForRace)));
            Console.WriteLine($"POS_CONCURRENCY level={concurrency} elapsedMs={timer.Elapsed.TotalMilliseconds:F1} successes=1 rejected={concurrency - 1} duplicateMovements=0 oversold=false");
        }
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
        private long longestCommandTicks;
        private string longestCommandSummary = "none";

        public EfCommandCounter() => subscription = DiagnosticListener.AllListeners.Subscribe(this);

        public int Count => Volatile.Read(ref count);
        public double LongestCommandMilliseconds => TimeSpan.FromTicks(Interlocked.Read(ref longestCommandTicks)).TotalMilliseconds;
        public string LongestCommandSummary => longestCommandSummary;

        public void Reset()
        {
            Interlocked.Exchange(ref count, 0);
            Interlocked.Exchange(ref longestCommandTicks, 0);
            longestCommandSummary = "none";
        }

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == "Microsoft.EntityFrameworkCore") value.Subscribe(this);
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key == "Microsoft.EntityFrameworkCore.Database.Command.CommandExecuting") Interlocked.Increment(ref count);
            if (value.Key == "Microsoft.EntityFrameworkCore.Database.Command.CommandExecuted" && value.Value is CommandExecutedEventData data)
            {
                var ticks = data.Duration.Ticks;
                if (ticks > Interlocked.Read(ref longestCommandTicks))
                {
                    Interlocked.Exchange(ref longestCommandTicks, ticks);
                    longestCommandSummary = string.Join(' ', data.Command.CommandText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(12));
                }
            }
        }

        public void Dispose() => subscription.Dispose();
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }

    private sealed record DistinctCheckoutLine(Guid ProductId, Guid UnitId, Guid StockId, Guid PriceId);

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
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE recurring_expense_occurrences, recurring_expense_definitions, financial_documents, cash_balance_reconciliations, financial_opening_balances, supplier_payable_adjustments, supplier_payment_allocations, supplier_payables, sale_checkout_attempts, sale_print_attempts, sale_return_lines, sale_returns, sale_payment_allocations, sale_lines, sale_documents, customer_collection_allocations, account_movements, customer_receivable_adjustments, customer_receivables, financial_accounts, stock_movements, stock_balances, stock_identities, store_locations, product_sale_prices, product_packaging_levels, product_packaging_definitions, product_identifiers, catalog_products, unit_definitions, customers, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IdentityCatalogSeeder>().SeedAsync();
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("sales-owner", "مالك اختبار المبيعات", "Sales1234!"));
        var owner = await db.UserAccounts.SingleAsync(item => item.Username == "sales-owner");
        var credential = await db.UserCredentials.SingleAsync(item => item.UserAccountId == owner.Id);
        credential.MustChangeOnNextLogin = false;

        var now = DateTimeOffset.UtcNow;
        var store = new StoreLocation { Id = Guid.NewGuid(), Code = "SALES-TEST", NameAr = "مخزن اختبار المبيعات", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "قطعة اختبار البيع", Code = "PCS-SALES", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = "صنف اختبار نقطة البيع", Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var packaging = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "MODERN", EffectiveFromUtc = now, CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        packaging.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = packaging.Id, UnitDefinitionId = unit.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true });
        var price = new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = unit.Id, Price = 10m, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = owner.Id, CreatedAtUtc = now };
        var stockA = NewStock(store, product, unit, "sales-stock-a", owner.Id, now);
        var stockB = NewStock(store, product, unit, "sales-stock-b", owner.Id, now);
        var otherStore = new StoreLocation { Id = Guid.NewGuid(), Code = "SALES-OTHER", NameAr = "مخزن اختبار آخر", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var otherStoreStock = NewStock(otherStore, product, unit, "sales-stock-other-store", owner.Id, now);
        var differentProduct = new CatalogProduct { Id = Guid.NewGuid(), NameAr = "صنف آخر لاختبار حدود المخزون", Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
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

    private static async Task<List<DistinctCheckoutLine>> SeedDistinctCheckoutProductsAsync(Fixture fixture, int batches)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var owner = await db.UserAccounts.SingleAsync(item => item.Username == "sales-owner");
        var store = await db.StoreLocations.SingleAsync(item => item.Id == fixture.StoreId);
        var now = DateTimeOffset.UtcNow;
        var units = new[]
        {
            new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة أداء", Code = "PERF-BOX", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now },
            new UnitDefinition { Id = Guid.NewGuid(), NameAr = "شريط أداء", Code = "PERF-STRIP", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now },
            new UnitDefinition { Id = Guid.NewGuid(), NameAr = "قرص أداء", Code = "PERF-TABLET", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now },
        };
        var products = new List<CatalogProduct>();
        var packagings = new List<ProductPackagingDefinition>();
        var prices = new List<ProductSalePrice>();
        var stockIdentities = new List<StockIdentity>();
        var balances = new List<StockBalance>();
        var lines = new List<DistinctCheckoutLine>(batches * 100);
        for (var index = 0; index < batches * 100; index++)
        {
            var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف أداء مميز {index:D4}", NameEn = $"Distinct performance product {index:D4}", Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
            var packaging = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "MODERN", EffectiveFromUtc = now, CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
            for (var level = 0; level < units.Length; level++)
                packaging.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = packaging.Id, UnitDefinitionId = units[level].Id, LevelOrder = level + 1, UnitsPerReferenceUnit = level switch { 0 => 1m, 1 => 3m, _ => 30m }, Sellable = true, Purchasable = true });
            var unit = units[index % units.Length];
            var price = new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = unit.Id, Price = 10m + (index % 5), Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = owner.Id, CreatedAtUtc = now };
            var stock = NewStock(store, product, unit, $"distinct-performance-{index:D4}", owner.Id, now);
            products.Add(product); packagings.Add(packaging); prices.Add(price); stockIdentities.Add(stock.Identity); balances.Add(stock.Balance); lines.Add(new DistinctCheckoutLine(product.Id, unit.Id, stock.Identity.Id, price.Id));
        }
        db.AddRange(units); db.AddRange(products); db.AddRange(packagings); db.AddRange(prices); db.AddRange(stockIdentities); db.AddRange(balances);
        await db.SaveChangesAsync();
        return lines;
    }

    private static async Task<(Guid ExpiredProductId, Guid UnavailableProductId, Guid UnpricedProductId, Guid AmbiguousProductId)> SeedRepresentativeSearchCatalogAsync(Fixture fixture)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var owner = await db.UserAccounts.SingleAsync(item => item.Username == "sales-owner");
        var store = await db.StoreLocations.SingleAsync(item => item.Id == fixture.StoreId);
        var now = DateTimeOffset.UtcNow;
        var units = new[]
        {
            new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة بحث", Code = "SEARCH-BOX", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now },
            new UnitDefinition { Id = Guid.NewGuid(), NameAr = "شريط بحث", Code = "SEARCH-STRIP", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now },
            new UnitDefinition { Id = Guid.NewGuid(), NameAr = "قرص بحث", Code = "SEARCH-TABLET", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now },
        };
        var products = new List<CatalogProduct>();
        var packagings = new List<ProductPackagingDefinition>();
        var prices = new List<ProductSalePrice>();
        var stocks = new List<StockIdentity>();
        var balances = new List<StockBalance>();
        for (var index = 0; index < 2_000; index++)
        {
            var isRepresentative = index < 100;
            var product = new CatalogProduct
            {
                Id = Guid.NewGuid(), NameAr = isRepresentative ? $"صنف قبول بحث {index:D3}" : $"صنف كتالوج موسع {index:D4}",
                NameEn = $"Search acceptance product {index:D4}", Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false,
                UnitEvidenceStatus = isRepresentative ? UnitEvidenceStatus.Approved : UnitEvidenceStatus.Unresolved,
                CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            products.Add(product);
            if (!isRepresentative) continue;

            var packaging = new ProductPackagingDefinition
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved,
                ValidationStatus = PackagingValidationStatus.Valid, Provenance = "MODERN", EffectiveFromUtc = now,
                CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            for (var level = 0; level < units.Length; level++)
                packaging.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = packaging.Id, UnitDefinitionId = units[level].Id, LevelOrder = level + 1, UnitsPerReferenceUnit = level switch { 0 => 1m, 1 => 3m, _ => 30m }, Sellable = true, Purchasable = true });
            packagings.Add(packaging);

            if (index is < 80 or >= 90)
                prices.Add(new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = units[index % units.Length].Id, Price = 12m + index, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = owner.Id, CreatedAtUtc = now });

            var stock = NewStock(store, product, units[index % units.Length], $"search-acceptance-{index:D3}", owner.Id, now);
            if (index is >= 60 and < 70) stock.Identity.ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1));
            if (index is >= 70 and < 80)
            {
                stock.Balance.Status = InventoryStockStatus.EstablishedZero;
                stock.Balance.Quantity = 0m;
                stock.Balance.ExactQuantityNumerator = "0";
            }
            stocks.Add(stock.Identity);
            balances.Add(stock.Balance);
            if (index == 90)
            {
                var duplicate = new ProductIdentifier { Id = Guid.NewGuid(), CatalogProductId = product.Id, Kind = "ProductCode", RawValue = "0000090", NormalizedValue = "0000090", Provenance = "MODERN", ReviewState = "COLLISION", CreatedAtUtc = now, UpdatedAtUtc = now };
                db.ProductIdentifiers.Add(duplicate);
            }
            if (index == 91)
            {
                var duplicate = new ProductIdentifier { Id = Guid.NewGuid(), CatalogProductId = product.Id, Kind = "ProductCode", RawValue = "0000090", NormalizedValue = "0000090", Provenance = "MODERN", ReviewState = "COLLISION", CreatedAtUtc = now, UpdatedAtUtc = now };
                db.ProductIdentifiers.Add(duplicate);
            }
        }

        db.AddRange(units); db.AddRange(products); db.AddRange(packagings); db.AddRange(prices); db.AddRange(stocks); db.AddRange(balances);
        await db.SaveChangesAsync();
        return (products[60].Id, products[70].Id, products[80].Id, products[90].Id);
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

    private static async Task<LockWaitMetrics> SampleLockWaitsUntilCompleteAsync(Fixture fixture, Task operation)
    {
        var samples = new List<int>();
        while (!operation.IsCompleted)
        {
            await Task.Delay(2);
            try
            {
                await using var scope = fixture.Factory.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
                samples.Add(await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'").SingleAsync());
            }
            catch (InvalidOperationException)
            {
                // A completed request can close the sampling scope between the
                // completion check and the query. The measured request result
                // remains authoritative; no synthetic wait value is added.
            }
        }
        await operation;
        samples.Sort();
        if (samples.Count == 0) return new LockWaitMetrics(0, 0, 0);
        return new LockWaitMetrics(samples.Count, samples[samples.Count / 2], samples[(int)Math.Ceiling(samples.Count * 0.95) - 1]);
    }

    private sealed record LockWaitMetrics(int SampleCount, int P50, int P95);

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
