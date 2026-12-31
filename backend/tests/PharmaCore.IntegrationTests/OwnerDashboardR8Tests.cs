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

/// <summary>R8 owner dashboard: one definition per metric across dashboard,
/// detail report and exports; party directions; cash by type; held excluded;
/// split tender counted once; unknown is never zero.</summary>
public sealed class OwnerDashboardR8Tests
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
    };

    [ExpiryReportFact]
    public async Task Owner_dashboard_reconciles_with_detail_exports_and_party_directions()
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
        db.AddRange(
            Movement(drawer, FinancialMovementType.SaleTender, 180m, today),
            Movement(instapay, FinancialMovementType.SaleTender, 100m, today),
            collection,
            Movement(drawer, FinancialMovementType.Reversal, -200m, today, collection.Id),
            Movement(drawer, FinancialMovementType.CustomerCollection, 70m, null),
            Movement(inactiveSafe, FinancialMovementType.OpeningBalance, 999m, today),
            Movement(usdBank, FinancialMovementType.OpeningBalance, 50m, today));

        // Parties: customer1 owed 1000 paid 1500 => له 500; customer2 عليه 300.
        db.AddRange(
            new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = customer1.Id, SourceDocumentId = marker, OriginalAmount = 1000m, OutstandingAmount = 0m, OriginalAmountText = "1000", OutstandingAmountText = "0", IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now },
            new CustomerCreditEntry { Id = Guid.NewGuid(), CustomerId = customer1.Id, OriginalAmount = 500m, RemainingAmount = 500m, OriginalAmountText = "500", RemainingAmountText = "500", SourceModule = "test", SourceDocumentId = marker, IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now },
            new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = customer2.Id, SourceDocumentId = marker, OriginalAmount = 300m, OutstandingAmount = 300m, OriginalAmountText = "300", OutstandingAmountText = "300", IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = now, UpdatedAtUtc = now },
            new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplier1.Id, SourceDocumentId = marker, OriginalAmount = 700m, OutstandingAmount = 700m, OriginalAmountText = "700", OutstandingAmountText = "700", IdempotencyKey = Guid.NewGuid().ToString("N"), BusinessDate = today, CreatedAtUtc = now, UpdatedAtUtc = now },
            new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplier2.Id, SourceDocumentId = marker, OriginalAmount = 250m, OutstandingAmount = -250m, OriginalAmountText = "250", OutstandingAmountText = "-250", IdempotencyKey = Guid.NewGuid().ToString("N"), BusinessDate = today, CreatedAtUtc = now, UpdatedAtUtc = now });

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

        var dashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(), FullPermissions, CancellationToken.None);
        Assert.Equal("today", dashboard.Period);
        Assert.Equal(today, dashboard.From); Assert.Equal(today, dashboard.To);
        Assert.Equal(2, dashboard.Sales!.InvoiceCount);
        Assert.Equal("310", dashboard.Sales.GrossInvoiceValueText); // split tender counted once, held excluded
        Assert.Equal("280", dashboard.Sales.ProductLineValueText);
        Assert.Equal("30", dashboard.Sales.ServiceIncomeText);
        Assert.Equal("20", dashboard.Sales.DiscountsText);
        Assert.Equal("100", dashboard.Sales.ReturnsValueText);
        Assert.Equal(1, dashboard.Sales.ReturnsCount);
        Assert.Equal("210", dashboard.Sales.NetSalesText);
        Assert.Equal("1300", dashboard.Collections!.AmountText); // 1500 - 200 reversal; sale tender is not a collection
        Assert.Equal(1, dashboard.Collections.CollectionCount);
        Assert.Equal(1, dashboard.Collections.UndatedCollectionCount);
        Assert.Equal("70", dashboard.Collections.UndatedAmountText);
        Assert.Equal("900", dashboard.Purchases!.PostedInvoiceValueText);
        Assert.Equal(2, dashboard.Held!.HeldSalesCount);
        Assert.Equal("80", dashboard.Held.HeldSalesKnownValueText);
        Assert.Equal(1, dashboard.Held.HeldSalesUnknownValueCount); // unknown is not zero
        Assert.Equal(3, dashboard.Held.OldestHeldSaleAgeDays);
        Assert.Equal(1, dashboard.Held.HeldPurchasesCount);
        Assert.Equal("400", dashboard.Held.HeldPurchasesValueText);
        Assert.Equal(1, dashboard.Held.PostingFailedPurchasesCount);
        Assert.Equal("1650", dashboard.Cash!.OperatingEgpBalanceText); // 1550 drawer + 100 instapay
        Assert.Equal(8, dashboard.Cash.ByType.Count);
        Assert.Equal(1650m, dashboard.Cash.ByType.Sum(x => decimal.Parse(x.BalanceText)));
        Assert.Equal("1550", dashboard.Cash.ByType.Single(x => x.Type == "CashDrawer").BalanceText);
        Assert.Equal("100", dashboard.Cash.ByType.Single(x => x.Type == "InstaPay").BalanceText);
        Assert.Equal(1, dashboard.Cash.InactiveAccountsWithBalance);
        Assert.Equal("999", dashboard.Cash.InactiveBalanceText);
        Assert.Equal("50", Assert.Single(dashboard.Cash.NonEgp).BalanceText);
        Assert.Equal("300", dashboard.Customers!.PositiveDirectionText);
        Assert.Equal("500", dashboard.Customers.NegativeDirectionText); // owed 1000, paid 1500 => له 500
        Assert.Equal("-200", dashboard.Customers.NetText);
        Assert.Equal(1, dashboard.Customers.PositiveCount); Assert.Equal(1, dashboard.Customers.NegativeCount);
        Assert.Equal("700", dashboard.Suppliers!.PositiveDirectionText);
        Assert.Equal("250", dashboard.Suppliers.NegativeDirectionText); // not net-hidden
        Assert.Equal("450", dashboard.Suppliers.NetText);
        Assert.Equal(3, dashboard.Inventory!.ShortagesCount);
        Assert.Equal(1, dashboard.Inventory.ExpiredCount);
        Assert.Equal(1, dashboard.Inventory.NearExpiryCount);
        Assert.Equal(1, dashboard.Inventory.UnknownExpiryCount);
        Assert.Equal(180, dashboard.Inventory.ExpiryHorizonDays);
        Assert.Equal(today.AddDays(180), dashboard.Inventory.ExpiryHorizonEndDate);
        Assert.Equal(4, dashboard.Alerts!.TotalCount);

        // Periods resolve on Cairo business dates.
        var yesterday = await service.OwnerDashboardAsync(new OwnerDashboardRequest { Period = "yesterday" }, FullPermissions, CancellationToken.None);
        Assert.Equal(today.AddDays(-1), yesterday.From);
        Assert.Equal("100", yesterday.Sales!.GrossInvoiceValueText);
        var last7 = await service.OwnerDashboardAsync(new OwnerDashboardRequest { Period = "last7days" }, FullPermissions, CancellationToken.None);
        Assert.Equal(today.AddDays(-6), last7.From); Assert.Equal(today, last7.To);
        Assert.Equal("410", last7.Sales!.GrossInvoiceValueText);
        var thisMonth = await service.OwnerDashboardAsync(new OwnerDashboardRequest { Period = "thisMonth" }, FullPermissions, CancellationToken.None);
        Assert.Equal(new DateOnly(2026, 12, 1), thisMonth.From);
        var lastMonth = await service.OwnerDashboardAsync(new OwnerDashboardRequest { Period = "lastMonth" }, FullPermissions, CancellationToken.None);
        Assert.Equal(new DateOnly(2026, 11, 1), lastMonth.From);
        Assert.Equal(new DateOnly(2026, 11, 30), lastMonth.To);
        Assert.Equal("0", lastMonth.Sales!.GrossInvoiceValueText);

        // Detail report reconciles: same period, default newest, full-filter total.
        var analysis = await service.SalesAnalysisAsync(new SalesAnalysisRequest(today, today, null, null, null, null, null, 1, 25), CancellationToken.None, includeCustomerDetails: true);
        Assert.Equal(dashboard.Sales.GrossInvoiceValueText, analysis.TotalValueText);
        Assert.Equal(2, analysis.TotalCount);
        Assert.Equal(sale2.DocumentNumber, analysis.Items[0].DocumentNumber); // newest first by default
        var ascending = await service.SalesAnalysisAsync(new SalesAnalysisRequest(today, today, null, null, null, "postedAtUtc", "asc", 1, 1), CancellationToken.None, includeCustomerDetails: true);
        Assert.Equal(sale1.DocumentNumber, ascending.Items[0].DocumentNumber);
        Assert.Equal("310", ascending.TotalValueText); // page size never changes full-filter total
        var salesCsv = await service.ExportSalesAnalysisCsvAsync(new SalesAnalysisRequest(today, today, null, null, null, null, null, 1, 1), CancellationToken.None, includeCustomerDetails: true);
        Assert.Contains("إجمالي النتائج المطابقة", salesCsv);
        Assert.True(salesCsv.IndexOf(sale2.DocumentNumber.ToString(), StringComparison.Ordinal)
            < salesCsv.IndexOf(sale1.DocumentNumber.ToString(), StringComparison.Ordinal), "Export order must match screen sort (newest first).");

        var salesPdf = await service.ExportSalesAnalysisPdfAsync(new SalesAnalysisRequest(today, today, null, null, null, null, null, 1, 1), CancellationToken.None, includeCustomerDetails: true);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(salesPdf, 0, 5));

        // Products: ranked by value, product x unit grain, full totals stable across pages.
        Assert.Equal(3, dashboard.Products!.TotalCount);
        Assert.Equal("280", dashboard.Products.FilteredLineValueText);
        Assert.Equal(2, dashboard.Products.FilteredInvoiceCount);
        Assert.Equal(productA.NameAr, dashboard.Products.Items[0].ProductNameAr);
        Assert.Equal("200", dashboard.Products.Items[0].LineValueText);
        var byQuantity = await service.OwnerDashboardAsync(new OwnerDashboardRequest { ProductSortBy = "quantity", ProductSortDirection = "desc" }, FullPermissions, CancellationToken.None);
        Assert.Equal(productB.NameAr, byQuantity.Products!.Items[0].ProductNameAr); // 5 strips
        var page2 = await service.OwnerDashboardAsync(new OwnerDashboardRequest { ProductPage = 2, ProductPageSize = 1 }, FullPermissions, CancellationToken.None);
        Assert.Equal("280", page2.Products!.FilteredLineValueText);
        Assert.Equal(3, page2.Products.TotalCount);
        var searched = await service.OwnerDashboardAsync(new OwnerDashboardRequest { ProductSearch = "ألفا" }, FullPermissions, CancellationToken.None);
        Assert.Equal(2, searched.Products!.TotalCount); // box + strip rows stay separate
        var beyondPage = await service.OwnerDashboardAsync(new OwnerDashboardRequest { ProductPage = 99, ProductPageSize = 10 }, FullPermissions, CancellationToken.None);
        Assert.Empty(beyondPage.Products!.Items);
        Assert.Equal(3, beyondPage.Products.TotalCount); // totals never collapse to zero past the end
        Assert.Equal("280", beyondPage.Products.FilteredLineValueText);
        Assert.Equal(2, beyondPage.Products.FilteredInvoiceCount);

        // Dashboard exports carry the same numbers and full product rows.
        var dashboardCsv = await service.ExportOwnerDashboardCsvAsync(new OwnerDashboardRequest { ProductPageSize = 1 }, FullPermissions, CancellationToken.None);
        Assert.Contains("310", dashboardCsv); Assert.Contains("210", dashboardCsv);
        Assert.Contains("إجمالي قيمة سطور الأصناف المطابقة", dashboardCsv);
        Assert.Contains("تنبيهات محتاجة متابعة", dashboardCsv);
        Assert.Contains("تحصيلات من غير تاريخ عمل", dashboardCsv);
        Assert.Contains(productB.NameAr, dashboardCsv); // full filtered products, not current page
        var dashboardPdf = await service.ExportOwnerDashboardPdfAsync(new OwnerDashboardRequest(), FullPermissions, CancellationToken.None);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(dashboardPdf, 0, 5));

        // Collections drilldown reconciles: dated collections net of reversals.
        var collectionsDetail = await service.FinancialActivityAsync(today, today, null, null, null, "CustomerCollectionsNet", 1, 25, CancellationToken.None);
        Assert.Equal(2, collectionsDetail.TotalCount); // collection + its reversal, undated excluded
        Assert.Equal("1500", collectionsDetail.IncomingText);
        Assert.Equal("200", collectionsDetail.OutgoingText);

        // Operating result: product net excludes service; service income is its own line.
        var operating = await service.OperatingResultAsync(new OperatingResultRequest(2026, 12), CancellationToken.None);
        Assert.Equal("30", operating.Current.ServiceIncomeText);
        Assert.Equal("280", operating.Current.NetSalesText); // 400 gross product - 20 discounts - 100 returns

        // Restricted user: owner/financial sections absent, never zeroed, exports do not leak.
        var restricted = new HashSet<string>(StringComparer.Ordinal) { "reports.operational.view", "inventory.stores.view", "inventory.stock.view" };
        var restrictedDashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(), restricted, CancellationToken.None);
        Assert.Null(restrictedDashboard.Sales); Assert.Null(restrictedDashboard.Cash);
        Assert.Null(restrictedDashboard.Customers); Assert.Null(restrictedDashboard.Suppliers);
        Assert.Null(restrictedDashboard.Collections); Assert.Null(restrictedDashboard.Purchases);
        Assert.Null(restrictedDashboard.Products); Assert.Null(restrictedDashboard.Alerts);
        Assert.NotNull(restrictedDashboard.Inventory);
        Assert.Null(restrictedDashboard.Inventory!.ShortagesCount); // unavailable, not zero
        // Partial permission: sales-only user sees held sales, held purchases absent (not zero).
        var salesOnly = new HashSet<string>(StringComparer.Ordinal) { "reports.operational.view", "inventory.stores.view", "sales.receipt.reprint" };
        var salesOnlyDashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(), salesOnly, CancellationToken.None);
        Assert.Equal(2, salesOnlyDashboard.Held!.HeldSalesCount);
        Assert.Null(salesOnlyDashboard.Held.HeldPurchasesCount);
        Assert.Null(salesOnlyDashboard.Held.HeldPurchasesValueText);
        var restrictedCsv = await service.ExportOwnerDashboardCsvAsync(new OwnerDashboardRequest(), restricted, CancellationToken.None);
        Assert.DoesNotContain("310", restrictedCsv);
        Assert.DoesNotContain("1650", restrictedCsv);

        // Unresolved return line: net becomes unavailable instead of a partial number.
        var unresolved = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = docBase + 12, StoreLocationId = store.Id,
            Status = SaleReturnStatus.Posted, IdempotencyKey = Guid.NewGuid().ToString("N"),
            RequestFingerprint = marker, Reason = "اختبار", CreatedAtUtc = now,
            Lines = [new SaleReturnLine
            {
                Id = Guid.NewGuid(), OriginalSaleLineId = null, QuantityText = "1",
                ExactQuantityNumerator = "1", ExactQuantityDenominator = "1", Disposition = ReturnDisposition.Available,
            }],
        };
        db.Add(unresolved);
        await db.SaveChangesAsync();
        var afterUnresolved = await service.OwnerDashboardAsync(new OwnerDashboardRequest(), FullPermissions, CancellationToken.None);
        Assert.Equal(1, afterUnresolved.Sales!.UnresolvedReturnCount);
        Assert.Equal("", afterUnresolved.Sales.NetSalesText);
        Assert.NotNull(afterUnresolved.Sales.NetSalesUnavailableReasonAr);

        await tx.RollbackAsync();
    }
}
