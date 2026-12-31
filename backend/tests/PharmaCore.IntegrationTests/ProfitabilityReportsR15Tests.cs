using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Services;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Employees.Services;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.IntegrationTests;

/// <summary>R15 profitability dimensions (event vs cohort), operating result
/// for any period and profit-to-cash bridge: box 100 cost 80 profit 20,
/// discount layers 15 and 20 separate, bonus 10+2 total cost 800, unknown
/// cost suppresses profit, service injection 30 separate, salary obligation
/// counted once, dashboard/R9/R14 equality, export = screen, masking.</summary>
public sealed class ProfitabilityReportsR15Tests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }

    private static readonly HashSet<string> FullPermissions = new(StringComparer.Ordinal)
    {
        "reports.operational.view", "reports.financial.view", "sales.receipt.reprint",
        "inventory.stock.view", "inventory.stores.view", "reports.cost.view",
        "reports.export.standard", "customers.view", "customers.financial.view",
        "suppliers.view", "purchases.view", "purchases.financial.view",
        "employees.list.view", "reports.employee.view", "employees.salary.view",
        "cash.summary.view", "cash.balances.view", "cash.owner-capital.manage",
    };

    private static decimal D(string? text) => decimal.Parse(text!, CultureInfo.InvariantCulture);

    [ExpiryReportFact]
    public async Task R15_profitability_operating_bridge_reconcile_mask_and_export()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        // Clock after the January return so cohort facts exist.
        var clock = new FixedClock(new DateTimeOffset(2027, 1, 10, 10, 0, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var marker = Guid.NewGuid().ToString("N")[..8];
        var docBase = Random.Shared.Next(1_000_000, 9_000_000);
        DateTimeOffset At(int month, int day, int year = 2026) => new(year, month, day, 10, 0, 0, TimeSpan.Zero);
        DateOnly Day(int month, int day, int year = 2026) => new(year, month, day);
        string Key() => Guid.NewGuid().ToString("N");
        string T(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"صيدلية R15 {marker}", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var productA = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف ألفا {marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var productB = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف بونص {marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var productC = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف مجهول التكلفة {marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var customer1 = new Customer { Id = Guid.NewGuid(), Code = $"C1-{marker}", NameAr = $"عميل أول {marker}" };
        var customer2 = new Customer { Id = Guid.NewGuid(), Code = $"C2-{marker}", NameAr = $"عميل تاني {marker}" };
        var supplier1 = new Supplier { Id = Guid.NewGuid(), Code = $"S1-{marker}", NameAr = $"مورد أول {marker}" };
        var supplier2 = new Supplier { Id = Guid.NewGuid(), Code = $"S2-{marker}", NameAr = $"مورد بونص {marker}" };
        UserAccount User(string name) => new()
        {
            Id = Guid.NewGuid(), Username = $"{name}-{marker}", NormalizedUsername = $"{name}-{marker}".ToUpperInvariant(),
            DisplayName = $"{name} {marker}", Status = AccountStatus.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        var owner = User("owner"); var cashier1 = User("cashier1"); var cashier2 = User("cashier2");
        var drawer = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = $"درج {marker}", Currency = "EGP", IsActive = true, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1), CreatedByUserId = owner.Id };
        var safe = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.Safe, Name = $"خزنة {marker}", Currency = "EGP", IsActive = true, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1), CreatedByUserId = owner.Id };
        db.AddRange(store, box, productA, productB, productC, customer1, customer2,
            supplier1, supplier2, owner, cashier1, cashier2, drawer, safe);

        PurchaseDocument Purchase(Supplier supplier, string number, decimal total) => new()
        {
            Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id,
            InvoiceNumber = number, InvoiceDate = Day(12, 1), Status = PurchaseDocumentStatus.Posted,
            Subtotal = total, GrandTotal = total, IdempotencyKey = Key(),
            CreatedByUserId = owner.Id, PostedByUserId = owner.Id, PostedAtUtc = At(12, 1),
            CreatedAtUtc = At(12, 1), UpdatedAtUtc = At(12, 1),
        };
        var purchase1 = Purchase(supplier1, $"P1-{marker}", 80m);
        var purchase2 = Purchase(supplier2, $"P2-{marker}", 800m);
        db.AddRange(purchase1, purchase2);

        StockIdentity Identity(CatalogProduct product, string batch, DateOnly expiry)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id,
                UnitDefinitionId = box.Id, BatchReference = batch, ExpiryDate = expiry,
                BatchIdentityStatus = BatchIdentityStatus.Verified,
                StockIdentityKey = Guid.NewGuid().ToString("N"), Provenance = "MODERN",
                CreatedAtUtc = At(12, 1), UpdatedAtUtc = At(12, 1),
            };
            db.Add(identity);
            return identity;
        }
        var identityA = Identity(productA, $"B1-{marker}", Day(6, 30, 2027));
        var identityB = Identity(productB, $"B2-{marker}", Day(1, 31, 2027));
        var identityC = Identity(productC, $"B3-{marker}", Day(3, 31, 2027));

        InventoryCostLayer Layer(StockIdentity identity, PurchaseDocument? purchase, string qty,
            decimal? amount, InventoryCostStatus status, DateTimeOffset effective)
        {
            var receipt = new StockMovement
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId,
                StoreLocationId = store.Id, UnitDefinitionId = box.Id,
                Quantity = decimal.Parse(qty, CultureInfo.InvariantCulture),
                ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
                MovementType = StockMovementType.Receipt, State = StockMovementState.Posted,
                SourceModule = "SuppliersPurchases",
                SourceDocumentId = purchase?.Id.ToString() ?? marker, SourceLineId = Key(),
                IdempotencyKey = Key(), EffectiveAtUtc = effective, CreatedAtUtc = effective, PostedAtUtc = effective,
            };
            var layer = new InventoryCostLayer
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id,
                SourceStockMovementId = receipt.Id,
                SourceDocumentId = purchase?.Id.ToString() ?? marker,
                SourceLineId = receipt.SourceLineId, Status = status, Currency = "EGP",
                SourceAmount = amount, OriginalValue = amount, RemainingValue = amount,
                OriginalQuantityNumerator = qty, RemainingQuantityNumerator = qty,
                EffectiveAtUtc = effective, CreatedAtUtc = effective,
            };
            db.AddRange(receipt, layer);
            return layer;
        }
        // A: one box cost 80 from supplier 1. B: bonus receipt 10+2, total 800.
        var layerA = Layer(identityA, purchase1, "1", 80m, InventoryCostStatus.Verified, At(12, 1));
        var layerB = Layer(identityB, purchase2, "12", 800m, InventoryCostStatus.Verified, At(12, 1));
        var layerC = Layer(identityC, null, "1", null, InventoryCostStatus.Unknown, At(12, 1));

        SaleLine Line(CatalogProduct product, StockIdentity identity, string qty, decimal gross,
            decimal lineDiscount, decimal invoiceDiscount, decimal total,
            InventoryCostStatus costStatus, decimal? costAmount) => new()
        {
            Id = Guid.NewGuid(), LineNumber = 1, CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            StockIdentityId = identity.Id, PriceId = Guid.NewGuid(), PackagingDefinitionId = Guid.NewGuid(),
            ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = box.NameAr,
            QuantityText = qty, ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
            UnitPrice = gross / decimal.Parse(qty, CultureInfo.InvariantCulture),
            UnitPriceText = T(gross / decimal.Parse(qty, CultureInfo.InvariantCulture)),
            OriginalUnitPrice = gross / decimal.Parse(qty, CultureInfo.InvariantCulture),
            OriginalUnitPriceText = T(gross / decimal.Parse(qty, CultureInfo.InvariantCulture)),
            GrossAmount = gross, GrossAmountText = T(gross),
            LineDiscountAmount = lineDiscount, LineDiscountAmountText = T(lineDiscount),
            AllocatedInvoiceDiscountAmount = invoiceDiscount,
            AllocatedInvoiceDiscountAmountText = T(invoiceDiscount),
            LineTotal = total, LineTotalText = T(total),
            CostStatus = costStatus, CostAmount = costAmount,
        };

        SaleDocument Sale(long number, DateTimeOffset postedAt, Guid? customerId, Guid actorId,
            decimal subtotal, decimal lineDiscount, decimal invoiceDiscount, decimal service,
            decimal total, SaleLine line, params (string Method, decimal Amount)[] payments)
        {
            var sale = new SaleDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = number, StoreLocationId = store.Id,
                CustomerId = customerId, Status = SaleDocumentStatus.Posted, Currency = "EGP",
                Total = total, TotalText = T(total), Subtotal = subtotal, SubtotalText = T(subtotal),
                LineDiscountTotal = lineDiscount, LineDiscountTotalText = T(lineDiscount),
                InvoiceDiscountAmount = invoiceDiscount, InvoiceDiscountAmountText = T(invoiceDiscount),
                AdditionalChargeTotal = service, AdditionalChargeTotalText = T(service),
                IdempotencyKey = Key(), RequestFingerprint = marker, ActorUserId = actorId,
                CreatedAtUtc = postedAt, PostedAtUtc = postedAt, ReceiptSnapshotJson = "{}",
            };
            line.SaleDocumentId = sale.Id;
            sale.Lines.Add(line);
            for (var i = 0; i < payments.Length; i++)
                sale.Payments.Add(new SalePaymentAllocation
                {
                    Id = Guid.NewGuid(), AllocationIndex = i, Method = payments[i].Method,
                    Amount = payments[i].Amount, AmountText = T(payments[i].Amount),
                    FeeAmount = 0m, FeeAmountText = "0", CustomerFeeAmount = 0m, CustomerFeeAmountText = "0",
                    PharmacyFeeAmount = 0m, PharmacyFeeAmountText = "0", FeePolicySnapshot = "None",
                });
            db.Add(sale);
            return sale;
        }

        Guid Issue(SaleLine line, StockIdentity identity, InventoryCostLayer layer, string qty,
            decimal? amount, InventoryCostStatus status, DateTimeOffset effective)
        {
            var movement = new StockMovement
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId,
                StoreLocationId = store.Id, UnitDefinitionId = box.Id,
                Quantity = -decimal.Parse(qty, CultureInfo.InvariantCulture),
                ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
                MovementType = StockMovementType.Sale, State = StockMovementState.Posted,
                SourceModule = "Sales", SourceDocumentId = line.SaleDocumentId.ToString(),
                SourceLineId = line.Id.ToString(), IdempotencyKey = Key(),
                EffectiveAtUtc = effective, CreatedAtUtc = effective, PostedAtUtc = effective,
            };
            var costMovement = new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = identity.Id,
                CostLayerId = layer.Id, Kind = InventoryCostMovementKind.SaleIssue, Status = status,
                QuantityNumerator = qty, QuantityDenominator = "1", Amount = amount,
                IdempotencyKey = Key(), EffectiveAtUtc = effective, CreatedAtUtc = effective,
            };
            db.AddRange(movement, costMovement);
            return costMovement.Id;
        }

        // Sale 1 (Dec 10): box gross 135, line discount 15, invoice discount 20,
        // product net 100, service injection 30 separate, total 130 = cash 80 + credit 50.
        var lineA = Line(productA, identityA, "1", 135m, 15m, 20m, 100m, InventoryCostStatus.Verified, 80m);
        var sale1 = Sale(docBase + 1, At(12, 10), customer1.Id, cashier1.Id,
            135m, 15m, 20m, 30m, 130m, lineA, ("CashDrawer", 80m), ("Credit", 50m));
        var issueAId = Issue(lineA, identityA, layerA, "1", -80m, InventoryCostStatus.Verified, At(12, 10));
        // Sale 2 (Dec 11): all 12 bonus boxes for 1200, COGS exactly 800.
        var lineB = Line(productB, identityB, "12", 1200m, 0m, 0m, 1200m, InventoryCostStatus.Verified, 800m);
        var sale2 = Sale(docBase + 2, At(12, 11), null, cashier2.Id,
            1200m, 0m, 0m, 0m, 1200m, lineB, ("CashDrawer", 1200m));
        Issue(lineB, identityB, layerB, "12", -800m, InventoryCostStatus.Verified, At(12, 11));
        // Sale 3 (Dec 12): unknown cost 50.
        var lineC = Line(productC, identityC, "1", 50m, 0m, 0m, 50m, InventoryCostStatus.Unknown, null);
        var sale3 = Sale(docBase + 3, At(12, 12), customer2.Id, cashier1.Id,
            50m, 0m, 0m, 0m, 50m, lineC, ("CashDrawer", 50m));
        Issue(lineC, identityC, layerC, "1", null, InventoryCostStatus.Unknown, At(12, 12));

        // January return of half of sale 1: commercial 50, cost restore 40.
        var returnLine = new SaleReturnLine
        {
            Id = Guid.NewGuid(), OriginalSaleLineId = lineA.Id, CatalogProductId = productA.Id,
            UnitDefinitionId = box.Id, QuantityText = "0.5", ExactQuantityNumerator = "1",
            ExactQuantityDenominator = "2", Disposition = ReturnDisposition.Available,
            RefundAmountText = "50",
        };
        var saleReturn = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = docBase + 11, OriginalSaleId = sale1.Id,
            CustomerId = customer1.Id, StoreLocationId = store.Id, Status = SaleReturnStatus.Posted,
            RefundMethod = "CashDrawer", TotalRefundAmount = 50m, IdempotencyKey = Key(),
            RequestFingerprint = marker, Reason = "رجع نص العلبة", ActorUserId = cashier1.Id,
            CreatedAtUtc = At(1, 5, 2027),
        };
        returnLine.SaleReturnId = saleReturn.Id;
        saleReturn.Lines.Add(returnLine);
        var returnMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = identityA.Id, CatalogProductId = productA.Id,
            StoreLocationId = store.Id, UnitDefinitionId = box.Id, Quantity = 0.5m,
            ExactQuantityNumerator = "1", ExactQuantityDenominator = "2",
            MovementType = StockMovementType.SalesReturn, State = StockMovementState.Posted,
            SourceModule = "Sales", SourceDocumentId = saleReturn.Id.ToString(),
            SourceLineId = returnLine.Id.ToString(), IdempotencyKey = Key(),
            EffectiveAtUtc = At(1, 5, 2027), CreatedAtUtc = At(1, 5, 2027), PostedAtUtc = At(1, 5, 2027),
        };
        returnLine.InventoryMovementId = returnMovement.Id;
        db.AddRange(saleReturn, returnMovement, new InventoryCostMovement
        {
            Id = Guid.NewGuid(), StockMovementId = returnMovement.Id, StockIdentityId = identityA.Id,
            CostLayerId = layerA.Id, OriginalCostMovementId = issueAId,
            Kind = InventoryCostMovementKind.SaleReturnRestore,
            Status = InventoryCostStatus.Verified, QuantityNumerator = "1", QuantityDenominator = "2",
            Amount = 40m, IdempotencyKey = Key(), EffectiveAtUtc = At(1, 5, 2027), CreatedAtUtc = At(1, 5, 2027),
        });

        // Cash movements.
        AccountMovement Move(FinancialAccount account, FinancialMovementType type, decimal amount,
            DateOnly? date, string classification, string sourceModule = "CashFinancial",
            string? sourceDocumentId = null, Guid? transferGroup = null)
        {
            var movement = new AccountMovement
            {
                Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = type,
                Amount = amount, AmountText = T(amount), SourceModule = sourceModule,
                SourceDocumentId = sourceDocumentId ?? Key(), IdempotencyKey = Key(),
                BusinessDate = date, ClassificationCode = classification, TransferGroupId = transferGroup,
                ActorUserId = owner.Id,
                CreatedAtUtc = date is { } d ? new DateTimeOffset(d.Year, d.Month, d.Day, 10, 0, 0, TimeSpan.Zero) : At(12, 20),
                ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable,
            };
            db.Add(movement);
            return movement;
        }
        Move(drawer, FinancialMovementType.OpeningBalance, 1000m, Day(11, 30), "OPENING_BALANCE");
        Move(safe, FinancialMovementType.OpeningBalance, 5000m, Day(11, 30), "OPENING_BALANCE");
        Move(drawer, FinancialMovementType.SaleTender, 80m, Day(12, 10), "SALE_TENDER", "Sales");
        Move(drawer, FinancialMovementType.SaleTender, 1200m, Day(12, 11), "SALE_TENDER", "Sales");
        Move(drawer, FinancialMovementType.CustomerCollection, 20m, Day(12, 11), "CUSTOMER_COLLECTION");
        Move(safe, FinancialMovementType.SupplierPayment, -400m, Day(12, 11), "SUPPLIER_PAYMENT");
        Move(safe, FinancialMovementType.OwnerContribution, 1000m, Day(12, 9), "OWNERCONTRIBUTION");
        var transferGroup = Guid.NewGuid();
        Move(drawer, FinancialMovementType.InternalTransfer, -100m, Day(12, 9), "INTERNAL_TRANSFER", transferGroup: transferGroup);
        Move(safe, FinancialMovementType.InternalTransfer, 100m, Day(12, 9), "INTERNAL_TRANSFER", transferGroup: transferGroup);

        // Expense rent 200 (Dec 5), other income 25 (Dec 6), salary payout 500 (Dec 10).
        async Task<FinancialCategory> Category(string code) =>
            await db.FinancialCategories.SingleAsync(c => c.Code == code);
        var rent = await Category("RENT");
        var otherIncome = await Category("OPERATING_OTHER");
        var salaries = await Category("SALARIES");
        var employee = new Employee
        {
            Id = Guid.NewGuid(), NameAr = $"موظف {marker}", EmployeeCode = $"E1-{marker}",
            MonthlySalary = 3100m, Status = EmploymentStatus.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        db.Add(employee);
        FinancialDocument Document(FinancialCategory category, FinancialAccount account, decimal amount,
            DateOnly date, string description, Guid? employeeId = null)
        {
            var document = new FinancialDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = $"FD-{Key()[..8]}",
                Kind = category.Kind == FinancialCategoryKind.Expense
                    ? FinancialDocumentKind.Expense : FinancialDocumentKind.OtherIncome,
                CategoryId = category.Id, AccountId = account.Id, BusinessDate = date,
                Amount = amount, AmountText = T(amount), Description = description,
                EmployeeId = employeeId, Status = FinancialDocumentStatus.Posted,
                IdempotencyKey = Key(), CreatedByUserId = owner.Id,
                CreatedAtUtc = new DateTimeOffset(date.Year, date.Month, date.Day, 10, 0, 0, TimeSpan.Zero),
                PostedAtUtc = new DateTimeOffset(date.Year, date.Month, date.Day, 10, 0, 0, TimeSpan.Zero),
            };
            var signed = document.Kind == FinancialDocumentKind.Expense ? -amount : amount;
            var movement = Move(account,
                document.Kind == FinancialDocumentKind.Expense
                    ? FinancialMovementType.Expense : FinancialMovementType.OtherIncome,
                signed, date, category.Code, sourceDocumentId: "FD:" + document.Id.ToString("N"));
            document.MovementId = movement.Id;
            db.Add(document);
            return document;
        }
        Document(rent, drawer, 200m, Day(12, 5), "إيجار ديسمبر");
        Document(otherIncome, drawer, 25m, Day(12, 6), "دخل تشغيلي آخر");
        var salaryDoc = Document(salaries, safe, 500m, Day(12, 10), "جزء من مرتب ديسمبر", employee.Id);
        var obligation = new MonthlySalaryObligation
        {
            Id = Guid.NewGuid(), EmployeeId = employee.Id, Year = 2026, Month = 12,
            AgreedAmount = 3100m, CreatedAtUtc = At(12, 1), CreatedByUserId = owner.Id,
        };
        db.Add(obligation);
        db.Add(new SalaryPayment
        {
            Id = Guid.NewGuid(), ObligationId = obligation.Id, FinancialDocumentId = salaryDoc.Id,
            Amount = 500m, PaymentDate = Day(12, 10), IdempotencyKey = Key(),
            CreatedByUserId = owner.Id, CreatedAtUtc = At(12, 10),
        });

        await db.SaveChangesAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db,
                Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new CashFinancialReportingReader(db, calendar),
            new EmployeeReportingReader(db));

        var from = Day(12, 1); var to = Day(12, 11);
        ProfitabilityRequest Profit(string dimension, string basis = "event",
            DateOnly? f = null, DateOnly? t = null, string? sortBy = null) => new(
            f ?? from, t ?? to, dimension, basis, store.Id, null, null, null, null, null,
            null, sortBy, sortBy is null ? null : "desc", 1, 25);

        // ---- Profitability event basis, item dimension ----
        var item = await service.ProfitabilityAsync(Profit("item"), FullPermissions, default);
        Assert.Equal(1300m, D(item.Totals.ProductNetText));
        Assert.Equal(30m, D(item.Totals.ServiceIncomeText));
        Assert.Equal(1330m, D(item.Totals.NetSalesIncludingServiceText));
        Assert.Equal(880m, D(item.Totals.NetCogsKnownText));
        Assert.Equal(420m, D(item.Totals.GrossProfitText));
        Assert.Contains("فترة الحدوث", item.BasisLabelAr);
        var rowA = item.Items.Single(x => x.Label.Contains("ألفا"));
        Assert.Equal(135m, D(rowA.GrossProductText));
        Assert.Equal(35m, D(rowA.DiscountText));
        Assert.Equal(100m, D(rowA.ProductNetText));
        Assert.Null(rowA.ServiceIncomeText); // service never allocated to item
        Assert.Equal(80m, D(rowA.NetCogsKnownText));
        Assert.Equal(20m, D(rowA.GrossProfitText));
        Assert.Equal(20m, D(rowA.MarginPercentText));
        var rowB = item.Items.Single(x => x.Label.Contains("بونص"));
        Assert.Equal(1200m, D(rowB.ProductNetText));
        Assert.Equal(800m, D(rowB.NetCogsKnownText)); // bonus 10+2 total cost 800
        Assert.Equal(400m, D(rowB.GrossProfitText));

        // Drill lines keep discount layers 15 and 20 separate.
        var lines = await service.ProfitabilityLinesAsync(
            new ProfitabilityLinesRequest(from, to, "item", "event", rowA.Key,
                store.Id, null, null, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        var drillA = Assert.Single(lines.Items);
        Assert.Equal(15m, D(drillA.LineDiscountText));
        Assert.Equal(20m, D(drillA.InvoiceDiscountText));
        Assert.Equal(35m, D(drillA.DiscountText));

        // Every dimension sums back to the same totals.
        foreach (var dimension in new[] { "customer", "supplier", "employee", "store", "batch", "payment", "invoice" })
        {
            var report = await service.ProfitabilityAsync(Profit(dimension), FullPermissions, default);
            Assert.Equal(1300m, report.Items.Sum(x => D(x.ProductNetText)));
            Assert.Equal(880m, report.Items.Sum(x => D(x.NetCogsKnownText)));
            Assert.Equal(420m, report.Items.Sum(x => D(x.GrossProfitText)));
            if (dimension is "supplier" or "batch")
            {
                Assert.All(report.Items, row => Assert.Null(row.ServiceIncomeText));
                Assert.Equal(30m, D(report.Totals.ServiceIncomeText));
                Assert.False(report.Totals.ServiceAttributable);
            }
            else Assert.Equal(30m, report.Items.Sum(x => D(x.ServiceIncomeText)));
        }
        var supplier = await service.ProfitabilityAsync(Profit("supplier"), FullPermissions, default);
        Assert.Equal(80m, D(supplier.Items.Single(x => x.Label.Contains("مورد أول")).NetCogsKnownText));
        Assert.Equal(800m, D(supplier.Items.Single(x => x.Label.Contains("مورد بونص")).NetCogsKnownText));
        var payment = await service.ProfitabilityAsync(Profit("payment"), FullPermissions, default);
        Assert.Equal(1330m, payment.Items.Sum(x => D(x.ProductNetText) + D(x.ServiceIncomeText)));

        // ---- Cohort vs event: January return hits cohort of December sales ----
        var cohort = await service.ProfitabilityAsync(Profit("item", "cohort"), FullPermissions, default);
        Assert.Contains("فترة البيع", cohort.BasisLabelAr);
        Assert.Equal(50m, D(cohort.Totals.ReturnsCommercialText));
        Assert.Equal(840m, D(cohort.Totals.NetCogsKnownText));
        Assert.Equal(410m, D(cohort.Totals.GrossProfitText));
        Assert.Equal(0m, D(item.Totals.ReturnsCommercialText));

        // ---- Unknown cost suppresses profit for full December ----
        var december = await service.ProfitabilityAsync(
            Profit("item", "event", Day(12, 1), Day(12, 31)), FullPermissions, default);
        Assert.Equal(1350m, D(december.Totals.ProductNetText));
        Assert.Null(december.Totals.GrossProfitText);
        Assert.Null(december.Totals.MarginPercentText);
        Assert.Equal(1, december.Totals.CogsUnknownLineCount);
        Assert.True(D(december.Totals.CoveragePercentText) < 100m);
        Assert.NotEmpty(december.Totals.IncompleteReasonsAr);

        // ---- Operating result Dec 1-11: salary accrued once, payout not again ----
        var operating = await service.OperatingPeriodAsync(
            new OperatingPeriodRequest(from, to, null, null, null, 1, 25), FullPermissions, default);
        Assert.Equal(1300m, D(operating.Current.ProductNetText));
        Assert.Equal(30m, D(operating.Current.ServiceIncomeText));
        Assert.Equal(880m, D(operating.Current.KnownNetCogsText));
        Assert.Equal(420m, D(operating.Current.GrossProfitText));
        Assert.Equal(200m, D(operating.Current.ClassifiedExpensesText));
        Assert.Equal(25m, D(operating.Current.OtherOperatingIncomeText));
        Assert.Equal(1100m, D(operating.Current.SalaryAccruedText)); // 3100 * 11/31
        Assert.Equal(500m, D(operating.Current.SalaryPaidInPeriodText));
        Assert.Equal(-825m, D(operating.Current.OperatingResultText));
        Assert.Equal(Day(11, 20), operating.Previous!.From);
        Assert.Equal(Day(11, 30), operating.Previous!.To);

        // Full month operating = legacy monthly definition; unknown cost suppresses.
        var month = await service.OperatingPeriodAsync(
            new OperatingPeriodRequest(Day(12, 1), Day(12, 31), null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal(3100m, D(month.Current.SalaryAccruedText));
        Assert.Null(month.Current.OperatingResultText);
        var legacy = await service.OperatingResultAsync(new OperatingResultRequest(2026, 12), default);
        // Legacy NetSales is product net; service income is its own field.
        Assert.Equal(D(month.Current.ProductNetText), D(legacy.Current.NetSalesText));
        Assert.Equal(D(month.Current.ServiceIncomeText), D(legacy.Current.ServiceIncomeText));
        Assert.Equal(3100m, D(legacy.Current.MonthlySalaryObligationsText));

        // ---- Dashboard / R9 equality for the same period ----
        var dashboard = await service.OwnerDashboardAsync(
            new OwnerDashboardRequest("custom", from, to), FullPermissions, default);
        Assert.NotNull(dashboard.Sales);
        Assert.Equal(1330m, D(dashboard.Sales!.NetSalesText));
        Assert.Equal(30m, D(dashboard.Sales.ServiceIncomeText));
        var salesDetail = await service.SalesDetailAsync(
            new SalesDetailRequest(from, to, store.Id, null, null, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal(1330m, D(salesDetail.Totals.NetSalesPeriodBasisText));
        Assert.Equal(1300m, D(salesDetail.Totals.ProductNetValueText));

        // ---- Bridge Dec 1-11 reconciles to R14 cashflow/position ----
        var bridge = await service.ProfitCashBridgeAsync(
            new ProfitCashBridgeRequest(from, to), FullPermissions, default);
        Assert.Equal(-825m, D(bridge.OperatingResultText));
        Assert.Equal(1225m, D(bridge.CashChangeText));
        Assert.Equal(6000m, D(bridge.CashOpeningText));
        Assert.Equal(7225m, D(bridge.CashClosingText));
        Assert.Equal(D(bridge.CashChangeText),
            D(bridge.ExplainedChangeText) + D(bridge.UnexplainedResidualText));
        Assert.All(bridge.Lines, line =>
            Assert.Contains(line.Classification, new[] { "fact", "derived", "unavailable" }));
        var capex = bridge.CashFacts.Single(x => x.Key == "capex");
        Assert.Equal("unavailable", capex.Classification);
        Assert.Null(capex.AmountText);
        Assert.Equal(20m, D(bridge.CashFacts.Single(x => x.Key == "collections").AmountText));
        Assert.Equal(400m, D(bridge.CashFacts.Single(x => x.Key == "supplierPayments").AmountText));
        Assert.Equal(1000m, D(bridge.Lines.Single(x => x.Key == "ownerCapital").AmountText));

        var cashflow = await service.CashflowAsync(
            new CashflowRequest(from, to, store.Id, null, null, "EGP", null, null, null, 1, 25),
            FullPermissions, default);
        var egp = cashflow.TotalsByCurrency.Single(x => x.Currency == "EGP");
        Assert.Equal(1225m, D(egp.NetChangeText));
        Assert.Equal(20m, D(egp.CollectionsText));
        Assert.Equal(400m, D(egp.SupplierPaymentsText));

        // ---- Masking: no cost / identity / salary / owner permissions ----
        var maskedPermissions = new HashSet<string>(FullPermissions, StringComparer.Ordinal);
        maskedPermissions.Remove("reports.cost.view");
        maskedPermissions.Remove("customers.view");
        maskedPermissions.Remove("employees.salary.view");
        maskedPermissions.Remove("cash.owner-capital.manage");
        var masked = await service.ProfitabilityAsync(Profit("item"), maskedPermissions, default);
        Assert.Null(masked.Totals.NetCogsKnownText);
        Assert.Null(masked.Totals.GrossProfitText);
        Assert.All(masked.Items, row => Assert.Null(row.GrossProfitText));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.ProfitabilityAsync(Profit("item", sortBy: "profit"), maskedPermissions, default));
        var maskedCustomer = await service.ProfitabilityAsync(Profit("customer"), maskedPermissions, default);
        Assert.Contains(maskedCustomer.Items, row => row.Label.Contains("محجوب"));
        var maskedBridge = await service.ProfitCashBridgeAsync(
            new ProfitCashBridgeRequest(from, to), maskedPermissions, default);
        Assert.Equal("unavailable",
            maskedBridge.Lines.Single(x => x.Key == "ownerCapital").Classification);
        Assert.Contains("من غير رأس مال المالك", maskedBridge.CashChangeLabelAr);

        // ---- Export = screen ----
        var csv = await service.ExportProfitabilityCsvAsync(
            Profit("item"), FullPermissions, default);
        Assert.Contains("1300", csv);
        Assert.Contains("420", csv);
        Assert.Contains("فترة الحدوث", csv);
        var maskedCsv = await service.ExportProfitabilityCsvAsync(
            Profit("item"), maskedPermissions, default);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);
        var operatingCsv = await service.ExportOperatingPeriodCsvAsync(
            new OperatingPeriodRequest(from, to, null, null, null, 1, 25), FullPermissions, default);
        Assert.Contains("-825", operatingCsv);
        var bridgeCsv = await service.ExportProfitCashBridgeCsvAsync(
            new ProfitCashBridgeRequest(from, to), FullPermissions, default);
        Assert.Contains("الفرق غير المفسر", bridgeCsv);
        var pdf = await service.ExportProfitabilityPdfAsync(Profit("item"), FullPermissions, default);
        Assert.True(pdf.Length > 4 && Encoding.ASCII.GetString(pdf[..4]) == "%PDF");
        var bridgePdf = await service.ExportProfitCashBridgePdfAsync(
            new ProfitCashBridgeRequest(from, to), FullPermissions, default);
        Assert.True(bridgePdf.Length > 4 && Encoding.ASCII.GetString(bridgePdf[..4]) == "%PDF");
    }
}
