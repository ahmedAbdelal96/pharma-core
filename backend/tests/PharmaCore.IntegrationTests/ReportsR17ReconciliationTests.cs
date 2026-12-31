using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R17 cross-report reconciliation: same fixture, same Africa/Cairo
/// period — dashboard = sales/returns/customers/suppliers/purchases/stock/
/// expiry/shortages/cash/profit/operating/employee detail totals, groups =
/// detail = export, statement identities, split tender, held, reversal,
/// service income, mixed units and unknown never zero.</summary>
public sealed class ReportsR17ReconciliationTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }
    private sealed class FakeShortages : IInventoryShortageService
    {
        public Task<InventoryShortagesPage> QueryShortagesAsync(QueryInventoryShortagesRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new InventoryShortagesPage([], 1, 1, 3, 2, 1, DateTimeOffset.UtcNow));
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
            => Task.FromResult(new OwnerAlertsResponse(new DateOnly(2026, 12, 31), "Africa/Cairo", 4, 1, 3, []));
    }

    private static readonly HashSet<string> FullPermissions = new(StringComparer.Ordinal)
    {
        "reports.operational.view", "inventory.stores.view", "sales.receipt.reprint",
        "reports.financial.view", "cash.balances.view", "cash.summary.view",
        "customers.financial.view", "customers.view", "purchases.financial.view", "purchases.view",
        "inventory.stock.view", "inventory.shortage.view", "reports.owner-alerts.view", "reports.export.standard",
        "reports.export.sensitive", "reports.cost.view", "reports.employee.view", "employees.list.view",
        "employees.salary.view", "suppliers.view", "products.catalog.view", "cash.owner-capital.manage",
        "cash.payment-fee.manage", "identity.audit.view", "duplicates.review", "customers.contact.view",
    };

    [ExpiryReportFact]
    public async Task Dashboard_detail_groups_and_exports_reconcile_on_one_fixture()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        // 2026-12-30 23:30 UTC is already 2026-12-31 in Africa/Cairo.
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 30, 23, 30, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var today = calendar.GetBusinessDate(clock.UtcNow);
        Assert.Equal(new DateOnly(2026, 12, 31), today);
        var now = clock.UtcNow;
        var marker = Guid.NewGuid().ToString("N")[..8];
        var docBase = Random.Shared.Next(1_000_000, 9_000_000);

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن R8 {marker}", Lifecycle = StoreLocationLifecycle.Active, CreatedAtUtc = now, UpdatedAtUtc = now };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة", CreatedAtUtc = now, UpdatedAtUtc = now };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "شريط", CreatedAtUtc = now, UpdatedAtUtc = now };
        var productA = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف ألفا {marker}", IsExpiryTracked = true, CreatedAtUtc = now, UpdatedAtUtc = now };
        var productB = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف بيتا {marker}", IsExpiryTracked = true, CreatedAtUtc = now, UpdatedAtUtc = now };
        var customer1 = new Customer { Id = Guid.NewGuid(), Code = $"C1-{marker}", NameAr = $"عميل دفع زيادة {marker}" };
        var customer2 = new Customer { Id = Guid.NewGuid(), Code = $"C2-{marker}", NameAr = $"عميل عليه {marker}" };
        var supplier1 = new Supplier { Id = Guid.NewGuid(), Code = $"S1-{marker}", NameAr = $"مورد علينا {marker}", CreatedAtUtc = now, UpdatedAtUtc = now };
        var supplier2 = new Supplier { Id = Guid.NewGuid(), Code = $"S2-{marker}", NameAr = $"مورد لنا {marker}", CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(store, box, strip, productA, productB, customer1, customer2, supplier1, supplier2);

        SaleDocument Sale(long number, DateTimeOffset postedAt, decimal total, decimal service, params SaleLine[] lines)
        {
            var sale = new SaleDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = number, StoreLocationId = store.Id, CustomerId = customer1.Id,
                Status = SaleDocumentStatus.Posted, Currency = "EGP", Total = total, TotalText = total.ToString("0.####"),
                Subtotal = lines.Sum(x => x.GrossAmount), SubtotalText = lines.Sum(x => x.GrossAmount).ToString("0.####"),
                AdditionalChargeTotal = service, AdditionalChargeTotalText = service.ToString("0.####"),
                IdempotencyKey = Guid.NewGuid().ToString("N"), RequestFingerprint = marker,
                CreatedAtUtc = postedAt, PostedAtUtc = postedAt, ReceiptSnapshotJson = "{}",
            };
            foreach (var line in lines) { line.SaleDocumentId = sale.Id; sale.Lines.Add(line); }
            db.Add(sale);
            return sale;
        }
        SaleLine Line(int number, CatalogProduct product, UnitDefinition unit, string qty, decimal gross, decimal total)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = unit.Id,
                BatchIdentityStatus = BatchIdentityStatus.NotSupplied, StockIdentityKey = Guid.NewGuid().ToString("N"),
                Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now,
            };
            db.Add(identity);
            return new()
            {
            Id = Guid.NewGuid(), LineNumber = number, CatalogProductId = product.Id, UnitDefinitionId = unit.Id,
            StockIdentityId = identity.Id, PriceId = Guid.NewGuid(), PackagingDefinitionId = Guid.NewGuid(),
            ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = unit.NameAr,
            QuantityText = qty, ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
            UnitPrice = gross, UnitPriceText = gross.ToString("0.####"), OriginalUnitPrice = gross, OriginalUnitPriceText = gross.ToString("0.####"),
            GrossAmount = gross, GrossAmountText = gross.ToString("0.####"),
            LineTotal = total, LineTotalText = total.ToString("0.####"),
            };
        }

        // Today (Cairo): sale 1 = product 250 after 20 discount + 30 service = 280, split tender 180+100.
        var lineA = Line(1, productA, box, "2", 220m, 200m);
        var sale1 = Sale(docBase + 1, new DateTimeOffset(2026, 12, 30, 22, 30, 0, TimeSpan.Zero), 280m, 30m,
            lineA, Line(2, productB, strip, "5", 50m, 50m));
        sale1.Payments.Add(new SalePaymentAllocation { Id = Guid.NewGuid(), AllocationIndex = 0, Method = "CashDrawer", Amount = 180m, AmountText = "180" });
        sale1.Payments.Add(new SalePaymentAllocation { Id = Guid.NewGuid(), AllocationIndex = 1, Method = "InstaPay", Amount = 100m, AmountText = "100" });
        // Today sale 2 (newer): same product, different unit — never summed with boxes.
        var sale2 = Sale(docBase + 2, new DateTimeOffset(2026, 12, 30, 23, 0, 0, TimeSpan.Zero), 30m, 0m,
            Line(1, productA, strip, "3", 30m, 30m));
        // Yesterday (Cairo Dec 30): 100.
        Sale(docBase + 3, new DateTimeOffset(2026, 12, 29, 22, 30, 0, TimeSpan.Zero), 100m, 0m,
            Line(1, productB, box, "1", 100m, 100m));

        // Return today: 1 of 2 boxes of line A => commercial value 100.
        var saleReturn = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = docBase + 11, OriginalSaleId = sale1.Id, CustomerId = customer1.Id,
            StoreLocationId = store.Id, Status = SaleReturnStatus.Posted, TotalRefundAmount = 90m,
            IdempotencyKey = Guid.NewGuid().ToString("N"), RequestFingerprint = marker, Reason = "اختبار",
            CreatedAtUtc = new DateTimeOffset(2026, 12, 30, 23, 10, 0, TimeSpan.Zero),
        };
        saleReturn.Lines.Add(new SaleReturnLine
        {
            Id = Guid.NewGuid(), OriginalSaleLineId = lineA.Id, CatalogProductId = productA.Id, UnitDefinitionId = box.Id,
            QuantityText = "1", ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
            Disposition = ReturnDisposition.Available, RefundAmountText = "90",
        });
        db.Add(saleReturn);

        // Held sales: one known (2 x 40 = 80, 3 days old), one unknown price.
        HeldSale Held(DateTimeOffset created, string? price) => new()
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Status = HeldSaleStatus.Held,
            IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedByUserId = Guid.NewGuid(), UpdatedByUserId = Guid.NewGuid(),
            CreatedAtUtc = created, UpdatedAtUtc = created,
            Lines = [new HeldSaleLine
            {
                Id = Guid.NewGuid(), LineNumber = 1, CatalogProductId = productA.Id, UnitDefinitionId = box.Id,
                ProductNameArSnapshot = productA.NameAr, UnitNameArSnapshot = box.NameAr,
                QuantityText = "2", UnitPriceText = price,
            }],
        };
        db.AddRange(Held(now.AddDays(-3), "40"), Held(now.AddDays(-1), null));

        // Purchases: posted by invoice date today 900; held 400 excluded; one posting-failed.
        db.AddRange(
            new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier1.Id, StoreLocationId = store.Id, InvoiceNumber = $"P-{marker}-1", InvoiceDate = today, Status = PurchaseDocumentStatus.Posted, GrandTotal = 900m, IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now, PostedAtUtc = now },
            new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier1.Id, StoreLocationId = store.Id, InvoiceNumber = $"P-{marker}-2", InvoiceDate = today, Status = PurchaseDocumentStatus.Held, GrandTotal = 400m, IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now.AddDays(-2), UpdatedAtUtc = now, HeldAtUtc = now.AddDays(-2) },
            new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier2.Id, StoreLocationId = store.Id, InvoiceNumber = $"P-{marker}-3", InvoiceDate = today, Status = PurchaseDocumentStatus.PostingFailed, GrandTotal = 10m, IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now });

        // Cash: drawer + instapay active EGP; inactive safe EGP exception; USD bank separate.
        FinancialAccount Account(FinancialAccountType type, string currency, bool active) => new()
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = type, Name = $"{type} {marker}",
            Currency = currency, IsActive = active, CreatedAtUtc = now, UpdatedAtUtc = now,
        };
        var drawer = Account(FinancialAccountType.CashDrawer, "EGP", true);
        var instapay = Account(FinancialAccountType.InstaPay, "EGP", true);
        var inactiveSafe = Account(FinancialAccountType.Safe, "EGP", false);
        var usdBank = Account(FinancialAccountType.BankAccount, "USD", true);
        db.AddRange(drawer, instapay, inactiveSafe, usdBank);
        AccountMovement Movement(FinancialAccount account, FinancialMovementType type, decimal amount, DateOnly? businessDate, Guid? reverses = null) => new()
        {
            Id = Guid.NewGuid(), AccountId = account.Id, MovementType = type, Amount = amount,
            AmountText = amount.ToString("0.####"), SourceModule = "test", SourceDocumentId = marker,
            IdempotencyKey = Guid.NewGuid().ToString("N"), BusinessDate = businessDate,
            ReversesMovementId = reverses, CreatedAtUtc = now,
        };
        var collection = Movement(drawer, FinancialMovementType.CustomerCollection, 1500m, today);
        collection.SourceDocumentId = $"CUSTOMER:{customer1.Id}";
        db.AddRange(
            Movement(drawer, FinancialMovementType.SaleTender, 180m, today),
            Movement(instapay, FinancialMovementType.SaleTender, 100m, today),
            collection,
            Movement(drawer, FinancialMovementType.Reversal, -200m, today, collection.Id),
            Movement(drawer, FinancialMovementType.CustomerCollection, 70m, null),
            Movement(inactiveSafe, FinancialMovementType.OpeningBalance, 999m, today),
            Movement(usdBank, FinancialMovementType.OpeningBalance, 50m, today));

        // Supplier overpayment creating لنا credit of 250 (event-backed).
        var supplierCreditMovement = Movement(drawer, FinancialMovementType.SupplierPayment, -250m, today);
        supplierCreditMovement.SourceDocumentId = $"SUPPLIER:{supplier2.Id}";
        db.Add(supplierCreditMovement);

        // Parties: customer1 owed 1000 paid 1500 => له 500; customer2 عليه 300.
        var receivable1 = new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = customer1.Id, SourceDocumentId = marker, OriginalAmount = 1000m, OutstandingAmount = 0m, OriginalAmountText = "1000", OutstandingAmountText = "0", IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(receivable1,
            // The collection allocation is the event that zeroes the receivable;
            // without it lots-as-of and outstanding would legitimately differ.
            new CustomerCollectionAllocation { Id = Guid.NewGuid(), AccountMovementId = collection.Id, CustomerReceivableId = receivable1.Id, Amount = 1000m, AmountText = "1000", CreatedAtUtc = now },
            new CustomerCreditEntry { Id = Guid.NewGuid(), CustomerId = customer1.Id, OriginalAmount = 500m, RemainingAmount = 500m, OriginalAmountText = "500", RemainingAmountText = "500", SourceModule = "test", SourceDocumentId = marker, IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now },
            new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = customer2.Id, SourceDocumentId = marker, OriginalAmount = 300m, OutstandingAmount = 300m, OriginalAmountText = "300", OutstandingAmountText = "300", IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now },
            new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplier1.Id, SourceDocumentId = marker, OriginalAmount = 700m, OutstandingAmount = 700m, OriginalAmountText = "700", OutstandingAmountText = "700", IdempotencyKey = Guid.NewGuid().ToString("N"), BusinessDate = today, CreatedAtUtc = now, UpdatedAtUtc = now },
            new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplier2.Id, SourceDocumentId = $"SUPPLIER-CREDIT:{supplierCreditMovement.Id:N}", OriginalAmount = 0m, OutstandingAmount = -250m, OriginalAmountText = "0", OutstandingAmountText = "-250", IdempotencyKey = Guid.NewGuid().ToString("N"), BusinessDate = today, CreatedAtUtc = now, UpdatedAtUtc = now });

        // Expiry stock: expired / near (90d, inside 180 horizon) / unknown.
        void Stock(DateOnly? expiry)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = productA.Id, StoreLocationId = store.Id, UnitDefinitionId = box.Id,
                ExpiryDate = expiry, BatchIdentityStatus = expiry.HasValue ? BatchIdentityStatus.ExpiryOnly : BatchIdentityStatus.NotSupplied,
                StockIdentityKey = Guid.NewGuid().ToString("N"), Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now,
            };
            db.AddRange(identity, new StockBalance
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = 4m,
                ExactQuantityNumerator = "4", ExactQuantityDenominator = "1",
                Status = InventoryStockStatus.Available, EvidenceSource = "MODERN", UpdatedAtUtc = now,
            });
        }
        Stock(today.AddDays(-5)); Stock(today.AddDays(90)); Stock(null);

        try { await db.SaveChangesAsync(); } catch (Exception ex) { throw new InvalidOperationException(ex.InnerException?.Message ?? ex.Message, ex); }

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db), new FakeShortages(), new FakeAlerts());

        var ct = CancellationToken.None;
        var dashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(), FullPermissions, ct);
        Assert.Equal(today, dashboard.From); Assert.Equal(today, dashboard.To);
        Assert.Equal("310", dashboard.Sales!.GrossInvoiceValueText); // split tender once, held excluded
        Assert.Equal("100", dashboard.Sales.ReturnsValueText);
        Assert.Equal("210", dashboard.Sales.NetSalesText);
        Assert.Equal("1300", dashboard.Collections!.AmountText); // reversal netted
        Assert.Equal("900", dashboard.Purchases!.PostedInvoiceValueText); // held/failed excluded

        // Sales: analysis = detail = groups = export, same period/store.
        var analysis = await service.SalesAnalysisAsync(
            new SalesAnalysisRequest(today, today, store.Id, null, null, null, null, 1, 25), ct, includeCustomerDetails: true);
        Assert.Equal(dashboard.Sales.GrossInvoiceValueText, analysis.TotalValueText);
        var detail = await service.SalesDetailAsync(
            new SalesDetailRequest(today, today, store.Id, null, null, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(2, detail.Totals.InvoiceCount);
        Assert.Equal(dashboard.Sales.GrossInvoiceValueText, detail.Totals.GrossInvoiceValueText);
        Assert.Equal(dashboard.Sales.ProductLineValueText, detail.Totals.ProductNetValueText);
        Assert.Equal(dashboard.Sales.ServiceIncomeText, detail.Totals.ServiceIncomeText);
        Assert.Equal(dashboard.Sales.DiscountsText, detail.Totals.DiscountTotalText);
        var detailCsv = await service.ExportSalesDetailCsvAsync(
            new SalesDetailRequest(today, today, store.Id, null, null, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Contains("310", detailCsv);
        Assert.Contains("Africa/Cairo", detailCsv + dashboard.TimeZoneId);

        var returns = await service.SalesReturnsAsync(
            new SalesReturnsRequest(today, today, store.Id, null, null, null, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(1, returns.Totals.ReturnCount);
        Assert.Equal(dashboard.Sales.ReturnsValueText, returns.Totals.KnownCommercialValueText);
        Assert.Equal(0, returns.Totals.UnknownCommercialLineCount);

        var mix = await service.PaymentMixAsync(
            new PaymentMixRequest(today, today, store.Id, null, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(1, mix.Totals.InvoiceCount); // split-tender invoice counted once; unpaid invoice has no allocation
        Assert.Equal(2, mix.Totals.AllocationCount);
        Assert.Equal("280", mix.Totals.GrossAllocationText);
        Assert.Equal("280", mix.Totals.FilteredInvoiceTotalText);
        Assert.Equal("0", mix.Totals.AllocationMinusInvoiceTotalText);

        var held = await service.HeldSalesAsync(
            new HeldSalesRequest(today.AddDays(-7), today, store.Id, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(dashboard.Held!.HeldSalesCount, held.Totals.HeldCount);
        Assert.Equal(dashboard.Held.HeldSalesKnownValueText, held.Totals.HeldKnownValueText);
        Assert.Equal(1, held.Totals.HeldUnknownValueCount); // unknown is not zero

        // Customers: balances = aging = dashboard directions; statement identity.
        var customers = await service.CustomersReportAsync(
            new CustomersReportRequest(today, today, marker, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(dashboard.Customers!.PositiveDirectionText, customers.Totals.DueFromTotalText);
        Assert.Equal(dashboard.Customers.NegativeDirectionText, customers.Totals.DueToTotalText);
        Assert.Equal(dashboard.Customers.NetText, customers.Totals.NetTotalText);
        var custAging = await service.CustomerAgingAsync(
            new CustomerAgingRequest(today, marker, null, null, null, null), FullPermissions, ct);
        Assert.Equal(customers.Totals.DueFromTotalText, custAging.DueFromTotalText);
        Assert.Equal(customers.Totals.DueToTotalText, custAging.DueToTotalText);
        var custStatement = await service.CustomerStatementAsync(
            new CustomerStatementRequest(customer2.Id, today, today, null, null, null, null), FullPermissions, ct);
        Assert.Equal(
            decimal.Parse(custStatement.OpeningBalanceText!) + decimal.Parse(custStatement.PeriodEffectText!),
            decimal.Parse(custStatement.ClosingBalanceText!));
        var collections = await service.CustomerCollectionsAsync(
            new CustomerCollectionsRequest(today, today, null, null, null, null, null, null, false, null, null), FullPermissions, ct);
        Assert.Equal(dashboard.Collections.AmountText, collections.Totals.NetCollectionsText);

        // Suppliers/purchases: balances = aging = dashboard; purchases detail.
        var suppliers = await service.SuppliersReportAsync(
            new SuppliersReportRequest(today, today, marker, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(dashboard.Suppliers!.PositiveDirectionText, suppliers.Totals.DueToTotalText);
        Assert.Equal(dashboard.Suppliers.NegativeDirectionText, suppliers.Totals.DueFromTotalText);
        Assert.Equal(dashboard.Suppliers.NetText, suppliers.Totals.NetTotalText);
        var suppAging = await service.SupplierAgingAsync(
            new SupplierAgingRequest(today, marker, null, null, null, null), FullPermissions, ct);
        Assert.Equal(suppliers.Totals.DueToTotalText, suppAging.DueToTotalText);
        Assert.Equal(suppliers.Totals.DueFromTotalText, suppAging.DueFromTotalText);
        var suppStatement = await service.SupplierStatementAsync(
            new SupplierStatementRequest(supplier1.Id, today, today, null, null, null, null), FullPermissions, ct);
        Assert.Equal(
            decimal.Parse(suppStatement.OpeningBalanceText!) + decimal.Parse(suppStatement.PeriodEffectText!),
            decimal.Parse(suppStatement.ClosingBalanceText!));
        var purchases = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(today, today, null, null, null, store.Id, "Posted", null, null, marker, null, null), FullPermissions, ct);
        Assert.Equal(1, purchases.Totals.InvoiceCount);
        Assert.Equal(dashboard.Purchases.PostedInvoiceValueText, purchases.Totals.ValueText);

        // Stock/expiry/shortages: dashboard expiry buckets = expiry report.
        var expiry = await service.ExpiryReportAsync(
            new ExpiryReportRequest(marker, store.Id, null, 180, null, null), true, true, ct);
        Assert.Equal(dashboard.Inventory!.ExpiredCount, expiry.Summary.ExpiredCount);
        Assert.Equal(dashboard.Inventory.NearExpiryCount, expiry.Summary.NearExpiryCount);
        Assert.Equal(dashboard.Inventory.UnknownExpiryCount, expiry.Summary.UnknownExpiryCount);
        var shortages = await service.ShortagesReportAsync(
            new ShortagesReportRequest(null, store.Id, null, null, marker, null, null), FullPermissions, ct);
        Assert.Equal(shortages.Totals.RowCount, shortages.TotalCount);
        Assert.Equal(shortages.Totals.AutomaticCount + shortages.Totals.ManualCount +
                     shortages.Totals.ZeroWithoutMinimumCount, shortages.Totals.RowCount);

        // Cash: position closing (EGP, store) and cashflow collections.
        var cashPosition = await service.CashPositionAsync(
            new CashPositionRequest(today, today, store.Id, null, null, "EGP", null, marker, null, null), FullPermissions, ct);
        var egp = cashPosition.TotalsByCurrency.Single(x => x.Currency == "EGP");
        Assert.Equal(decimal.Parse(egp.OpeningText) + decimal.Parse(egp.ExternalInText) -
                     decimal.Parse(egp.ExternalOutText) + decimal.Parse(egp.InternalNetText) +
                     decimal.Parse(egp.ReversalsNetText) + decimal.Parse(egp.OwnerCapitalNetText ?? "0"),
            decimal.Parse(egp.ClosingText));
        Assert.Equal(decimal.Parse(egp.CurrentBookText),
            decimal.Parse(egp.ClosingText) + decimal.Parse(egp.UndatedNetText) +
            decimal.Parse(egp.FutureDatedNetText));
        Assert.Equal("0", egp.InternalNetText);
        var cashflow = await service.CashflowAsync(
            new CashflowRequest(today, today, store.Id, null, null, "EGP", marker, null, null), FullPermissions, ct);
        var flowEgp = cashflow.TotalsByCurrency.Single(x => x.Currency == "EGP");
        Assert.Equal(dashboard.Collections.AmountText, flowEgp.CollectionsText);

        // Profit/operating/employee: same sales basis; unknown cost stays unknown.
        var profitability = await service.ProfitabilityAsync(
            new ProfitabilityRequest(today, today, null, null, store.Id, null, null, null, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(detail.Totals.ProductNetValueText, profitability.Totals.ProductNetText);
        Assert.Equal(detail.Totals.ServiceIncomeText, profitability.Totals.ServiceIncomeText);
        Assert.Equal(returns.Totals.KnownCommercialValueText, profitability.Totals.ReturnsCommercialText);
        Assert.Equal(dashboard.Sales.NetSalesText, profitability.Totals.NetSalesIncludingServiceText);
        Assert.True(profitability.Totals.CogsUnknownLineCount > 0); // no cost layers seeded
        var operating = await service.OperatingPeriodAsync(
            new OperatingPeriodRequest(today, today, null, null, null), FullPermissions, ct);
        Assert.Equal(profitability.Totals.ProductNetAfterReturnsText, operating.Current.ProductNetText); // operating product net is after period returns, named basis
        Assert.Equal(profitability.Totals.ServiceIncomeText, operating.Current.ServiceIncomeText);
        Assert.Equal(profitability.Totals.ReturnsCommercialText, operating.Current.ReturnsCommercialText);
        var employee = await service.EmployeeActivityAsync(
            new EmployeeActivityRequest(today, today, store.Id, null, null, null, null, null), FullPermissions, ct);
        Assert.Equal(detail.Totals.InvoiceCount, employee.Totals.SalesInvoiceCount);
        Assert.Equal(detail.Totals.GrossInvoiceValueText, employee.Totals.InvoiceTotalText);
        Assert.Equal(returns.Totals.ReturnCount, employee.Totals.ReturnCount);

        // Export parity: dashboard CSV carries the same headline numbers.
        var dashboardCsv = await service.ExportOwnerDashboardCsvAsync(new OwnerDashboardRequest(), FullPermissions, ct);
        Assert.Contains("310", dashboardCsv);
        Assert.Contains("900", dashboardCsv);

        await tx.RollbackAsync();
    }
}
