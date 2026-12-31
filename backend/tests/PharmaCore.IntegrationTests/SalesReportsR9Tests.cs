using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R9 sales/returns/discounts/payment-mix/held: dashboard = detail =
/// groups = export for the same period/filters; strip return 45 from a 90 sale;
/// split tender counted once; held excluded; unknown never invented; masking.</summary>
public sealed class SalesReportsR9Tests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }
    private sealed class FakeShortages : IInventoryShortageService
    {
        public Task<InventoryShortagesPage> QueryShortagesAsync(QueryInventoryShortagesRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new InventoryShortagesPage([], 1, 1, 0, 0, 0, DateTimeOffset.UtcNow));
        public Task<MinimumStockResponse> SetMinimumStockAsync(SetMinimumStockRequest r, CancellationToken c = default) => throw new NotImplementedException();
        public Task<MinimumStockResponse?> GetMinimumStockAsync(Guid p, Guid s, CancellationToken c = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<InventoryShortageItem>> QueryShortageSuggestionsAsync(Guid? s = null, CancellationToken c = default) => throw new NotImplementedException();
        public Task<InventoryShortageMutationResponse> CreateShortageAsync(CreateInventoryShortageRequest r, CancellationToken c = default) => throw new NotImplementedException();
        public Task<InventoryShortageMutationResponse> CreatePosShortageAsync(CreateInventoryShortageRequest r, CancellationToken c = default) => throw new NotImplementedException();
        public Task<InventoryShortageItem> ResolveShortageAsync(Guid id, string reason, CancellationToken c = default) => throw new NotImplementedException();
        public Task LinkPurchaseDraftAsync(IReadOnlyList<InventoryShortagePurchaseLinkRequest> links, CancellationToken c = default) => throw new NotImplementedException();
    }
    private sealed class FakeAlerts : IOwnerAlertsService
    {
        public Task<OwnerAlertsResponse> GetAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new OwnerAlertsResponse(new DateOnly(2026, 12, 31), "Africa/Cairo", 0, 0, 0, []));
    }

    private static readonly HashSet<string> FullPermissions = new(StringComparer.Ordinal)
    {
        "reports.operational.view", "inventory.stores.view", "sales.receipt.reprint",
        "reports.financial.view", "cash.balances.view", "cash.summary.view", "cash.payment-fee.manage",
        "customers.financial.view", "customers.view", "employees.list.view", "reports.employee.view",
        "reports.cost.view", "reports.export.standard", "inventory.stock.view",
        "inventory.shortage.view", "reports.owner-alerts.view", "purchases.financial.view", "purchases.view",
    };

    [ExpiryReportFact]
    public async Task R9_reports_reconcile_with_dashboard_groups_and_exports()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 30, 23, 30, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var today = calendar.GetBusinessDate(clock.UtcNow);
        Assert.Equal(new DateOnly(2026, 12, 31), today);
        var now = clock.UtcNow;
        var marker = Guid.NewGuid().ToString("N")[..8];
        var docBase = Random.Shared.Next(1_000_000, 9_000_000);

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن R9 {marker}", Lifecycle = StoreLocationLifecycle.Active, CreatedAtUtc = now, UpdatedAtUtc = now };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة", CreatedAtUtc = now, UpdatedAtUtc = now };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "شريط", CreatedAtUtc = now, UpdatedAtUtc = now };
        var productA = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف ألفا {marker}", CreatedAtUtc = now, UpdatedAtUtc = now };
        var productB = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف بيتا {marker}", CreatedAtUtc = now, UpdatedAtUtc = now };
        var productC = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف جاما {marker}", CreatedAtUtc = now, UpdatedAtUtc = now };
        var customer1 = new Customer { Id = Guid.NewGuid(), Code = $"C1-{marker}", NameAr = $"عميل أول {marker}" };
        var customer2 = new Customer { Id = Guid.NewGuid(), Code = $"C2-{marker}", NameAr = $"عميل تاني {marker}" };
        UserAccount User(string name, decimal? limitPercent = null, decimal? limitAmount = null) => new()
        {
            Id = Guid.NewGuid(), Username = $"{name}-{marker}", NormalizedUsername = $"{name}-{marker}".ToUpperInvariant(),
            DisplayName = $"{name} {marker}", Status = AccountStatus.Active,
            MaxSalesDiscountPercent = limitPercent, MaxSalesDiscountAmount = limitAmount,
            CreatedAtUtc = now, UpdatedAtUtc = now,
        };
        var cashier1 = User("كاشير أول", 5m, 50m);
        var cashier2 = User("كاشير تاني");
        var returnsOnly = User("موظف مرتجعات فقط");
        var instapayAccount = new FinancialAccount
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.InstaPay,
            Name = $"إنستاباي {marker}", Currency = "EGP", IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now,
        };
        db.AddRange(store, box, strip, productA, productB, productC, customer1, customer2,
            cashier1, cashier2, returnsOnly, instapayAccount);

        SaleLine Line(int number, CatalogProduct product, UnitDefinition unit, string qty, decimal unitPrice,
            decimal originalUnitPrice, decimal gross, decimal lineDiscount, decimal allocatedInvoiceDiscount,
            decimal total, bool isOverride = false)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = unit.Id,
                BatchIdentityStatus = BatchIdentityStatus.NotSupplied, StockIdentityKey = Guid.NewGuid().ToString("N"),
                Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now,
            };
            db.Add(identity);
            return new SaleLine
            {
                Id = Guid.NewGuid(), LineNumber = number, CatalogProductId = product.Id, UnitDefinitionId = unit.Id,
                StockIdentityId = identity.Id, PriceId = Guid.NewGuid(), PackagingDefinitionId = Guid.NewGuid(),
                ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = unit.NameAr,
                QuantityText = qty, ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
                UnitPrice = unitPrice, UnitPriceText = unitPrice.ToString("0.####"),
                OriginalUnitPrice = originalUnitPrice, OriginalUnitPriceText = originalUnitPrice.ToString("0.####"),
                GrossAmount = gross, GrossAmountText = gross.ToString("0.####"),
                LineDiscountAmount = lineDiscount, LineDiscountAmountText = lineDiscount.ToString("0.####"),
                AllocatedInvoiceDiscountAmount = allocatedInvoiceDiscount,
                AllocatedInvoiceDiscountAmountText = allocatedInvoiceDiscount.ToString("0.####"),
                IsPriceOverride = isOverride, PriceOverrideReason = isOverride ? "اتفاق مع العميل" : null,
                LineTotal = total, LineTotalText = total.ToString("0.####"),
            };
        }

        SaleDocument Sale(long number, DateTimeOffset postedAt, Guid? customerId, Guid actorId,
            decimal subtotal, decimal lineDiscountTotal, decimal invoiceDiscount, decimal service, decimal total,
            params SaleLine[] lines)
        {
            var sale = new SaleDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = number, StoreLocationId = store.Id, CustomerId = customerId,
                Status = SaleDocumentStatus.Posted, Currency = "EGP", Total = total, TotalText = total.ToString("0.####"),
                Subtotal = subtotal, SubtotalText = subtotal.ToString("0.####"),
                LineDiscountTotal = lineDiscountTotal, LineDiscountTotalText = lineDiscountTotal.ToString("0.####"),
                InvoiceDiscountAmount = invoiceDiscount, InvoiceDiscountAmountText = invoiceDiscount.ToString("0.####"),
                AdditionalChargeTotal = service, AdditionalChargeTotalText = service.ToString("0.####"),
                IdempotencyKey = Guid.NewGuid().ToString("N"), RequestFingerprint = marker, ActorUserId = actorId,
                CreatedAtUtc = postedAt, PostedAtUtc = postedAt, ReceiptSnapshotJson = "{}",
            };
            foreach (var line in lines) { line.SaleDocumentId = sale.Id; sale.Lines.Add(line); }
            db.Add(sale);
            return sale;
        }

        void Pay(SaleDocument sale, int index, string method, decimal amount, Guid? accountId = null,
            decimal customerFee = 0m, decimal pharmacyFee = 0m) =>
            sale.Payments.Add(new SalePaymentAllocation
            {
                Id = Guid.NewGuid(), AllocationIndex = index, Method = method, Amount = amount,
                AmountText = amount.ToString("0.####"), AccountId = accountId,
                FeeAmount = customerFee + pharmacyFee, FeeAmountText = (customerFee + pharmacyFee).ToString("0.####"),
                CustomerFeeAmount = customerFee, CustomerFeeAmountText = customerFee.ToString("0.####"),
                PharmacyFeeAmount = pharmacyFee, PharmacyFeeAmountText = pharmacyFee.ToString("0.####"),
                FeePolicySnapshot = pharmacyFee > 0 ? "Percent" : "None",
            });

        // Sale 1 (Cairo Dec 31 00:30): product 290 after 30 line discount + 30 service = 320, mixed tender.
        var lineA = Line(1, productA, box, "2", 110m, 110m, 220m, 20m, 0m, 200m);
        var lineC = Line(2, productC, strip, "2", 50m, 50m, 100m, 10m, 0m, 90m);
        var sale1 = Sale(docBase + 1, new DateTimeOffset(2026, 12, 30, 22, 30, 0, TimeSpan.Zero),
            customer1.Id, cashier1.Id, 320m, 30m, 0m, 30m, 320m, lineA, lineC);
        Pay(sale1, 0, "CashDrawer", 180m);
        Pay(sale1, 1, "InstaPay", 100m, instapayAccount.Id, customerFee: 5m, pharmacyFee: 3m);
        Pay(sale1, 2, "Credit", 40m);
        // Sale 2: no customer, price override, settled cash.
        var sale2 = Sale(docBase + 2, new DateTimeOffset(2026, 12, 30, 23, 0, 0, TimeSpan.Zero),
            null, cashier2.Id, 30m, 0m, 0m, 0m, 30m,
            Line(1, productA, strip, "3", 10m, 12m, 30m, 0m, 0m, 30m, isOverride: true));
        Pay(sale2, 0, "CashDrawer", 30m);
        // Sale 3: credit only, invoice discount.
        var lineB = Line(1, productB, box, "1", 100m, 100m, 100m, 0m, 10m, 90m);
        var sale3 = Sale(docBase + 3, new DateTimeOffset(2026, 12, 30, 22, 45, 0, TimeSpan.Zero),
            customer2.Id, cashier1.Id, 100m, 0m, 10m, 0m, 90m, lineB);
        Pay(sale3, 0, "Credit", 90m);

        SaleReturn Return(long number, DateTimeOffset at, Guid? originalSaleId, Guid? customerId, Guid actorId,
            string? refundMethod, decimal refund, string reason, params SaleReturnLine[] lines)
        {
            var result = new SaleReturn
            {
                Id = Guid.NewGuid(), DocumentNumber = number, OriginalSaleId = originalSaleId, CustomerId = customerId,
                StoreLocationId = store.Id, Status = SaleReturnStatus.Posted, RefundMethod = refundMethod,
                TotalRefundAmount = refund, IdempotencyKey = Guid.NewGuid().ToString("N"),
                RequestFingerprint = marker, Reason = reason, ActorUserId = actorId, CreatedAtUtc = at,
            };
            foreach (var line in lines) { line.SaleReturnId = result.Id; result.Lines.Add(line); }
            db.Add(result);
            return result;
        }

        // R1: one strip back from the 90 sale line => commercial value exactly 45.
        var returnLine1 = new SaleReturnLine
        {
            Id = Guid.NewGuid(), OriginalSaleLineId = lineC.Id, CatalogProductId = productC.Id, UnitDefinitionId = strip.Id,
            QuantityText = "1", ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
            Disposition = ReturnDisposition.Available, RefundAmountText = "45",
        };
        Return(docBase + 11, new DateTimeOffset(2026, 12, 30, 23, 10, 0, TimeSpan.Zero),
            sale1.Id, customer1.Id, returnsOnly.Id, "CashDrawer", 45m, "العميل غير رأيه", returnLine1);
        // Verified cost reversal of 20 for R1 through its stock movement.
        var costLayer = new InventoryCostLayer
        {
            Id = Guid.NewGuid(), StockIdentityId = lineC.StockIdentityId, SourceDocumentId = marker,
            Status = InventoryCostStatus.Verified, Currency = "EGP", SourceAmount = 20m,
            OriginalValue = 20m, RemainingValue = 20m, OriginalQuantityNumerator = "1",
            RemainingQuantityNumerator = "1", EffectiveAtUtc = now, CreatedAtUtc = now,
        };
        var returnMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = lineC.StockIdentityId, CatalogProductId = productC.Id,
            StoreLocationId = store.Id, UnitDefinitionId = strip.Id, Quantity = 1m,
            ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
            MovementType = StockMovementType.SalesReturn, State = StockMovementState.Posted,
            SourceModule = "Sales", SourceDocumentId = marker, SourceLineId = returnLine1.Id.ToString(),
            IdempotencyKey = Guid.NewGuid().ToString("N"), EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now,
        };
        returnLine1.InventoryMovementId = returnMovement.Id;
        costLayer.SourceStockMovementId = returnMovement.Id;
        db.AddRange(costLayer, returnMovement, new InventoryCostMovement
        {
            Id = Guid.NewGuid(), StockMovementId = returnMovement.Id, StockIdentityId = lineC.StockIdentityId,
            CostLayerId = costLayer.Id, Kind = InventoryCostMovementKind.SaleReturnRestore,
            Status = InventoryCostStatus.Verified, QuantityNumerator = "1", QuantityDenominator = "1",
            Amount = 20m, IdempotencyKey = Guid.NewGuid().ToString("N"), EffectiveAtUtc = now, CreatedAtUtc = now,
        });
        // R2: no original invoice => commercial value unknown, refund becomes customer credit.
        Return(docBase + 12, new DateTimeOffset(2026, 12, 30, 23, 12, 0, TimeSpan.Zero),
            null, customer1.Id, cashier2.Id, "Credit", 30m, "بدون فاتورة",
            new SaleReturnLine
            {
                Id = Guid.NewGuid(), CatalogProductId = productB.Id, UnitDefinitionId = box.Id,
                QuantityText = "1", ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
                Disposition = ReturnDisposition.Quarantine, RefundAmountText = "30",
            });
        // R3: full return of sale 3, refund as customer credit, rejected stock.
        Return(docBase + 13, new DateTimeOffset(2026, 12, 30, 23, 15, 0, TimeSpan.Zero),
            sale3.Id, customer2.Id, cashier1.Id, "CustomerCredit", 90m, "منتهي الصلاحية",
            new SaleReturnLine
            {
                Id = Guid.NewGuid(), OriginalSaleLineId = lineB.Id, CatalogProductId = productB.Id, UnitDefinitionId = box.Id,
                QuantityText = "1", ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
                Disposition = ReturnDisposition.Rejected, RefundAmountText = "90",
            });

        HeldSale Held(DateTimeOffset created, string? price, HeldSaleStatus status = HeldSaleStatus.Held) => new()
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, CustomerId = customer1.Id, Status = status,
            IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedByUserId = cashier1.Id, UpdatedByUserId = cashier1.Id,
            CreatedAtUtc = created, UpdatedAtUtc = created,
            CompletedSaleDocumentId = status == HeldSaleStatus.Completed ? sale2.Id : null,
            CompletedAtUtc = status == HeldSaleStatus.Completed ? now : null,
            CancelledAtUtc = status == HeldSaleStatus.Cancelled ? now : null,
            Lines = [new HeldSaleLine
            {
                Id = Guid.NewGuid(), LineNumber = 1, CatalogProductId = productA.Id, UnitDefinitionId = box.Id,
                ProductNameArSnapshot = productA.NameAr, UnitNameArSnapshot = box.NameAr,
                QuantityText = "2", UnitPriceText = price,
            }],
        };
        db.AddRange(Held(now.AddDays(-3), "40"), Held(now.AddDays(-1), null),
            Held(now.AddHours(-2), "15", HeldSaleStatus.Completed),
            Held(now.AddHours(-1), "15", HeldSaleStatus.Cancelled));

        await db.SaveChangesAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db), new FakeShortages(), new FakeAlerts());

        // Dashboard (R8) is the reference every R9 number must match.
        var dashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(), FullPermissions, CancellationToken.None);
        Assert.Equal("440", dashboard.Sales!.GrossInvoiceValueText);
        Assert.Equal("410", dashboard.Sales.ProductLineValueText);
        Assert.Equal("30", dashboard.Sales.ServiceIncomeText);
        Assert.Equal("40", dashboard.Sales.DiscountsText);
        Assert.Equal("135", dashboard.Sales.ReturnsValueText);
        Assert.Equal(3, dashboard.Sales.ReturnsCount);
        Assert.Equal("", dashboard.Sales.NetSalesText); // unresolved: no final number, reason shown
        Assert.NotNull(dashboard.Sales.NetSalesUnavailableReasonAr);
        Assert.Equal(2, dashboard.Held!.HeldSalesCount);

        var detail = await service.SalesDetailAsync(new SalesDetailRequest(today, today, store.Id, null, null, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal(3, detail.TotalCount);
        Assert.Equal(dashboard.Sales.GrossInvoiceValueText, detail.Totals.GrossInvoiceValueText);
        Assert.Equal(dashboard.Sales.ProductLineValueText, detail.Totals.ProductNetValueText);
        Assert.Equal(dashboard.Sales.ServiceIncomeText, detail.Totals.ServiceIncomeText);
        Assert.Equal(dashboard.Sales.DiscountsText, detail.Totals.DiscountTotalText);
        Assert.Equal(dashboard.Sales.ReturnsValueText, detail.Totals.PeriodCommercialReturnsText);
        Assert.Null(detail.Totals.NetSalesPeriodBasisText);
        Assert.Equal(1, detail.Totals.PeriodUnresolvedReturnCount);
        Assert.Equal("450", detail.Totals.GrossProductValueText);
        Assert.Equal("30", detail.Totals.LineDiscountText);
        Assert.Equal("10", detail.Totals.InvoiceDiscountText);
        Assert.Equal("310", detail.Totals.SettledNowAmountText);
        Assert.Equal("130", detail.Totals.CreditAmountText);
        Assert.Equal(1, detail.Totals.SettledInvoiceCount);
        Assert.Equal(1, detail.Totals.CreditInvoiceCount);
        Assert.Equal(1, detail.Totals.MixedInvoiceCount);
        Assert.Equal("135", detail.Totals.ReturnsAgainstFilteredInvoicesText);
        Assert.Equal(440m, detail.ByHour.Sum(x => decimal.Parse(x.InvoiceTotalText)));
        Assert.Equal(440m, detail.ByDayOfWeek.Sum(x => decimal.Parse(x.InvoiceTotalText)));
        var mixed = detail.Items.Single(x => x.Id == sale1.Id);
        Assert.Equal("mixed", mixed.SettlementKind);
        Assert.Equal(3, mixed.Payments!.Count);
        Assert.Equal("45", mixed.ReturnsAgainstInvoiceText);
        Assert.Equal("275", mixed.NetAfterReturnsAgainstInvoiceText);
        // Newest first with stable tie-break.
        Assert.Equal(sale2.Id, detail.Items[0].Id);

        // Gross - period returns = net when the filter applies to returns too.
        var cashierDetail = await service.SalesDetailAsync(new SalesDetailRequest(today, today, store.Id, null, cashier1.Id, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal("410", cashierDetail.Totals.GrossInvoiceValueText);
        Assert.Equal("90", cashierDetail.Totals.PeriodCommercialReturnsText);
        Assert.Equal("320", cashierDetail.Totals.NetSalesPeriodBasisText);

        var returns = await service.SalesReturnsAsync(new SalesReturnsRequest(today, today, store.Id, null, null, null, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal(3, returns.TotalCount);
        Assert.Equal(2, returns.Totals.WithInvoiceCount);
        Assert.Equal(1, returns.Totals.WithoutInvoiceCount);
        Assert.Equal("135", returns.Totals.KnownCommercialValueText);
        Assert.Equal(1, returns.Totals.UnknownCommercialLineCount);
        Assert.Equal("165", returns.Totals.RefundAmountText);
        Assert.Equal("45", returns.Totals.CashRefundAmountText);
        Assert.Equal("120", returns.Totals.CustomerCreditAmountText);
        Assert.Equal("20", returns.Totals.KnownCostReversalText);
        Assert.Equal(1, returns.Totals.UnknownCostLineCount);
        var stripReturn = returns.Items.Single(x => x.DocumentNumber == docBase + 11);
        Assert.Equal("45", stripReturn.CommercialValueText); // 1 strip from a 90 line
        Assert.Equal("20", stripReturn.CostReversalText);
        Assert.Equal(returnsOnly.Id, stripReturn.EmployeeUserId);
        var noInvoice = returns.Items.Single(x => x.DocumentNumber == docBase + 12);
        Assert.Null(noInvoice.CommercialValueText); // unknown, never invented
        Assert.Equal("30", noInvoice.CustomerCreditAmountText);

        // Returns-only employee appears in employee performance too.
        var employees = await service.EmployeePerformanceAsync(today, today, CancellationToken.None);
        Assert.Contains(employees, x => x.UserId == returnsOnly.Id && x.SalesCount == 0 && x.ReturnsCount == 1);
        var employeeOptions = await service.EmployeeOptionsAsync(null, returnsOnly.Id, 20, CancellationToken.None);
        Assert.Equal(returnsOnly.Id, employeeOptions[0].UserId); // selected actor first, even with no sales

        var discounts = await service.SalesDiscountsAsync(new SalesDiscountsRequest(today, today, store.Id, null, null, "actor", null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal("40", discounts.Totals.DiscountTotalText);
        Assert.Equal("30", discounts.Totals.LineDiscountText);
        Assert.Equal("10", discounts.Totals.InvoiceDiscountText);
        Assert.Equal(1, discounts.Totals.PriceOverrideCount);
        Assert.Equal("6", discounts.Totals.PriceOverrideDeltaText);
        var cashier1Group = discounts.Items.Single(x => x.Key == cashier1.Id.ToString());
        Assert.Equal("40", cashier1Group.DiscountTotalText);
        Assert.Equal("10", cashier1Group.MaxInvoiceDiscountPercentText);
        Assert.Equal("5", cashier1Group.CurrentLimitPercentText);
        Assert.Equal(2, cashier1Group.InvoicesOverCurrentLimit);
        var drill = await service.SalesDiscountLinesAsync(new SalesDiscountsRequest(today, today, store.Id, null, null, "actor", null, null, null),
            cashier1.Id.ToString(), FullPermissions, CancellationToken.None);
        Assert.Equal(3, drill.TotalCount);
        Assert.Equal("40", drill.DiscountTotalText);
        foreach (var groupBy in new[] { "product", "customer", "invoice" })
        {
            var grouped = await service.SalesDiscountsAsync(new SalesDiscountsRequest(today, today, store.Id, null, null, groupBy, null, null, null), FullPermissions, CancellationToken.None);
            Assert.Equal(discounts.Totals.DiscountTotalText, grouped.Totals.DiscountTotalText);
            Assert.Equal(grouped.Totals.DiscountTotalText,
                grouped.Items.Sum(x => decimal.Parse(x.DiscountTotalText)).ToString("0.####"));
        }

        var mix = await service.PaymentMixAsync(new PaymentMixRequest(today, today, store.Id, null, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal("440", mix.Totals.GrossAllocationText); // split tender once
        Assert.Equal("440", mix.Totals.FilteredInvoiceTotalText);
        Assert.Equal("0", mix.Totals.AllocationMinusInvoiceTotalText);
        Assert.Equal("5", mix.Totals.CustomerFeeText);
        Assert.Equal("3", mix.Totals.PharmacyFeeText);
        Assert.Equal("442", mix.Totals.NetSettledText);
        Assert.Equal("165", mix.Totals.RefundsByMethodText);
        Assert.Equal("277", mix.Totals.NetAfterRefundsText);
        Assert.Equal("210", mix.Items.Single(x => x.Method == "CashDrawer").GrossAllocationText);
        Assert.Equal("45", mix.Items.Single(x => x.Method == "CashDrawer").RefundsByMethodText);
        Assert.Equal("102", mix.Items.Single(x => x.Method == "InstaPay").NetSettledText);

        var held = await service.HeldSalesAsync(new HeldSalesRequest(null, null, store.Id, null, null, "held", null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal(2, held.TotalCount);
        Assert.Equal("80", held.Totals.HeldKnownValueText);
        Assert.Equal(1, held.Totals.HeldUnknownValueCount);
        Assert.Equal(3, held.Totals.OldestHeldAgeDays);
        var heldAll = await service.HeldSalesAsync(new HeldSalesRequest(today.AddDays(-7), today, store.Id, null, null, "all", null, null, null), FullPermissions, CancellationToken.None);
        Assert.Equal(4, heldAll.Totals.CreatedInPeriodCount);
        Assert.Equal(1, heldAll.Totals.CompletedFromPeriodCount);
        Assert.Equal(1, heldAll.Totals.CancelledFromPeriodCount);
        Assert.Equal("25", heldAll.Totals.ConversionPercentText);
        Assert.Contains(heldAll.Items, x => x.CompletedInvoiceNumber == docBase + 2);

        // Exports carry the same totals, period, filters, generated time and count.
        var detailCsv = await service.ExportSalesDetailCsvAsync(new SalesDetailRequest(today, today, store.Id, null, null, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.Contains("إجمالي النتائج المطابقة", detailCsv);
        Assert.Contains("\"440\"", detailCsv);
        Assert.Contains(today.ToString("yyyy-MM-dd"), detailCsv);
        Assert.Equal(5, detailCsv.Split("\r\n").Length); // header + 3 invoices + totals
        var returnsCsv = await service.ExportSalesReturnsCsvAsync(new SalesReturnsRequest(today, today, store.Id, null, null, null, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.Contains("\"135\"", returnsCsv);
        Assert.Contains("غير محسومة", returnsCsv);
        var mixPdf = await service.ExportPaymentMixPdfAsync(new PaymentMixRequest(today, today, store.Id, null, null, null, null, null, null, null), FullPermissions, CancellationToken.None);
        Assert.True(mixPdf.Length > 1000);
        // Sensitive data is absent (not zero) without its permission, in rows and totals.
        var limited = new HashSet<string>(StringComparer.Ordinal)
            { "reports.operational.view", "sales.receipt.reprint", "inventory.stores.view" };
        var maskedDetail = await service.SalesDetailAsync(new SalesDetailRequest(today, today, store.Id, null, null, null, null, null, null, null, null), limited, CancellationToken.None);
        Assert.All(maskedDetail.Items, x => Assert.Null(x.CustomerNameAr));
        Assert.All(maskedDetail.Items, x => Assert.Null(x.EmployeeName));
        Assert.All(maskedDetail.Items, x => Assert.Null(x.Payments));
        var maskedReturns = await service.SalesReturnsAsync(new SalesReturnsRequest(today, today, store.Id, null, null, null, null, null, null, null, null, null), limited, CancellationToken.None);
        Assert.Null(maskedReturns.Totals.RefundAmountText);
        Assert.Null(maskedReturns.Totals.KnownCostReversalText);
        Assert.Equal("135", maskedReturns.Totals.KnownCommercialValueText);
        var maskedCsv = await service.ExportSalesReturnsCsvAsync(new SalesReturnsRequest(today, today, store.Id, null, null, null, null, null, null, null, null, null), limited, CancellationToken.None);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);
        Assert.DoesNotContain("\"165\"", maskedCsv);

        // Registry parity for the touched reports.
        var catalog = await service.CatalogAsync(FullPermissions, CancellationToken.None);
        foreach (var id in new[] { "sales.detail", "sales.returns", "sales.payment-mix", "sales.held", "sales.discounts-overrides" })
        {
            var definition = Assert.Single(catalog, x => x.Id == id);
            Assert.Contains("PDF", definition.SupportedExports);
            Assert.Contains("PRINT", definition.SupportedExports);
        }
    }
}
