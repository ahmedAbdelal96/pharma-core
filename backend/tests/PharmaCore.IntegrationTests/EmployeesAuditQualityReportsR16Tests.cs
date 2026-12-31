using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Services;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.DuplicateCleanup.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Employees.Services;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.IntegrationTests;

/// <summary>R16 employee activity / audit exceptions / data quality:
/// linked vs unlinked vs unassigned, returns-only actor, return of another
/// employee's sale, discount over current limit, R9/R11/R13/R14 equality,
/// denied audit with secret redaction, duplicate candidate/blocked/merged,
/// catalog R12 equality, migration needs-review, masking, export = screen.</summary>
public sealed class EmployeesAuditQualityReportsR16Tests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }

    private static readonly HashSet<string> FullPermissions = new(StringComparer.Ordinal)
    {
        "reports.operational.view", "reports.financial.view", "sales.receipt.reprint",
        "inventory.stock.view", "inventory.stores.view", "reports.cost.view",
        "reports.export.standard", "customers.view", "customers.financial.view",
        "suppliers.view", "purchases.view", "purchases.financial.view",
        "employees.list.view", "reports.employee.view", "employees.salary.view",
        "cash.summary.view", "cash.balances.view", "identity.audit.view",
        "duplicates.review", "products.catalog.view", "reports.migration.view",
    };

    private static decimal D(string? text) => decimal.Parse(text!, CultureInfo.InvariantCulture);

    [ExpiryReportFact]
    public async Task R16_activity_audit_quality_reconcile_mask_and_export()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var clock = new FixedClock(new DateTimeOffset(2027, 1, 10, 10, 0, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var marker = Guid.NewGuid().ToString("N")[..8];
        var docBase = Random.Shared.Next(1_000_000, 9_000_000);
        DateTimeOffset At(int day, int month = 12, int year = 2026) => new(year, month, day, 10, 0, 0, TimeSpan.Zero);
        DateOnly Day(int day, int month = 12, int year = 2026) => new(year, month, day);
        string Key() => Guid.NewGuid().ToString("N");
        string T(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"صيدلية R16 {marker}", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9) };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة", CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9) };
        var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف R16 {marker}", CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9) };
        var customer = new Customer { Id = Guid.NewGuid(), Code = $"C-{marker}", NameAr = $"عميل {marker}", CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9) };
        var supplier = new Supplier { Id = Guid.NewGuid(), Code = $"S-{marker}", NameAr = $"مورد {marker}", CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9) };
        UserAccount User(string name, decimal? limitPercent = null) => new()
        {
            Id = Guid.NewGuid(), Username = $"{name}-{marker}",
            NormalizedUsername = $"{name}-{marker}".ToUpperInvariant(),
            DisplayName = $"{name} {marker}", Status = AccountStatus.Active,
            MaxSalesDiscountPercent = limitPercent,
            CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9),
        };
        var owner = User("owner");
        var linked = User("linked", 10m);
        var unlinked = User("unlinked");
        var returnsOnly = User("returnsonly");
        var employee = new Employee
        {
            Id = Guid.NewGuid(), NameAr = $"موظف مربوط {marker}", EmployeeCode = $"E-{marker}",
            MonthlySalary = 3000m, Status = EmploymentStatus.Active, UserAccountId = linked.Id,
            CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9),
        };
        var drawer = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = $"درج {marker}", Currency = "EGP", IsActive = true, CreatedAtUtc = At(1, 9), UpdatedAtUtc = At(1, 9), CreatedByUserId = owner.Id };
        db.AddRange(store, box, product, customer, supplier, owner, linked, unlinked,
            returnsOnly, employee, drawer);

        var identity = new StockIdentity
        {
            Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id,
            UnitDefinitionId = box.Id, BatchReference = $"B-{marker}", ExpiryDate = Day(30, 6, 2027),
            BatchIdentityStatus = BatchIdentityStatus.Verified,
            StockIdentityKey = Key(), Provenance = "MODERN",
            CreatedAtUtc = At(1), UpdatedAtUtc = At(1),
        };
        db.Add(identity);
        var receiptMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = product.Id,
            StoreLocationId = store.Id, UnitDefinitionId = box.Id, Quantity = 2m,
            ExactQuantityNumerator = "2", ExactQuantityDenominator = "1",
            MovementType = StockMovementType.Receipt, State = StockMovementState.Posted,
            CostStatus = InventoryCostStatus.Verified, SourceModule = "Inventory",
            SourceDocumentId = marker, SourceLineId = Key(), IdempotencyKey = Key(),
            EffectiveAtUtc = At(1), CreatedAtUtc = At(1), PostedAtUtc = At(1),
        };
        db.Add(receiptMovement);
        var costLayer = new InventoryCostLayer
        {
            Id = Guid.NewGuid(), StockIdentityId = identity.Id,
            SourceStockMovementId = receiptMovement.Id, SourceDocumentId = marker,
            SourceLineId = Key(), Status = InventoryCostStatus.Verified, Currency = "EGP",
            SourceAmount = 160m, OriginalValue = 160m, RemainingValue = 160m,
            OriginalQuantityNumerator = "2", RemainingQuantityNumerator = "2",
            EffectiveAtUtc = At(1), CreatedAtUtc = At(1),
        };
        db.Add(costLayer);

        SaleLine Line(decimal gross, decimal lineDiscount, decimal invoiceDiscount, decimal total,
            bool isOverride = false, decimal originalUnitPrice = 0m) => new()
        {
            Id = Guid.NewGuid(), LineNumber = 1, CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            StockIdentityId = identity.Id, PriceId = Guid.NewGuid(), PackagingDefinitionId = Guid.NewGuid(),
            ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = box.NameAr,
            QuantityText = "1", ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
            UnitPrice = gross, UnitPriceText = T(gross),
            OriginalUnitPrice = isOverride ? originalUnitPrice : gross,
            OriginalUnitPriceText = T(isOverride ? originalUnitPrice : gross),
            IsPriceOverride = isOverride,
            GrossAmount = gross, GrossAmountText = T(gross),
            LineDiscountAmount = lineDiscount, LineDiscountAmountText = T(lineDiscount),
            AllocatedInvoiceDiscountAmount = invoiceDiscount,
            AllocatedInvoiceDiscountAmountText = T(invoiceDiscount),
            LineTotal = total, LineTotalText = T(total),
            CostStatus = InventoryCostStatus.Verified, CostAmount = 80m,
        };
        SaleDocument Sale(long number, DateTimeOffset postedAt, Guid? actorId,
            decimal subtotal, decimal lineDiscount, decimal invoiceDiscount, decimal service,
            decimal total, SaleLine line)
        {
            var sale = new SaleDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = number, StoreLocationId = store.Id,
                CustomerId = customer.Id, Status = SaleDocumentStatus.Posted, Currency = "EGP",
                Total = total, TotalText = T(total), Subtotal = subtotal, SubtotalText = T(subtotal),
                LineDiscountTotal = lineDiscount, LineDiscountTotalText = T(lineDiscount),
                InvoiceDiscountAmount = invoiceDiscount, InvoiceDiscountAmountText = T(invoiceDiscount),
                AdditionalChargeTotal = service, AdditionalChargeTotalText = T(service),
                IdempotencyKey = Key(), RequestFingerprint = marker, ActorUserId = actorId,
                CreatedAtUtc = postedAt, PostedAtUtc = postedAt, ReceiptSnapshotJson = "{}",
            };
            line.SaleDocumentId = sale.Id;
            sale.Lines.Add(line);
            db.Add(sale);
            return sale;
        }

        // Linked sale: gross 135, discount 35 (25.9% > current 10% limit),
        // override delta 15, product net 100, service 30, total 130.
        var lineA = Line(135m, 15m, 20m, 100m, isOverride: true, originalUnitPrice: 150m);
        var sale1 = Sale(docBase + 1, At(10), linked.Id, 135m, 15m, 20m, 30m, 130m, lineA);
        // Unassigned sale 50.
        var lineB = Line(50m, 0m, 0m, 50m);
        Sale(docBase + 2, At(11), null, 50m, 0m, 0m, 0m, 50m, lineB);

        SaleReturn Return(long number, Guid? originalSaleId, Guid? actorId, decimal refund,
            SaleReturnLine line)
        {
            var ret = new SaleReturn
            {
                Id = Guid.NewGuid(), DocumentNumber = number, OriginalSaleId = originalSaleId,
                CustomerId = customer.Id, StoreLocationId = store.Id, Status = SaleReturnStatus.Posted,
                RefundMethod = "CashDrawer", TotalRefundAmount = refund, IdempotencyKey = Key(),
                RequestFingerprint = marker, Reason = "مرتجع اختبار", ActorUserId = actorId,
                CreatedAtUtc = At(12),
            };
            line.SaleReturnId = ret.Id;
            ret.Lines.Add(line);
            db.Add(ret);
            return ret;
        }
        SaleReturnLine ReturnLine(Guid? originalLineId) => new()
        {
            Id = Guid.NewGuid(), OriginalSaleLineId = originalLineId, CatalogProductId = product.Id,
            UnitDefinitionId = box.Id, QuantityText = "0.5", ExactQuantityNumerator = "1",
            ExactQuantityDenominator = "2", Disposition = ReturnDisposition.Available,
            RefundAmountText = "50",
        };
        // Returns-only actor returns half of linked's sale: commercial 50,
        // and it is a return of another employee's sale.
        Return(docBase + 11, sale1.Id, returnsOnly.Id, 50m, ReturnLine(lineA.Id));
        // Unlinked return without invoice: commercial unknown.
        Return(docBase + 12, null, unlinked.Id, 20m, ReturnLine(null));

        db.Add(new HeldSale
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, CustomerId = customer.Id,
            Status = HeldSaleStatus.Held, PaymentMethod = "CashDrawer",
            CreatedByUserId = linked.Id, UpdatedByUserId = linked.Id,
            CreatedAtUtc = At(12), UpdatedAtUtc = At(12),
        });

        var purchase = new PurchaseDocument
        {
            Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id,
            InvoiceNumber = $"P-{marker}", InvoiceDate = Day(5), Status = PurchaseDocumentStatus.Posted,
            Subtotal = 800m, GrandTotal = 800m, IdempotencyKey = Key(),
            CreatedByUserId = unlinked.Id, PostedByUserId = unlinked.Id, PostedAtUtc = At(6),
            CreatedAtUtc = At(5), UpdatedAtUtc = At(6),
        };
        var heldPurchase = new PurchaseDocument
        {
            Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id,
            InvoiceNumber = $"PH-{marker}", InvoiceDate = Day(7), Status = PurchaseDocumentStatus.Held,
            Subtotal = 300m, GrandTotal = 300m, IdempotencyKey = Key(),
            CreatedByUserId = linked.Id, HeldByUserId = linked.Id, HeldAtUtc = At(7),
            CreatedAtUtc = At(7), UpdatedAtUtc = At(7),
        };
        db.AddRange(purchase, heldPurchase, new PurchaseReturnDocument
        {
            Id = Guid.NewGuid(), PurchaseDocumentId = purchase.Id, SupplierId = supplier.Id,
            StoreLocationId = store.Id, IdempotencyKey = Key(),
            Status = PurchaseReturnStatus.Posted, Reason = "تالف",
            FinancialStatus = "FinancialPostingPending",
            PostedAtUtc = At(13), CreatedByUserId = linked.Id,
            CreatedAtUtc = At(13), UpdatedAtUtc = At(13),
        });

        // Stocktake shortage 2 -> 1 with verified cost -80; loss -1 cost -80.
        var session = new StockCountSession
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id,
            Status = StockCountSessionStatus.Approved, Kind = StockCountKind.Random,
            CreatedByUserId = linked.Id, CreatedAtUtc = At(14), UpdatedAtUtc = At(14),
        };
        var countItem = new StockCountItem
        {
            Id = Guid.NewGuid(), StockCountSessionId = session.Id, CatalogProductId = product.Id,
            Status = StockCountItemStatus.Posted, IdempotencyKey = Key(),
            RequestFingerprint = marker, ExpectedFingerprint = marker,
            BeforeExactNumerator = "2", BeforeExactDenominator = "1",
            AfterExactNumerator = "1", AfterExactDenominator = "1",
            CountedByUserId = linked.Id, CountedAtUtc = At(14),
        };
        db.AddRange(session, countItem);
        StockMovement Movement(StockMovementType type, decimal qty, Guid? actor,
            InventoryLossReason? lossReason, Guid? countItemId, DateTimeOffset at)
        {
            var movement = new StockMovement
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = product.Id,
                StoreLocationId = store.Id, UnitDefinitionId = box.Id, Quantity = qty,
                ExactQuantityNumerator = T(Math.Abs(qty)), ExactQuantityDenominator = "1",
                MovementType = type, State = StockMovementState.Posted,
                LossReason = lossReason, CostStatus = InventoryCostStatus.Verified,
                SourceModule = "Inventory", SourceDocumentId = marker, SourceLineId = Key(),
                IdempotencyKey = Key(), ActorUserId = actor, StockCountItemId = countItemId,
                EffectiveAtUtc = at, CreatedAtUtc = at, PostedAtUtc = at,
            };
            db.Add(movement);
            db.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = identity.Id, CostLayerId = costLayer.Id,
                Kind = InventoryCostMovementKind.Adjustment, Status = InventoryCostStatus.Verified,
                QuantityNumerator = "1", QuantityDenominator = "1", Amount = -80m,
                IdempotencyKey = Key(), EffectiveAtUtc = at, CreatedAtUtc = at,
            });
            return movement;
        }
        Movement(StockMovementType.Adjustment, -1m, linked.Id,
            InventoryLossReason.CountCorrection, countItem.Id, At(14));
        Movement(StockMovementType.Adjustment, -1m, unlinked.Id,
            InventoryLossReason.DamageWriteOff, null, At(15));

        db.Add(new ProductSalePrice
        {
            Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            Price = 140m, Currency = "EGP", Status = SalePriceStatus.Active,
            EffectiveFromUtc = At(16), CreatedByUserId = linked.Id, CreatedAtUtc = At(16),
        });
        db.Add(new ProductLabelPrintQueueItem
        {
            Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            PriceTextSnapshot = "140", ItemCodeSnapshot = $"ITEM-{marker}",
            SupplierCodeSnapshot = "1", Quantity = 3,
            Status = ProductLabelQueueStatus.Printed, Source = "Manual",
            CreatedByUserId = linked.Id, CreatedAtUtc = At(16),
            PrintedByUserId = linked.Id, PrintedAtUtc = At(16),
        });

        AccountMovement Move(FinancialMovementType type, decimal amount, DateOnly? date,
            Guid actor, string classification)
        {
            var movement = new AccountMovement
            {
                Id = Guid.NewGuid(), AccountId = drawer.Id, Account = drawer,
                MovementType = type, Amount = amount, AmountText = T(amount),
                SourceModule = "CashFinancial", SourceDocumentId = Key(),
                IdempotencyKey = Key(), BusinessDate = date,
                ClassificationCode = classification, ActorUserId = actor,
                CreatedAtUtc = At(17),
                ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable,
            };
            db.Add(movement);
            return movement;
        }
        Move(FinancialMovementType.CustomerCollection, 70m, Day(17), linked.Id, "CUSTOMER_COLLECTION");
        Move(FinancialMovementType.SupplierPayment, -200m, Day(17), unlinked.Id, "SUPPLIER_PAYMENT");
        Move(FinancialMovementType.CustomerCollection, 999m, null, linked.Id, "CUSTOMER_COLLECTION");

        var rent = await db.FinancialCategories.SingleAsync(c => c.Code == "RENT");
        var salaries = await db.FinancialCategories.SingleAsync(c => c.Code == "SALARIES");
        FinancialDocument Document(FinancialCategory category, decimal amount, Guid actor)
        {
            var document = new FinancialDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = $"FD-{Key()[..8]}",
                Kind = FinancialDocumentKind.Expense, CategoryId = category.Id,
                AccountId = drawer.Id, BusinessDate = Day(18), Amount = amount,
                AmountText = T(amount), Description = "مستند اختبار",
                Status = FinancialDocumentStatus.Posted, IdempotencyKey = Key(),
                CreatedByUserId = actor, PostedByUserId = actor,
                CreatedAtUtc = At(18), PostedAtUtc = At(18),
            };
            var movement = Move(FinancialMovementType.Expense, -amount, Day(18), actor, category.Code);
            document.MovementId = movement.Id;
            db.Add(document);
            return document;
        }
        Document(rent, 200m, linked.Id);
        var salaryDoc = Document(salaries, 500m, owner.Id);
        var obligation = new MonthlySalaryObligation
        {
            Id = Guid.NewGuid(), EmployeeId = employee.Id, Year = 2026, Month = 12,
            AgreedAmount = 3000m, CreatedAtUtc = At(1), CreatedByUserId = owner.Id,
        };
        db.Add(obligation);
        db.Add(new SalaryPayment
        {
            Id = Guid.NewGuid(), ObligationId = obligation.Id,
            FinancialDocumentId = salaryDoc.Id, Amount = 500m, PaymentDate = Day(18),
            IdempotencyKey = Key(), CreatedByUserId = owner.Id, CreatedAtUtc = At(18),
        });

        db.Add(new CashierShift
        {
            Id = Guid.NewGuid(), AccountId = drawer.Id, CashierUserId = linked.Id,
            BusinessDate = Day(19), OpeningCount = 100m, OpeningCountText = "100",
            ExpectedClosing = 200m, CountedClosing = 190m, Variance = -10m,
            VarianceText = "-10", Status = CashierShiftStatus.Closed,
            OpenedAtUtc = At(19), ClosedAtUtc = At(19),
        });
        db.Add(new CashierShift
        {
            Id = Guid.NewGuid(), AccountId = drawer.Id, CashierUserId = linked.Id,
            BusinessDate = Day(20), OpeningCount = 100m, OpeningCountText = "100",
            Status = CashierShiftStatus.Open, OpenedAtUtc = At(20),
        });

        // Duplicate candidates: same-name customers (candidate) and same-name
        // legacy customers (blocked). Names unique to this marker.
        Customer DupCustomer(string code, string name, string? legacyId) => new()
        {
            Id = Guid.NewGuid(), Code = code, NameAr = name, LegacySourceId = legacyId,
            CreatedAtUtc = At(21), UpdatedAtUtc = At(21),
        };
        var dupA = DupCustomer($"DA-{marker}", $"عميل مكرر {marker}", null);
        var dupB = DupCustomer($"DB-{marker}", $"عميل مكرر {marker}", null);
        var legacyA = DupCustomer($"LA-{marker}", $"عميل قديم {marker}", $"L1-{marker}");
        var legacyB = DupCustomer($"LB-{marker}", $"عميل قديم {marker}", $"L2-{marker}");
        db.AddRange(dupA, dupB, legacyA, legacyB);
        db.Add(new DuplicateMerge
        {
            Id = Guid.NewGuid(), EntityType = "Customer", LoserId = Guid.NewGuid(),
            SurvivorId = dupA.Id, IdempotencyKey = Key(), RequestFingerprint = marker,
            Reason = "دمج اختبار", BeforeJson = "{}", RepointCountsJson = "{}",
            ChoicesJson = "{}", CreatedByUserId = linked.Id, CreatedAtUtc = At(22),
        });

        // Audit: denied + sensitive success with secret keys + unassigned.
        db.Add(new SecurityAuditLog
        {
            Id = Guid.NewGuid(), EventType = "AUTHORIZATION_DENIED", Module = "identity",
            Action = "permission_grant", ResourceType = "http_endpoint",
            ResourceId = "/api/reports/employee-activity", ActorUserId = unlinked.Id,
            Result = "DENIED", Reason = "صلاحية ناقصة", IpAddress = "10.0.0.1",
            SessionId = Guid.NewGuid(), OccurredAtUtc = At(23),
        });
        db.Add(new SecurityAuditLog
        {
            Id = Guid.NewGuid(), EventType = "PRICE_CHANGED", Module = "products",
            Action = "price_update", ResourceType = "catalog_product",
            ResourceId = product.Id.ToString(), ActorUserId = linked.Id,
            Result = "SUCCESS", Reason = "تغيير سعر",
            BeforeJson = "{\"price\":135,\"passwordHash\":\"SECRET-VALUE-1\",\"apiToken\":\"SECRET-VALUE-2\"}",
            AfterJson = "{\"price\":140,\"passwordHash\":\"SECRET-VALUE-3\"}",
            OccurredAtUtc = At(23),
        });
        db.Add(new SecurityAuditLog
        {
            Id = Guid.NewGuid(), EventType = "LOGIN_FAILED", Module = "identity",
            Action = "login", Result = "FAILURE", ActorUserId = null,
            OccurredAtUtc = At(23),
        });

        // Migration needs-review.
        var run = new LegacyImportRun
        {
            Id = Guid.NewGuid(), BackupFileName = "hidden.bak", SourceLineageId = marker,
            SourceDatabaseName = "legacy", BackupFingerprint = marker,
            MappingVersion = "v1", Status = LegacyImportRunStatus.Completed,
            StartedAtUtc = At(24), CompletedAtUtc = At(24), UpdatedAtUtc = At(24),
        };
        db.Add(run);
        db.Add(new LegacyImportChange
        {
            Id = Guid.NewGuid(), RunId = run.Id, Domain = "Products",
            SourceTable = "Products", SourceRecordId = marker,
            ChangeKind = LegacyImportChangeKind.NeedsReview,
            ReviewReason = "محتاج مراجعة", CreatedAtUtc = At(24),
        });

        await db.SaveChangesAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db,
                Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new CashFinancialReportingReader(db, calendar),
            new EmployeeReportingReader(db));

        var from = Day(1); var to = Day(31);
        var activity = await service.EmployeeActivityAsync(
            new EmployeeActivityRequest(from, to, store.Id, null, null, marker, "lastActivity", "desc", 1, 25),
            FullPermissions, default);
        // Store filter excludes price/label/merge/audit; use unfiltered for those.
        var allActivity = await service.EmployeeActivityAsync(
            new EmployeeActivityRequest(from, to, null, null, null, marker, "lastActivity", "desc", 1, 25),
            FullPermissions, default);

        var linkedRow = allActivity.Items.Single(x => x.ActorUserId == linked.Id);
        Assert.Equal("linked", linkedRow.LinkStatus);
        Assert.Equal(employee.Id, linkedRow.EmployeeId);
        Assert.Equal(130m, D(linkedRow.InvoiceTotalText));
        Assert.Equal(35m, D(linkedRow.DiscountText));
        Assert.Equal(1, linkedRow.OverrideLineCount);
        Assert.Equal(15m, D(linkedRow.OverrideDeltaText));
        Assert.Equal(1, linkedRow.InvoicesOverCurrentLimit);
        Assert.Equal(1, linkedRow.HeldSalesStillHeldCount);
        Assert.Equal(1, linkedRow.PurchaseHeldNowCount);
        Assert.Equal(300m, D(linkedRow.PurchaseHeldNowValueText));
        Assert.Equal(1, linkedRow.PurchaseReturnUnresolvedCount);
        Assert.Equal(1, linkedRow.StocktakeShortageCount);
        Assert.Equal(-80m, D(linkedRow.StocktakeKnownNetVarianceValueText));
        Assert.Equal(1, linkedRow.PriceChangeCount);
        Assert.Equal(1, linkedRow.LabelPrintedCount);
        Assert.Equal(3, linkedRow.LabelPrintedQuantity);
        Assert.Equal(70m, D(linkedRow.CollectionsNetText));
        Assert.Equal(200m, D(linkedRow.ExpensesNetText));
        Assert.Equal(2, linkedRow.ShiftCount);
        Assert.Equal(-10m, D(linkedRow.ShiftVarianceNetText));
        Assert.Equal(1, linkedRow.ForgottenShiftCount);
        Assert.Equal(1, linkedRow.DuplicateMergeCount);
        Assert.Equal(1, linkedRow.AuditExceptionCount); // sensitive price success

        var returnsOnlyRow = allActivity.Items.Single(x => x.ActorUserId == returnsOnly.Id);
        Assert.Equal("unlinked", returnsOnlyRow.LinkStatus);
        Assert.Equal(0, returnsOnlyRow.SalesInvoiceCount);
        Assert.Equal(1, returnsOnlyRow.ReturnCount);
        Assert.Equal(50m, D(returnsOnlyRow.ReturnsCommercialKnownText));
        Assert.Equal(1, returnsOnlyRow.ReturnsOthersCount);

        var unlinkedRow = allActivity.Items.Single(x => x.ActorUserId == unlinked.Id);
        Assert.Equal("unlinked", unlinkedRow.LinkStatus);
        Assert.Null(unlinkedRow.EmployeeId);
        Assert.Equal(1, unlinkedRow.ReturnsWithoutInvoiceCount);
        Assert.Equal(1, unlinkedRow.ReturnsUnknownLineCount);
        Assert.Equal(800m, D(unlinkedRow.PurchasePostedValueText));
        Assert.Equal(1, unlinkedRow.LossMovementCount);
        Assert.Equal(80m, D(unlinkedRow.KnownLossValueText));
        Assert.Equal(-200m, D(unlinkedRow.SupplierPaymentsNetText));
        Assert.Equal(1, unlinkedRow.DeniedCount);

        var ownerRow = allActivity.Items.Single(x => x.ActorUserId == owner.Id);
        Assert.Equal(500m, D(ownerRow.SalaryDocumentsText));
        Assert.Equal(0m, D(ownerRow.ExpensesNetText)); // salary not double-counted

        // Unassigned appears without search (search is identity-scoped).
        var unfiltered = await service.EmployeeActivityAsync(
            new EmployeeActivityRequest(from, to, store.Id, null, "unassigned", null, null, null, 1, 25),
            FullPermissions, default);
        var unassignedRow = Assert.Single(unfiltered.Items);
        Assert.Equal("unassigned", unassignedRow.LinkStatus);
        Assert.Equal(50m, D(unassignedRow.InvoiceTotalText));

        // Totals = R9/R11/R13/R14 for the same period/store (no actor search,
        // so the unassigned sale is included on both sides).
        var storeActivity = await service.EmployeeActivityAsync(
            new EmployeeActivityRequest(from, to, store.Id, null, null, null, null, null, 1, 100),
            FullPermissions, default);
        activity = storeActivity;
        var salesDetail = await service.SalesDetailAsync(
            new SalesDetailRequest(from, to, store.Id, null, null, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal(D(salesDetail.Totals.GrossInvoiceValueText), D(activity.Totals.InvoiceTotalText));
        var returns = await service.SalesReturnsAsync(
            new SalesReturnsRequest(from, to, store.Id, null, null, null, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal(returns.Totals.ReturnCount, activity.Totals.ReturnCount);
        Assert.Equal(D(returns.Totals.KnownCommercialValueText), D(activity.Totals.ReturnsCommercialKnownText));
        Assert.Equal(returns.Totals.UnknownCommercialLineCount, activity.Totals.ReturnsUnknownLineCount);
        var purchases = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, null, null, null, store.Id, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal(purchases.Totals.InvoiceCount, activity.Totals.PurchasePostedCount);
        Assert.Equal(D(purchases.Totals.ValueText), D(activity.Totals.PurchasePostedValueText));
        var stocktake = await service.StocktakeVariancesAsync(
            new StocktakeVariancesRequest(from, to, null, store.Id, null, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal(stocktake.Totals.ShortageItemCount, activity.Totals.StocktakeShortageCount);
        Assert.Equal(D(stocktake.Totals.KnownNetVarianceValueText),
            D(activity.Totals.StocktakeKnownNetVarianceValueText));
        var losses = await service.InventoryLossesAsync(
            new InventoryLossesRequest(from, to, store.Id, null), FullPermissions, default);
        Assert.Equal(losses.TotalCount, activity.Totals.LossMovementCount);
        Assert.Equal(D(losses.KnownLossValueText), D(activity.Totals.KnownLossValueText));
        var cashflow = await service.CashflowAsync(
            new CashflowRequest(from, to, store.Id, null, null, "EGP", null, null, null, 1, 25),
            FullPermissions, default);
        var egp = cashflow.TotalsByCurrency.Single(x => x.Currency == "EGP");
        Assert.Equal(D(egp.CollectionsText), D(activity.Totals.CollectionsNetText));
        Assert.Equal(D(egp.SupplierPaymentsText), -D(activity.Totals.SupplierPaymentsNetText));
        Assert.Equal(1, activity.Totals.UndatedCashMovementCount);

        // Audit exceptions: denied + sensitive + unassigned failure.
        var audit = await service.AuditExceptionsAsync(
            new AuditExceptionsRequest(from, to, null, null, null, null, null, true, marker, null, null, 1, 25),
            FullPermissions, default);
        // Search by marker only matches resource ids containing it; use period-only below.
        var auditAll = await service.AuditExceptionsAsync(
            new AuditExceptionsRequest(from, to, null, null, null, null, null, true, null, null, null, 1, 100),
            FullPermissions, default);
        var denied = auditAll.Items.Single(x => x.Result == "DENIED" && x.ActorUserId == unlinked.Id);
        Assert.True(denied.IsException);
        var price = auditAll.Items.Single(x => x.Action == "price_update" && x.ActorUserId == linked.Id);
        Assert.True(price.IsSensitive);
        Assert.Contains("135", price.BeforeSummaryAr);
        Assert.Contains("140", price.AfterSummaryAr);
        Assert.DoesNotContain("SECRET-VALUE", price.BeforeSummaryAr + price.AfterSummaryAr + price.ChangeSummaryAr);
        Assert.DoesNotContain("passwordHash", price.BeforeSummaryAr + price.AfterSummaryAr);
        Assert.Contains(auditAll.Items, x => x.LinkStatus == "unassigned" && x.Result == "FAILURE");
        Assert.True(auditAll.Totals.DeniedCount >= 1);
        Assert.NotEmpty(auditAll.ByActor);
        Assert.NotEmpty(auditAll.ByAction);
        _ = audit;

        // Data quality.
        var quality = await service.DataQualityAsync(
            new DataQualityRequest(from, to, null, null, null, marker, null, null, 1, 100),
            FullPermissions, default);
        Assert.Contains(quality.Items, x => x.Status == "candidate"
            && x.LeftName!.Contains("عميل مكرر"));
        Assert.Contains(quality.Items, x => x.Status == "blocked-legacy"
            && x.LeftName!.Contains("عميل قديم"));
        Assert.True(quality.Totals.DuplicateCandidateCount >= 1);
        Assert.True(quality.Totals.DuplicateBlockedLegacyCount >= 1);
        Assert.True(quality.Totals.DuplicateMergedCount >= 1);
        Assert.True(quality.Totals.MigrationNeedsReviewCount >= 1);
        var catalog = await service.CatalogQualityAsync(
            new CatalogQualityRequest(null, null, null, null, "product", "asc", 1, 1),
            FullPermissions, default);
        Assert.Equal(catalog.Totals.IssueCount, quality.Totals.CatalogIssueCount);
        Assert.Equal(catalog.Totals.CriticalCount, quality.Totals.CatalogCriticalCount);
        Assert.Equal(catalog.Totals.ProductCount, quality.Totals.CatalogProductCount);

        // Masking: no identity/cost/financial/salary.
        var maskedPermissions = new HashSet<string>(FullPermissions, StringComparer.Ordinal);
        maskedPermissions.Remove("employees.list.view");
        maskedPermissions.Remove("reports.employee.view");
        maskedPermissions.Remove("reports.cost.view");
        maskedPermissions.Remove("purchases.financial.view");
        maskedPermissions.Remove("reports.financial.view");
        maskedPermissions.Remove("cash.summary.view");
        maskedPermissions.Remove("employees.salary.view");
        var masked = await service.EmployeeActivityAsync(
            new EmployeeActivityRequest(from, to, null, null, null, null, null, null, 1, 25),
            maskedPermissions, default);
        var maskedRow = Assert.Single(masked.Items);
        Assert.Equal("masked", maskedRow.LinkStatus);
        Assert.Null(maskedRow.ActorUserId);
        Assert.Null(maskedRow.PurchasePostedValueText);
        Assert.Null(maskedRow.StocktakeKnownNetVarianceValueText);
        Assert.Null(maskedRow.CollectionsNetText);
        Assert.Null(maskedRow.SalaryDocumentsText);
        Assert.Null(masked.Totals.PurchasePostedValueText);
        Assert.Equal(activity.Totals.SalesInvoiceCount, masked.Totals.SalesInvoiceCount);
        await Assert.ThrowsAnyAsync<Exception>(() => service.EmployeeActivityAsync(
            new EmployeeActivityRequest(from, to, null, linked.Id, null, null, null, null, 1, 25),
            maskedPermissions, default));
        var maskedAudit = await service.AuditExceptionsAsync(
            new AuditExceptionsRequest(from, to, null, null, null, null, null, true, null, null, null, 1, 100),
            maskedPermissions, default);
        Assert.All(maskedAudit.Items, row =>
        {
            Assert.Null(row.ActorUserId);
            Assert.Equal("masked", row.LinkStatus);
        });

        // Export = screen, masked stays masked, secrets never exported.
        var csv = await service.ExportEmployeeActivityCsvAsync(
            new EmployeeActivityRequest(from, to, null, null, null, marker, null, null, 1, 25),
            FullPermissions, default);
        Assert.Contains("130", csv);
        Assert.Contains("نشاط الموظفين", csv);
        var maskedCsv = await service.ExportEmployeeActivityCsvAsync(
            new EmployeeActivityRequest(from, to, null, null, null, null, null, null, 1, 25),
            maskedPermissions, default);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);
        var auditCsv = await service.ExportAuditExceptionsCsvAsync(
            new AuditExceptionsRequest(from, to, null, null, null, null, null, true, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.DoesNotContain("SECRET-VALUE", auditCsv);
        Assert.DoesNotContain("10.0.0.1", auditCsv);
        var qualityCsv = await service.ExportDataQualityCsvAsync(
            new DataQualityRequest(from, to, null, null, null, marker, null, null, 1, 25),
            FullPermissions, default);
        Assert.Contains("مرشح للدمج", qualityCsv);
        var pdf = await service.ExportEmployeeActivityPdfAsync(
            new EmployeeActivityRequest(from, to, null, null, null, marker, null, null, 1, 25),
            FullPermissions, default);
        Assert.True(pdf.Length > 4 && Encoding.ASCII.GetString(pdf[..4]) == "%PDF");
        var auditPdf = await service.ExportAuditExceptionsPdfAsync(
            new AuditExceptionsRequest(from, to, null, null, null, null, null, true, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.True(auditPdf.Length > 4 && Encoding.ASCII.GetString(auditPdf[..4]) == "%PDF");
        var qualityPdf = await service.ExportDataQualityPdfAsync(
            new DataQualityRequest(from, to, null, null, null, marker, null, null, 1, 25),
            FullPermissions, default);
        Assert.True(qualityPdf.Length > 4 && Encoding.ASCII.GetString(qualityPdf[..4]) == "%PDF");
    }
}
