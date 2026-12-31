using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Exceptions;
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

/// <summary>R10 customers/statement/aging/collections: عليه/له netted per
/// customer, dashboard = report = aging = statement closing for the same
/// as-of, held excluded, reversal nets, masking, export = screen.</summary>
public sealed class CustomersReportsR10Tests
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
        "customers.view", "customers.contact.view", "customers.financial.view",
        "employees.list.view", "reports.employee.view", "reports.cost.view",
        "reports.export.standard", "inventory.stock.view", "inventory.shortage.view",
        "reports.owner-alerts.view", "purchases.financial.view", "purchases.view",
    };

    [ExpiryReportFact]
    public async Task R10_customer_reports_reconcile_with_dashboard_aging_statement_and_exports()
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
        var marker = Guid.NewGuid().ToString("N")[..8];
        var docBase = Random.Shared.Next(1_000_000, 9_000_000);
        DateTimeOffset At(int month, int day) => new(2026, month, day, 10, 0, 0, TimeSpan.Zero);

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن R10 {marker}", Lifecycle = StoreLocationLifecycle.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "شريط", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف R10 {marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var cashier = new UserAccount
        {
            Id = Guid.NewGuid(), Username = $"cashier-{marker}", NormalizedUsername = $"CASHIER-{marker}",
            DisplayName = $"كاشير {marker}", Status = AccountStatus.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        var drawer = new FinancialAccount
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer,
            Name = $"درج {marker}", Currency = "EGP", IsActive = true, IsDefault = true,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        Customer Cust(string suffix, string name, bool active = true, decimal? limit = null, DateTimeOffset? created = null) => new()
        {
            Id = Guid.NewGuid(), Code = $"{suffix}-{marker}", NameAr = $"{name} {marker}",
            Phone = "01000000000", Mobile = "01111111111", Address = "شارع الاختبار",
            IsActive = active, CreditEligible = true, CreditLimit = limit,
            CreatedAtUtc = created ?? At(9, 1), UpdatedAtUtc = created ?? At(9, 1),
        };
        var a = Cust("A", "عميل ألف");                       // owes 1000, pays 1500 => له 500, no limit
        var b = Cust("B", "عميل باء");                       // deposit 1000 from zero, buys 300 from balance => له 700
        var c = Cust("C", "عميل جيم", limit: 10000m);        // عليه 10500 over limit, then limit raised
        var d = Cust("D", "عميل دال", active: false);        // dormant, عليه 175 after undated collection
        var e = Cust("E", "عميل هاء", created: At(12, 5));   // new, strip return 45 to balance => له 45
        db.AddRange(store, strip, product, cashier, drawer, a, b, c, d, e);

        SaleLine Line(decimal gross, decimal total, string qty = "1")
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id,
                UnitDefinitionId = strip.Id, BatchIdentityStatus = BatchIdentityStatus.NotSupplied,
                StockIdentityKey = Guid.NewGuid().ToString("N"), Provenance = "MODERN",
                CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            };
            db.Add(identity);
            return new SaleLine
            {
                Id = Guid.NewGuid(), LineNumber = 1, CatalogProductId = product.Id, UnitDefinitionId = strip.Id,
                StockIdentityId = identity.Id, PriceId = Guid.NewGuid(), PackagingDefinitionId = Guid.NewGuid(),
                ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = strip.NameAr,
                QuantityText = qty, ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
                UnitPrice = total, UnitPriceText = total.ToString("0.####"),
                OriginalUnitPrice = gross, OriginalUnitPriceText = gross.ToString("0.####"),
                GrossAmount = gross, GrossAmountText = gross.ToString("0.####"),
                LineTotal = total, LineTotalText = total.ToString("0.####"),
            };
        }
        SaleDocument Sale(long number, DateTimeOffset postedAt, Guid customerId, decimal total,
            (string Method, decimal Amount)[] payments, SaleLine? line = null)
        {
            var sale = new SaleDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = number, StoreLocationId = store.Id, CustomerId = customerId,
                Status = SaleDocumentStatus.Posted, Currency = "EGP", Total = total, TotalText = total.ToString("0.####"),
                Subtotal = total, SubtotalText = total.ToString("0.####"),
                IdempotencyKey = Guid.NewGuid().ToString("N"), RequestFingerprint = marker,
                ActorUserId = cashier.Id, CreatedAtUtc = postedAt, PostedAtUtc = postedAt, ReceiptSnapshotJson = "{}",
            };
            if (line is not null) { line.SaleDocumentId = sale.Id; sale.Lines.Add(line); }
            for (var i = 0; i < payments.Length; i++)
                sale.Payments.Add(new SalePaymentAllocation
                {
                    Id = Guid.NewGuid(), SaleDocumentId = sale.Id, AllocationIndex = i,
                    Method = payments[i].Method, Amount = payments[i].Amount,
                    AmountText = payments[i].Amount.ToString("0.####"),
                });
            db.Add(sale);
            return sale;
        }
        CustomerReceivable Receivable(Guid customerId, string source, decimal original, decimal outstanding, DateTimeOffset created)
        {
            var row = new CustomerReceivable
            {
                Id = Guid.NewGuid(), CustomerId = customerId, SourceDocumentId = source,
                OriginalAmount = original, OutstandingAmount = outstanding,
                OriginalAmountText = original.ToString("0.####"), OutstandingAmountText = outstanding.ToString("0.####"),
                IdempotencyKey = Guid.NewGuid().ToString("N"), CreatedAtUtc = created, UpdatedAtUtc = created,
            };
            db.Add(row);
            return row;
        }
        AccountMovement Collection(Guid customerId, decimal amount, DateTimeOffset created,
            string classification, DateOnly? businessDate)
        {
            var movement = new AccountMovement
            {
                Id = Guid.NewGuid(), AccountId = drawer.Id, MovementType = FinancialMovementType.CustomerCollection,
                Amount = amount, AmountText = amount.ToString("0.####"), SourceModule = "CashFinancial",
                SourceDocumentId = "CUSTOMER:" + customerId, IdempotencyKey = Guid.NewGuid().ToString("N"),
                BusinessDate = businessDate, ClassificationCode = classification,
                ActorUserId = cashier.Id, CreatedAtUtc = created,
                ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable,
            };
            db.Add(movement);
            return movement;
        }
        void Allocation(AccountMovement movement, CustomerReceivable receivable, decimal amount, DateTimeOffset created) =>
            db.Add(new CustomerCollectionAllocation
            {
                Id = Guid.NewGuid(), AccountMovementId = movement.Id, CustomerReceivableId = receivable.Id,
                Amount = amount, AmountText = amount.ToString("0.####"), CreatedAtUtc = created,
            });
        CustomerCreditEntry Credit(Guid customerId, decimal original, decimal remaining, string sourceModule,
            string source, Guid? movementId, DateTimeOffset created)
        {
            var entry = new CustomerCreditEntry
            {
                Id = Guid.NewGuid(), CustomerId = customerId, OriginalAmount = original, RemainingAmount = remaining,
                OriginalAmountText = original.ToString("0.####"), RemainingAmountText = remaining.ToString("0.####"),
                SourceModule = sourceModule, SourceDocumentId = source,
                IdempotencyKey = Guid.NewGuid().ToString("N"), AccountMovementId = movementId,
                ActorUserId = cashier.Id, CreatedAtUtc = created, UpdatedAtUtc = created,
            };
            db.Add(entry);
            return entry;
        }

        // A: credit sale 1000 (gross 1100, discount 100), pays 1500 => له 500.
        var saleA = Sale(docBase + 1, At(12, 10), a.Id, 1000m, [("Credit", 1000m)], Line(1100m, 1000m));
        var receivableA = Receivable(a.Id, saleA.Id.ToString(), 1000m, 0m, At(12, 10));
        var collectionA = Collection(a.Id, 1500m, At(12, 12), "CUSTOMER_COLLECTION_WITH_CREDIT", new DateOnly(2026, 12, 12));
        Allocation(collectionA, receivableA, 1000m, At(12, 12));
        Credit(a.Id, 500m, 500m, "CashFinancial", "CUSTOMER:" + a.Id, collectionA.Id, At(12, 12));
        // Held sale for A must not enter sales or balance.
        db.Add(new HeldSale
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, CustomerId = a.Id, Status = HeldSaleStatus.Held,
            PaymentMethod = "Credit", IdempotencyKey = Guid.NewGuid().ToString("N"),
            CreatedByUserId = cashier.Id, UpdatedByUserId = cashier.Id,
            CreatedAtUtc = At(12, 20), UpdatedAtUtc = At(12, 20),
            Lines = [new HeldSaleLine
            {
                Id = Guid.NewGuid(), LineNumber = 1, CatalogProductId = product.Id, UnitDefinitionId = strip.Id,
                ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = strip.NameAr,
                QuantityText = "1", UnitPriceText = "999",
            }],
        });

        // B: deposit 1000 from zero => له 1000, then buys 300 from balance => له 700.
        var depositB = Collection(b.Id, 1000m, At(12, 12), "CUSTOMER_DEPOSIT", new DateOnly(2026, 12, 12));
        var creditB = Credit(b.Id, 1000m, 700m, "CashFinancial", "CUSTOMER:" + b.Id, depositB.Id, At(12, 12));
        var saleB = Sale(docBase + 2, At(12, 15), b.Id, 300m, [("CustomerCredit", 300m)], Line(300m, 300m));
        db.Add(new CustomerCreditConsumption
        {
            Id = Guid.NewGuid(), CustomerCreditEntryId = creditB.Id, Amount = 300m, AmountText = "300",
            SourceModule = "Sales", SourceDocumentId = saleB.Id.ToString(),
            IdempotencyKey = Guid.NewGuid().ToString("N"), ActorUserId = cashier.Id, CreatedAtUtc = At(12, 15),
        });

        // C: عليه 10900 from Nov, collection 400 in Dec reversed next day => lots عليه 10500.
        var saleC = Sale(docBase + 3, At(11, 15), c.Id, 10900m, [("Credit", 10900m)], Line(10900m, 10900m));
        var receivableC = Receivable(c.Id, saleC.Id.ToString(), 10900m, 10500m, At(11, 15));
        var collectionC = Collection(c.Id, 400m, At(12, 20), "CUSTOMER_COLLECTION", new DateOnly(2026, 12, 20));
        Allocation(collectionC, receivableC, 400m, At(12, 20));
        db.Add(new AccountMovement
        {
            Id = Guid.NewGuid(), AccountId = drawer.Id, MovementType = FinancialMovementType.Reversal,
            Amount = -400m, AmountText = "-400", SourceModule = "CashFinancial",
            SourceDocumentId = collectionC.Id.ToString(), IdempotencyKey = Guid.NewGuid().ToString("N"),
            BusinessDate = new DateOnly(2026, 12, 21), ClassificationCode = "REVERSAL",
            ReversesMovementId = collectionC.Id, Reason = "عكس اختبار",
            ActorUserId = cashier.Id, CreatedAtUtc = At(12, 21),
            ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable,
        });

        // D: dormant inactive, عليه 200 from Sep, undated collection 25 => عليه 175.
        var saleD = Sale(docBase + 4, At(9, 20), d.Id, 200m, [("Credit", 200m)], Line(200m, 200m));
        var receivableD = Receivable(d.Id, saleD.Id.ToString(), 200m, 175m, At(9, 20));
        var undatedD = Collection(d.Id, 25m, At(12, 18), "CUSTOMER_COLLECTION", null);
        Allocation(undatedD, receivableD, 25m, At(12, 18));

        // E: new; cash sale 90 (2 strips), returns 1 strip to balance => commercial 45, له 45.
        var lineE = Line(90m, 90m, "2");
        var saleE = Sale(docBase + 5, At(12, 10), e.Id, 90m, [("CashDrawer", 90m)], lineE);
        var returnE = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = docBase + 6, OriginalSaleId = saleE.Id, CustomerId = e.Id,
            StoreLocationId = store.Id, RefundMethod = "Credit", TotalRefundAmount = 45m,
            Status = SaleReturnStatus.Posted, IdempotencyKey = Guid.NewGuid().ToString("N"),
            RequestFingerprint = marker, ActorUserId = cashier.Id, Reason = "مرتجع اختبار",
            CreatedAtUtc = At(12, 20),
            Lines = [new SaleReturnLine
            {
                Id = Guid.NewGuid(), OriginalSaleLineId = lineE.Id, CatalogProductId = product.Id,
                UnitDefinitionId = strip.Id, QuantityText = "1",
                ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
                Disposition = ReturnDisposition.Available, RefundAmountText = "45",
            }],
        };
        db.Add(returnE);
        Credit(e.Id, 45m, 45m, "Sales", returnE.Id.ToString(), null, At(12, 20));
        await db.SaveChangesAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db), new FakeShortages(), new FakeAlerts());

        var from = new DateOnly(2026, 12, 1);
        var to = new DateOnly(2026, 12, 31);
        var report = await service.CustomersReportAsync(
            new CustomersReportRequest(from, to, marker, null, null, null, null, "dueFrom", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(5, report.TotalCount);
        var rowA = report.Items.Single(x => x.Id == a.Id);
        var rowB = report.Items.Single(x => x.Id == b.Id);
        var rowC = report.Items.Single(x => x.Id == c.Id);
        var rowD = report.Items.Single(x => x.Id == d.Id);
        var rowE = report.Items.Single(x => x.Id == e.Id);
        Assert.Equal("500", rowA.DueToText);                 // owed 1000, paid 1500 => له 500
        Assert.Equal("-500", rowA.SignedBalanceText);
        Assert.Equal("dueTo", rowA.Direction);
        Assert.Null(rowA.CreditLimitText);                   // no limit is open, never zero/blocked
        Assert.Equal("open", rowA.LimitState);
        Assert.Equal(1, rowA.PeriodInvoiceCount);            // held excluded
        Assert.Equal("1000", rowA.PeriodSalesText);
        Assert.Equal("100", rowA.PeriodDiscountsText);
        Assert.Equal("1500", rowA.PeriodCollectionsText);
        Assert.Equal("500", rowA.PeriodCreditCreatedText);
        Assert.Equal("700", rowB.DueToText);                 // deposit 1000 from zero, 300 consumed
        Assert.Equal("1000", rowB.PeriodDepositsText);
        Assert.Equal("300", rowB.PeriodCreditConsumptionText);
        Assert.Equal("10500", rowC.DueFromText);
        Assert.Equal("over", rowC.LimitState);               // 10500 over limit 10000
        Assert.Equal("105", rowC.UtilizationPercentText);
        Assert.Equal("175", rowD.DueFromText);
        Assert.True(rowD.IsDormant);
        Assert.False(rowD.IsActive);
        Assert.True(rowE.IsNew);
        Assert.Equal("45", rowE.DueToText);
        Assert.Equal("45", rowE.PeriodReturnsCommercialText);
        Assert.Equal(0, rowE.PeriodUnknownReturnLines);
        Assert.Equal("10675", report.Totals.DueFromTotalText);
        Assert.Equal("1245", report.Totals.DueToTotalText);
        Assert.Equal("9430", report.Totals.NetTotalText);
        Assert.Equal("2500", report.Totals.PeriodCollectionsText); // 1500+1000+400-400 reversal nets
        Assert.Equal(c.Id, report.Items[0].Id);              // sort dueFrom desc
        Assert.Equal(c.Id, report.TopDebtors![0].Id);
        Assert.Equal(a.Id, report.TopBuyers[0].Id);

        // Raising the limit is reflected; state becomes near, not over.
        var trackedC = await db.Customers.SingleAsync(x => x.Id == c.Id);
        trackedC.CreditLimit = 11000m;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var raised = await service.CustomersReportAsync(
            new CustomersReportRequest(from, to, marker, null, null, "near", null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        var raisedC = Assert.Single(raised.Items);
        Assert.Equal(c.Id, raisedC.Id);
        Assert.Equal("11000", raisedC.CreditLimitText);
        Assert.Equal("near", raisedC.LimitState);
        Assert.Equal("95.45", raisedC.UtilizationPercentText);

        // Dashboard (same population, as of today) = report = aging.
        var dashboard = await service.OwnerDashboardAsync(
            new OwnerDashboardRequest("custom", from, to), FullPermissions, CancellationToken.None);
        var unfiltered = await service.CustomersReportAsync(
            new CustomersReportRequest(from, to, null, null, null, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(dashboard.Customers!.PositiveDirectionText, unfiltered.Totals.DueFromTotalText);
        Assert.Equal(dashboard.Customers.NegativeDirectionText, unfiltered.Totals.DueToTotalText);
        Assert.Equal(dashboard.Customers.NetText, unfiltered.Totals.NetTotalText);
        Assert.Equal(dashboard.Collections!.AmountText, unfiltered.Totals.PeriodCollectionsText);

        var aging = await service.CustomerAgingAsync(
            new CustomerAgingRequest(to, marker, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("10675", aging.DueFromTotalText);
        Assert.Equal("1245", aging.DueToTotalText);
        Assert.Equal("9430", aging.NetTotalText);
        Assert.Equal("1245", aging.Buckets[0].DueToAmountText);   // 0-30 له
        Assert.Equal("10500", aging.Buckets[1].DueFromAmountText); // 31-60 عليه (Nov 15)
        Assert.Equal("175", aging.Buckets[3].DueFromAmountText);   // 91-180 عليه (Sep 20)
        Assert.Equal(d.Id, aging.Items[0].Id);                     // oldest first
        Assert.Equal(102, aging.Items[0].OldestBalanceAgeDays);

        // Statement A: opening + movements = closing; newest display, running chronological.
        var statementA = await service.CustomerStatementAsync(
            new CustomerStatementRequest(a.Id, from, to, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("0", statementA.OpeningBalanceText);
        Assert.Equal("-500", statementA.PeriodEffectText);
        Assert.Equal("-500", statementA.ClosingBalanceText);
        Assert.Equal("له عند الصيدلية", statementA.ClosingDirectionLabelAr);
        Assert.Equal(2, statementA.TotalCount); // held never appears
        Assert.Equal("collectionWithCredit", statementA.Items[0].Kind);
        Assert.Equal("-500", statementA.Items[0].RunningBalanceText);
        Assert.Equal("sale", statementA.Items[1].Kind);
        Assert.Equal("1000", statementA.Items[1].RunningBalanceText);
        Assert.Equal("1000", statementA.Items[1].EffectText);

        // Statement B: deposit from zero, then paying from balance.
        var statementB = await service.CustomerStatementAsync(
            new CustomerStatementRequest(b.Id, from, to, null, null, "occurred", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("deposit", statementB.Items[0].Kind);
        Assert.Equal("-1000", statementB.Items[0].EffectText);
        Assert.Equal("-1000", statementB.Items[0].RunningBalanceText);
        Assert.Equal("300", statementB.Items[1].EffectText);
        Assert.Equal("-700", statementB.ClosingBalanceText);

        // Statement C: opening from November, reversal nets inside the period.
        var statementC = await service.CustomerStatementAsync(
            new CustomerStatementRequest(c.Id, from, to, null, null, "occurred", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("10900", statementC.OpeningBalanceText);
        Assert.Equal("0", statementC.PeriodEffectText); // -400 collection +400 reversal
        Assert.Equal("10900", statementC.ClosingBalanceText);
        Assert.Contains(statementC.Items, x => x.Kind == "reversal" && x.EffectText == "400");

        // Collections report: net = dashboard, undated disclosed separately.
        var collections = await service.CustomerCollectionsAsync(
            new CustomerCollectionsRequest(from, to, null, null, null, null, null, marker, false, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("2500", collections.Totals.NetCollectionsText);
        Assert.Equal("2900", collections.Totals.GrossCollectionsText);
        Assert.Equal("400", collections.Totals.ReversalsText);
        Assert.Equal("1000", collections.Totals.DepositsText);
        Assert.Equal(1, collections.Totals.UndatedCount);
        Assert.Equal("25", collections.Totals.UndatedAmountText);
        Assert.DoesNotContain(collections.Items, x => x.IsUndated);
        var withUndated = await service.CustomerCollectionsAsync(
            new CustomerCollectionsRequest(from, to, null, null, null, null, null, marker, true, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Contains(withUndated.Items, x => x.IsUndated && x.AmountText == "25");
        Assert.Equal("2500", withUndated.Totals.NetCollectionsText); // undated never enters period total

        // Export = screen totals, order and count.
        var csv = await service.ExportCustomersReportCsvAsync(
            new CustomersReportRequest(from, to, marker, null, null, null, null, "dueFrom", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1 + 5 + 1, lines.Length); // header + rows + totals
        Assert.Contains("10675", lines[^1]);
        Assert.Contains("1245", lines[^1]);
        Assert.Contains(rowC.Code, lines[1]); // same first row as screen sort
        var statementCsv = await service.ExportCustomerStatementCsvAsync(
            new CustomerStatementRequest(a.Id, from, to, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Contains("-500", statementCsv);
        var pdf = await service.ExportCustomerAgingPdfAsync(
            new CustomerAgingRequest(to, marker, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.True(pdf.Length > 1000);

        // Masking: no contact/balance/collections permission => null sides,
        // balance filters rejected, export masked too.
        var restricted = new HashSet<string>(StringComparer.Ordinal)
            { "reports.operational.view", "customers.view", "reports.export.standard" };
        var masked = await service.CustomersReportAsync(
            new CustomersReportRequest(from, to, marker, null, null, null, null, null, null, 1, 25),
            restricted, CancellationToken.None);
        Assert.All(masked.Items, row =>
        {
            Assert.Null(row.DueFromText);
            Assert.Null(row.Phone);
            Assert.Null(row.PeriodCollectionsText);
        });
        Assert.Null(masked.Totals.DueFromTotalText);
        Assert.Null(masked.TopDebtors);
        await Assert.ThrowsAsync<ApplicationBlockedException>(() => service.CustomersReportAsync(
            new CustomersReportRequest(from, to, marker, null, "dueFrom", null, null, null, null, 1, 25),
            restricted, CancellationToken.None));
        var maskedCsv = await service.ExportCustomersReportCsvAsync(
            new CustomersReportRequest(from, to, marker, null, null, null, null, null, null, 1, 25),
            restricted, CancellationToken.None);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);
        Assert.DoesNotContain("10675", maskedCsv);
        Assert.DoesNotContain("01111111111", maskedCsv);

        // Registry parity: advertised only with base permissions, filters/columns gated.
        var catalog = await service.CatalogAsync(FullPermissions, CancellationToken.None);
        Assert.Contains(catalog, x => x.Id == "customers.balances" && x.Route == "/reports/customers");
        Assert.Contains(catalog, x => x.Id == "customers.statement");
        Assert.Contains(catalog, x => x.Id == "customers.aging");
        Assert.Contains(catalog, x => x.Id == "customers.collections");
        Assert.True(ReportRegistry.CanUseFilter("customers.balances", "direction", FullPermissions));
        Assert.False(ReportRegistry.CanUseFilter("customers.balances", "direction", restricted));
        Assert.False(ReportRegistry.CanUseColumn("customers.balances", "contact", restricted));
        Assert.True(ReportRegistry.CanUseColumn("customers.balances", "contact", FullPermissions));

        await tx.RollbackAsync();
    }
}
