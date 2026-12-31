using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R11 suppliers/purchases: علينا/لنا netted per supplier, dashboard =
/// suppliers report = aging = statement closing, cash invoice with no net
/// payable increase, bonus payable on paid units only, partial receipt counts
/// invoice once, held excluded, return at original terms, reversal nets,
/// masking and export = screen.</summary>
public sealed class SuppliersPurchasesReportsR11Tests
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
        "suppliers.view",
    };

    [ExpiryReportFact]
    public async Task R11_supplier_purchase_reports_reconcile_with_dashboard_aging_statement_and_exports()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 30, 23, 30, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        Assert.Equal(new DateOnly(2026, 12, 31), calendar.GetBusinessDate(clock.UtcNow)); // Cairo boundary
        var marker = Guid.NewGuid().ToString("N")[..8];
        DateTimeOffset At(int month, int day) => new(2026, month, day, 10, 0, 0, TimeSpan.Zero);
        DateOnly Day(int month, int day) => new(2026, month, day);
        string Key() => Guid.NewGuid().ToString("N");

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن R11 {marker}", Lifecycle = StoreLocationLifecycle.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"علبة-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"شريط-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"صنف R11 {marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var buyer = new UserAccount
        {
            Id = Guid.NewGuid(), Username = $"buyer-{marker}", NormalizedUsername = $"BUYER-{marker}",
            DisplayName = $"مشتريات {marker}", Status = AccountStatus.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        var drawer = new FinancialAccount
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer,
            Name = $"درج {marker}", Currency = "EGP", IsActive = true, IsDefault = true,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        Supplier Sup(string suffix, string name, SupplierLifecycle lifecycle = SupplierLifecycle.Active, decimal? limit = null) => new()
        {
            Id = Guid.NewGuid(), Code = $"{suffix}-{marker}", NameAr = $"{name} {marker}",
            Phone = "01000000000", Mobile = "01111111111", Address = "شارع الاختبار",
            Lifecycle = lifecycle, MaxPayableLimit = limit,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        var a = Sup("A", "مورد ألف");                                        // علينا 70 after return/payment/undated
        var b = Sup("B", "مورد باء", limit: 1000m);                          // cash 900 + credit 400 partial receipt
        var c = Sup("C", "مورد جيم", SupplierLifecycle.Blocked, 300m);       // علينا 500 over limit, from November
        var d = Sup("D", "مورد دال", SupplierLifecycle.Inactive);            // opening 200, reversal, لنا 35
        var e = Sup("E", "مورد هاء");                                        // held + posting-failed only
        var f = Sup("F", "مورد واو");                                        // paid, return credit, refund FIFO, لنا 70
        db.AddRange(store, box, strip, product, buyer, drawer, a, b, c, d, e, f);

        StockIdentity Identity(UnitDefinition unit)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id,
                UnitDefinitionId = unit.Id, BatchIdentityStatus = BatchIdentityStatus.NotSupplied,
                StockIdentityKey = Key(), Provenance = "MODERN",
                CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            };
            db.Add(identity);
            return identity;
        }

        (PurchaseDocument Doc, PurchaseLine Line) Purchase(
            Supplier supplier, string number, string mode, decimal paid, DateOnly invoiceDate,
            PurchaseDocumentStatus status, UnitDefinition unit, string qty, string? bonus,
            decimal? publicPrice, decimal? discountPercent, decimal unitCost, decimal lineTotal,
            decimal charges = 0m, DateTimeOffset? heldAt = null)
        {
            var doc = new PurchaseDocument
            {
                Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id,
                InvoiceNumber = $"INV-{marker}-{number}", SupplierInvoiceNumber = $"SUP-{number}",
                PaymentMode = mode, PaidAmount = paid, InvoiceDate = invoiceDate, Status = status,
                Subtotal = lineTotal, DiscountTotal = 0m, ChargesTotal = charges,
                GrandTotal = lineTotal + charges, IdempotencyKey = Key(),
                CreatedByUserId = buyer.Id, PostedByUserId = buyer.Id,
                PostedAtUtc = status == PurchaseDocumentStatus.Posted ? invoiceDate.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc) : null,
                HeldAtUtc = heldAt,
                CreatedAtUtc = invoiceDate.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc),
                UpdatedAtUtc = heldAt ?? invoiceDate.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc),
            };
            var line = new PurchaseLine
            {
                Id = Guid.NewGuid(), PurchaseDocumentId = doc.Id, LineNumber = 1,
                CatalogProductId = product.Id, UnitDefinitionId = unit.Id,
                QuantityText = qty, BonusQuantityText = bonus,
                PublicPrice = publicPrice, DiscountPercent = discountPercent,
                UnitCost = unitCost, LineTotal = lineTotal,
            };
            db.AddRange(doc, line);
            return (doc, line);
        }

        GoodsReceiptLine Receipt(PurchaseDocument doc, PurchaseLine line, UnitDefinition unit,
            string qty, string? bonus, decimal? cost, DateTimeOffset postedAt)
        {
            var receipt = new GoodsReceipt
            {
                Id = Guid.NewGuid(), PurchaseDocumentId = doc.Id, IdempotencyKey = Key(),
                Status = GoodsReceiptStatus.Posted, FinancialStatus = "SupplierCreditPosted",
                PostedAtUtc = postedAt, CreatedByUserId = buyer.Id,
                CreatedAtUtc = postedAt, UpdatedAtUtc = postedAt,
            };
            var receiptLine = new GoodsReceiptLine
            {
                Id = Guid.NewGuid(), GoodsReceiptId = receipt.Id, PurchaseLineId = line.Id,
                StockIdentityId = Identity(unit).Id, UnitDefinitionId = unit.Id,
                QuantityText = qty, BonusQuantityText = bonus,
                CostStatus = cost.HasValue ? "Verified" : "Unknown", CostAmount = cost,
            };
            db.AddRange(receipt, receiptLine);
            return receiptLine;
        }

        SupplierPayable Payable(Supplier supplier, string source, decimal original, decimal outstanding,
            DateOnly businessDate, DateTimeOffset createdAt)
        {
            var payable = new SupplierPayable
            {
                Id = Guid.NewGuid(), SupplierId = supplier.Id, SourceDocumentId = source,
                OriginalAmount = original, OutstandingAmount = outstanding,
                OriginalAmountText = original.ToString("0.####"), OutstandingAmountText = outstanding.ToString("0.####"),
                IdempotencyKey = Key(), BusinessDate = businessDate,
                CreatedAtUtc = createdAt, UpdatedAtUtc = createdAt,
            };
            db.Add(payable);
            return payable;
        }

        AccountMovement Movement(Supplier supplier, FinancialMovementType type, decimal amount,
            DateOnly? businessDate, DateTimeOffset createdAt, Guid? reverses = null)
        {
            var movement = new AccountMovement
            {
                Id = Guid.NewGuid(), AccountId = drawer.Id, MovementType = type, Amount = amount,
                AmountText = amount.ToString("0.####"), SourceModule = "SuppliersPurchases",
                SourceDocumentId = $"SUPPLIER:{supplier.Id}", IdempotencyKey = Key(),
                BusinessDate = businessDate, ReversesMovementId = reverses,
                ActorUserId = buyer.Id, CreatedAtUtc = createdAt,
            };
            db.Add(movement);
            return movement;
        }

        void Allocate(AccountMovement movement, SupplierPayable payable, decimal amount, DateTimeOffset createdAt)
            => db.Add(new SupplierPaymentAllocation
            {
                Id = Guid.NewGuid(), AccountMovementId = movement.Id, SupplierPayableId = payable.Id,
                Amount = amount, AmountText = amount.ToString("0.####"), CreatedAtUtc = createdAt,
            });

        // A: public 100 @20% = 80 net; buy 10 + 2 bonus => stock 12, payable 800.
        var (docA, lineA) = Purchase(a, "A1", "Credit", 0m, Day(12, 5), PurchaseDocumentStatus.Posted,
            box, "10", "2", 100m, 20m, 80m, 800m);
        var receiptLineA = Receipt(docA, lineA, box, "10", "2", 800m, At(12, 5));
        var payableA = Payable(a, docA.Id.ToString(), 800m, 70m, Day(12, 5), At(12, 5));
        db.Add(new SupplierProductAssociation
        {
            Id = Guid.NewGuid(), SupplierId = a.Id, CatalogProductId = product.Id,
            LastPublicPrice = 100m, LastDiscountPercent = 20m, LastBuyPrice = 80m,
            LastTermsAtUtc = At(12, 5), LastPurchaseLineId = lineA.Id,
            CreatedAtUtc = At(12, 5), UpdatedAtUtc = At(12, 5),
        });
        // Return 3 boxes at original terms: credit 800/12*3 = 200.
        var returnMovementA = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = receiptLineA.StockIdentityId,
            CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = box.Id,
            Quantity = -3m, CostStatus = InventoryCostStatus.Verified, CostAmount = -200m,
            MovementType = StockMovementType.PurchaseReturn, State = StockMovementState.Posted,
            SourceModule = "SuppliersPurchases", SourceDocumentId = Key(), IdempotencyKey = Key(),
            CreatedAtUtc = At(12, 20),
        };
        db.Add(returnMovementA);
        var returnA = new PurchaseReturnDocument
        {
            Id = Guid.NewGuid(), PurchaseDocumentId = docA.Id, SupplierId = a.Id, StoreLocationId = store.Id,
            IdempotencyKey = Key(), Status = PurchaseReturnStatus.Posted, Reason = "مرتجع اختبار",
            FinancialStatus = "SupplierCreditPosted", PostedAtUtc = At(12, 20),
            CreatedByUserId = buyer.Id, CreatedAtUtc = At(12, 20),
            Lines = [new PurchaseReturnLine
            {
                Id = Guid.NewGuid(), OriginalPurchaseLineId = lineA.Id,
                OriginalReceiptLineId = receiptLineA.Id, StockIdentityId = receiptLineA.StockIdentityId,
                UnitDefinitionId = box.Id, QuantityText = "3", InventoryMovementId = returnMovementA.Id,
            }],
        };
        db.Add(returnA);
        db.Add(new SupplierPayableAdjustment
        {
            Id = Guid.NewGuid(), SupplierPayableId = payableA.Id,
            SourceDocumentId = returnA.Id.ToString(), Amount = 200m, AmountText = "200",
            IdempotencyKey = Key(), Reason = "مرتجع مشتريات", CreatedAtUtc = At(12, 20),
        });
        var paymentA = Movement(a, FinancialMovementType.SupplierPayment, -500m, Day(12, 22), At(12, 22));
        Allocate(paymentA, payableA, 500m, At(12, 22));
        var undatedA = Movement(a, FinancialMovementType.SupplierPayment, -30m, null, At(12, 18));
        Allocate(undatedA, payableA, 30m, At(12, 18));

        // B: cash invoice 900 (no net payable increase) + credit 400 received partially (1 of 4).
        var (docB, lineB) = Purchase(b, "B1", "Cash", 900m, Day(12, 6), PurchaseDocumentStatus.Posted,
            strip, "20", null, 50m, 10m, 45m, 900m);
        var receiptLineB = Receipt(docB, lineB, strip, "20", null, 900m, At(12, 6));
        var payableB = Payable(b, docB.Id.ToString(), 900m, 0m, Day(12, 6), At(12, 6));
        var paymentB = Movement(b, FinancialMovementType.SupplierPayment, -900m, Day(12, 6), At(12, 6));
        Allocate(paymentB, payableB, 900m, At(12, 6));
        var (docB2, lineB2) = Purchase(b, "B2", "Credit", 0m, Day(12, 7), PurchaseDocumentStatus.Posted,
            strip, "4", null, 100m, 0m, 100m, 400m);
        Receipt(docB2, lineB2, strip, "1", null, 100m, At(12, 7));
        Payable(b, docB2.Id.ToString(), 400m, 400m, Day(12, 7), At(12, 7));
        // Unresolved return for B: no credit adjustment, unknown relieved cost.
        db.Add(new PurchaseReturnDocument
        {
            Id = Guid.NewGuid(), PurchaseDocumentId = docB.Id, SupplierId = b.Id, StoreLocationId = store.Id,
            IdempotencyKey = Key(), Status = PurchaseReturnStatus.Posted, Reason = "مرتجع محتاج مراجعة",
            FinancialStatus = "FinancialReviewRequired", PostedAtUtc = At(12, 21),
            CreatedByUserId = buyer.Id, CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
            Lines = [new PurchaseReturnLine
            {
                Id = Guid.NewGuid(), OriginalPurchaseLineId = lineB.Id,
                OriginalReceiptLineId = receiptLineB.Id, StockIdentityId = receiptLineB.StockIdentityId,
                UnitDefinitionId = strip.Id, QuantityText = "1",
            }],
        });

        // C: November credit 450 + 50 charges = 500, over its 300 limit.
        var (docC, lineC) = Purchase(c, "C1", "Credit", 0m, Day(11, 15), PurchaseDocumentStatus.Posted,
            strip, "10", null, 60m, 25m, 45m, 450m, charges: 50m);
        Receipt(docC, lineC, strip, "10", null, 500m, At(11, 15));
        Payable(c, docC.Id.ToString(), 500m, 500m, Day(11, 15), At(11, 15));

        // D: opening 200; overpay 350, reversal restores it; pay 260, refund 25 => لنا 35.
        var openingD = Payable(d, $"OPENING:{Key()}", 200m, 0m, Day(11, 20), At(11, 20));
        var paymentD1 = Movement(d, FinancialMovementType.SupplierPayment, -350m, Day(12, 10), At(12, 10));
        Allocate(paymentD1, openingD, 200m, At(12, 10));
        Payable(d, $"SUPPLIER-CREDIT:{paymentD1.Id:N}", 0m, 0m, Day(12, 10), At(12, 10));
        Movement(d, FinancialMovementType.Reversal, 350m, Day(12, 12), At(12, 12), paymentD1.Id);
        var paymentD2 = Movement(d, FinancialMovementType.SupplierPayment, -260m, Day(12, 15), At(12, 15));
        Allocate(paymentD2, openingD, 200m, At(12, 15));
        var creditD = Payable(d, $"SUPPLIER-CREDIT:{paymentD2.Id:N}", 0m, -35m, Day(12, 15), At(12, 15));
        var refundD = Movement(d, FinancialMovementType.SupplierRefund, 25m, Day(12, 18), At(12, 18));
        Allocate(refundD, creditD, 25m, At(12, 18));

        // E: held + posting-failed only; never in posted purchases or balances.
        Purchase(e, "E1", "Credit", 0m, Day(12, 28), PurchaseDocumentStatus.Held,
            strip, "9", null, 111m, 0m, 111m, 999m, heldAt: At(12, 28));
        Purchase(e, "E2", "Credit", 0m, Day(12, 27), PurchaseDocumentStatus.PostingFailed,
            strip, "5", null, 111m, 0m, 111m, 555m, heldAt: At(12, 27));

        // F: paid 300, return credit 120, cash refund 50 attributed FIFO => لنا 70.
        var (docF, lineF) = Purchase(f, "F1", "Credit", 0m, Day(12, 3), PurchaseDocumentStatus.Posted,
            strip, "3", null, null, null, 100m, 300m);
        var receiptLineF = Receipt(docF, lineF, strip, "3", null, 300m, At(12, 3));
        var payableF = Payable(f, docF.Id.ToString(), 300m, -70m, Day(12, 3), At(12, 3));
        var paymentF = Movement(f, FinancialMovementType.SupplierPayment, -300m, Day(12, 4), At(12, 4));
        Allocate(paymentF, payableF, 300m, At(12, 4));
        var returnMovementF = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = receiptLineF.StockIdentityId,
            CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = strip.Id,
            Quantity = -1.2m, CostStatus = InventoryCostStatus.Verified, CostAmount = -120m,
            MovementType = StockMovementType.PurchaseReturn, State = StockMovementState.Posted,
            SourceModule = "SuppliersPurchases", SourceDocumentId = Key(), IdempotencyKey = Key(),
            CreatedAtUtc = At(12, 9),
        };
        db.Add(returnMovementF);
        var returnF = new PurchaseReturnDocument
        {
            Id = Guid.NewGuid(), PurchaseDocumentId = docF.Id, SupplierId = f.Id, StoreLocationId = store.Id,
            IdempotencyKey = Key(), Status = PurchaseReturnStatus.Posted, Reason = "مرتجع اختبار",
            FinancialStatus = "SupplierCreditPosted", PostedAtUtc = At(12, 9),
            CreatedByUserId = buyer.Id, CreatedAtUtc = At(12, 9),
            Lines = [new PurchaseReturnLine
            {
                Id = Guid.NewGuid(), OriginalPurchaseLineId = lineF.Id,
                OriginalReceiptLineId = receiptLineF.Id, StockIdentityId = receiptLineF.StockIdentityId,
                UnitDefinitionId = strip.Id, QuantityText = "1.2", InventoryMovementId = returnMovementF.Id,
            }],
        };
        db.Add(returnF);
        db.Add(new SupplierPayableAdjustment
        {
            Id = Guid.NewGuid(), SupplierPayableId = payableF.Id,
            SourceDocumentId = returnF.Id.ToString(), Amount = 120m, AmountText = "120",
            IdempotencyKey = Key(), Reason = "مرتجع مشتريات", CreatedAtUtc = At(12, 9),
        });
        var refundF = Movement(f, FinancialMovementType.SupplierRefund, 50m, Day(12, 11), At(12, 11));
        Allocate(refundF, payableF, 50m, At(12, 11));

        // Purchase orders across every status.
        PurchaseOrder Order(Supplier supplier, string number, PurchaseOrderStatus status, int day,
            UnitDefinition unit, string ordered, decimal? expectedPublic, decimal? expectedDiscount,
            (string Qty, PurchaseOrderAllocationStatus Status)[] allocations, string? closeReason = null)
        {
            var order = new PurchaseOrder
            {
                Id = Guid.NewGuid(), OrderNumber = $"PO-{marker}-{number}",
                SupplierId = supplier.Id, StoreLocationId = store.Id, Status = status,
                IdempotencyKey = Key(), RequestFingerprint = marker, CreatedByUserId = buyer.Id,
                CancelReason = status == PurchaseOrderStatus.Cancelled ? closeReason : null,
                CloseShortReason = status == PurchaseOrderStatus.ClosedShort ? closeReason : null,
                CreatedAtUtc = At(12, day), UpdatedAtUtc = At(12, day),
            };
            var orderLine = new PurchaseOrderLine
            {
                Id = Guid.NewGuid(), PurchaseOrderId = order.Id, LineNumber = 1,
                CatalogProductId = product.Id, UnitDefinitionId = unit.Id,
                OrderedNumerator = ordered, OrderedDenominator = "1",
                ExpectedPublicPrice = expectedPublic, ExpectedDiscountPercent = expectedDiscount,
            };
            db.AddRange(order, orderLine);
            var allocationDocs = new[] { docA, docB, docB2, docC, docF };
            var allocationIndex = 0;
            foreach (var (qty, allocationStatus) in allocations)
                db.Add(new PurchaseOrderAllocation
                {
                    Id = Guid.NewGuid(), PurchaseOrderLineId = orderLine.Id,
                    PurchaseDocumentId = allocationDocs[allocationIndex++ % allocationDocs.Length].Id, QuantityNumerator = qty, QuantityDenominator = "1",
                    BonusNumerator = "0", BonusDenominator = "1", Status = allocationStatus,
                    CreatedByUserId = buyer.Id, CreatedAtUtc = At(12, day), UpdatedAtUtc = At(12, day),
                });
            return order;
        }
        Order(a, "1", PurchaseOrderStatus.Open, 10, box, "10", 100m, 20m,
            [("2", PurchaseOrderAllocationStatus.Reserved), ("3", PurchaseOrderAllocationStatus.Posted)]);
        Order(b, "2", PurchaseOrderStatus.Completed, 11, strip, "4", 50m, 10m,
            [("4", PurchaseOrderAllocationStatus.Posted)]);
        Order(c, "3", PurchaseOrderStatus.Cancelled, 12, strip, "5", null, null, [], "المورد اعتذر");
        Order(b, "4", PurchaseOrderStatus.ClosedShort, 13, strip, "10", 10m, 0m,
            [("6", PurchaseOrderAllocationStatus.Posted)], "المورد بعت جزء بس");
        Order(a, "5", PurchaseOrderStatus.PartiallyReceived, 14, box, "8", 100m, null,
            [("2", PurchaseOrderAllocationStatus.Posted)]);
        await db.SaveChangesAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db, calendar, clock), new FakeShortages(), new FakeAlerts());

        var from = Day(12, 1);
        var to = Day(12, 31);
        var report = await service.SuppliersReportAsync(
            new SuppliersReportRequest(from, to, marker, null, null, null, "dueTo", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(6, report.TotalCount);
        var rowA = report.Items.Single(x => x.Id == a.Id);
        var rowB = report.Items.Single(x => x.Id == b.Id);
        var rowC = report.Items.Single(x => x.Id == c.Id);
        var rowD = report.Items.Single(x => x.Id == d.Id);
        var rowE = report.Items.Single(x => x.Id == e.Id);
        var rowF = report.Items.Single(x => x.Id == f.Id);
        Assert.Equal("70", rowA.DueToSupplierText);           // 800 - 200 return - 500 - 30 undated
        Assert.Equal("800", rowA.PeriodPurchasesValueText);   // payable on 10 paid boxes, not 12
        Assert.Equal("500", rowA.PeriodPaymentsNetText);      // undated 30 disclosed separately
        Assert.Equal("200", rowA.PeriodReturnCreditText);
        Assert.Equal("2", rowA.PeriodBonusQuantities.Single().QuantityText);
        Assert.Equal("133.3333", rowA.PeriodBonusValueKnownText);
        Assert.Null(rowA.MaxPayableLimitText);                // open limit, never zero/blocked
        Assert.Equal("open", rowA.LimitState);
        Assert.Equal("400", rowB.DueToSupplierText);          // cash 900 settled + credit 400
        Assert.Equal("1300", rowB.PeriodPurchasesValueText);
        Assert.Equal("900", rowB.PeriodPaidOnInvoicesText);
        Assert.Equal("within", rowB.LimitState);
        Assert.Equal("40", rowB.UtilizationPercentText);
        Assert.Equal("500", rowC.DueToSupplierText);
        Assert.Equal("over", rowC.LimitState);
        Assert.Equal("محظور", rowC.LifecycleLabelAr);
        Assert.Equal("35", rowD.DueFromSupplierText);         // reversal restored, then لنا 35
        Assert.Equal("610", rowD.PeriodPaymentsGrossText);
        Assert.Equal("350", rowD.PeriodPaymentReversalsText);
        Assert.Equal("260", rowD.PeriodPaymentsNetText);
        Assert.Equal("25", rowD.PeriodRefundsText);
        Assert.Equal("settled", rowE.Direction);              // held never creates a balance
        Assert.Equal(0, rowE.PeriodInvoiceCount);
        Assert.Equal("70", rowF.DueFromSupplierText);
        Assert.Equal("970", report.Totals.DueToTotalText);
        Assert.Equal("105", report.Totals.DueFromTotalText);
        Assert.Equal("865", report.Totals.NetTotalText);
        Assert.Equal(1, report.Totals.UndatedPaymentCount);
        Assert.Equal("30", report.Totals.UndatedPaymentsNetText);
        Assert.Equal(c.Id, report.Items[0].Id);               // sort dueTo desc
        Assert.Equal(c.Id, report.TopCreditors![0].Id);
        Assert.Equal(b.Id, report.TopSuppliers![0].Id);

        // Dashboard = suppliers report = aging for the same as-of/population.
        var dashboard = await service.OwnerDashboardAsync(
            new OwnerDashboardRequest("custom", from, to), FullPermissions, CancellationToken.None);
        var unfiltered = await service.SuppliersReportAsync(
            new SuppliersReportRequest(from, to, null, null, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(dashboard.Suppliers!.PositiveDirectionText, unfiltered.Totals.DueToTotalText);
        Assert.Equal(dashboard.Suppliers.NegativeDirectionText, unfiltered.Totals.DueFromTotalText);
        Assert.Equal(dashboard.Suppliers.NetText, unfiltered.Totals.NetTotalText);
        Assert.Equal("2400", dashboard.Purchases!.PostedInvoiceValueText);

        var aging = await service.SupplierAgingAsync(
            new SupplierAgingRequest(to, marker, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("970", aging.DueToTotalText);
        Assert.Equal("105", aging.DueFromTotalText);
        Assert.Equal("865", aging.NetTotalText);
        Assert.Equal("470", aging.Buckets[0].DueToAmountText);   // A 70 + B 400, 0-30
        Assert.Equal("500", aging.Buckets[1].DueToAmountText);   // C Nov 15, 31-60
        Assert.Equal("105", aging.Buckets[0].DueFromAmountText); // D 35 + F 70
        Assert.Equal(c.Id, aging.Items[0].Id);                   // oldest balance first
        Assert.Equal(46, aging.Items[0].OldestBalanceAgeDays);

        // Statements: opening + effects = closing; cash pair nets to zero.
        var statementA = await service.SupplierStatementAsync(
            new SupplierStatementRequest(a.Id, from, to, null, null, "occurred", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("0", statementA.OpeningBalanceText);
        Assert.Equal("70", statementA.ClosingBalanceText);
        Assert.Equal(4, statementA.TotalCount);
        Assert.Contains(statementA.Items, x => x.Kind == "returnCredit" && x.EffectText == "-200");
        Assert.Contains(statementA.Items, x => x.IsUndated && x.EffectText == "-30");
        var statementB = await service.SupplierStatementAsync(
            new SupplierStatementRequest(b.Id, from, to, null, null, "occurred", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("400", statementB.ClosingBalanceText);
        Assert.Equal("purchase", statementB.Items[0].Kind);
        Assert.Equal("900", statementB.Items[0].RunningBalanceText);
        Assert.Equal("payment", statementB.Items[1].Kind);
        Assert.Equal("0", statementB.Items[1].RunningBalanceText); // cash: no net علينا increase
        Assert.Contains("لا زيادة صافية", statementB.Items[0].DetailAr);
        var statementC = await service.SupplierStatementAsync(
            new SupplierStatementRequest(c.Id, from, to, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("500", statementC.OpeningBalanceText);
        Assert.Equal("500", statementC.ClosingBalanceText);
        var statementD = await service.SupplierStatementAsync(
            new SupplierStatementRequest(d.Id, from, to, null, null, "occurred", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("200", statementD.OpeningBalanceText);
        Assert.Equal("-235", statementD.PeriodEffectText);
        Assert.Equal("-35", statementD.ClosingBalanceText);
        Assert.Contains(statementD.Items, x => x.Kind == "reversal" && x.EffectText == "350");

        // Purchases analysis: invoice once, partial receipt, held excluded.
        var purchases = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, null, null, null, null, null, null, "invoice", marker, "value", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(4, purchases.Totals.InvoiceCount);
        Assert.Equal("2400", purchases.Totals.ValueText);
        Assert.Equal("2400", purchases.Totals.ListValueKnownText);
        Assert.Equal("300", purchases.Totals.LineDiscountKnownText);
        Assert.Equal("12.5", purchases.Totals.DiscountPercentKnownText);
        Assert.Equal("900", purchases.Totals.PaidAmountText); // recorded on invoices at posting (cash B); later supplier payments are in the suppliers report
        Assert.Equal("400", purchases.Totals.PayableRemainingText);
        Assert.Equal("2100", purchases.Totals.ReceivedValueKnownText);
        Assert.Equal(1, purchases.Totals.CashCount);
        Assert.Equal("900", purchases.Totals.CashValueText);
        Assert.Equal(3, purchases.Totals.CreditCount);
        var partialRow = purchases.Items.Single(x => x.PurchaseId == docB2.Id);
        Assert.Equal("400", partialRow.ValueText);            // invoice once despite partial receipt
        Assert.Equal("100", partialRow.ReceivedValueKnownText);
        Assert.Equal("1", partialRow.ReceivedQuantities.Single().QuantityText);
        var bySupplier = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, null, null, null, null, null, null, "supplier", marker, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("1300", bySupplier.Items.Single(x => x.LabelAr == b.NameAr).ValueText);
        var byItem = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, null, null, null, null, null, null, "item", marker, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(2, byItem.TotalCount);                   // box and strip never mixed
        Assert.Equal("800", byItem.Items.Single(x => x.LabelAr.Contains(box.NameAr)).ValueText);
        Assert.Equal("1600", byItem.Items.Single(x => x.LabelAr.Contains(strip.NameAr)).ValueText);
        var heldOnly = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, e.Id, null, null, null, "Held", null, "invoice", null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal("999", heldOnly.Totals.ValueText);
        Assert.Contains("مش مشتريات مرحلة", heldOnly.ValueLabelAr);
        Assert.Equal(1, heldOnly.Held.HeldCount);
        Assert.Equal("999", heldOnly.Held.HeldValueText);
        Assert.Equal(3, heldOnly.Held.OldestHeldAgeDays);
        Assert.Equal(1, heldOnly.Held.PostingFailedCount);

        // Purchase orders: every status, expected unknown stays unknown.
        var orders = await service.PurchaseOrdersReportAsync(
            new PurchaseOrdersReportRequest(from, to, null, null, null, marker, "created", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(5, orders.Totals.OrderCount);
        Assert.Equal(1, orders.Totals.OpenCount);
        Assert.Equal(1, orders.Totals.PartialCount);
        Assert.Equal(1, orders.Totals.CompletedCount);
        Assert.Equal(1, orders.Totals.CancelledCount);
        Assert.Equal(1, orders.Totals.ClosedShortCount);
        Assert.Equal("1080", orders.Totals.ExpectedValueKnownText);
        Assert.Equal(2, orders.Totals.ExpectedUnknownLines);
        Assert.Equal("480", orders.Totals.ReceivedExpectedValueKnownText);
        Assert.Equal("440", orders.Totals.RemainingExpectedValueKnownText);
        Assert.Equal("44.44", orders.Totals.FulfillmentPercentText);
        var openOrder = orders.Items[0];
        Assert.Equal("5", openOrder.Lines.Single().RemainingText); // 10 - 2 reserved - 3 received
        Assert.Equal("30", openOrder.FulfillmentPercentText);
        Assert.Equal("85.71", orders.BySupplier.Single(x => x.SupplierId == b.Id).FulfillmentPercentText);

        // Purchase returns: cost relieved, credit and FIFO refund are distinct.
        var returns = await service.PurchaseReturnsReportAsync(
            new PurchaseReturnsReportRequest(from, to, null, null, null, null, null, marker, "posted", "asc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(3, returns.Totals.ReturnCount);
        Assert.Equal(1, returns.Totals.UnresolvedCount);
        Assert.Equal("320", returns.Totals.SupplierCreditText);
        Assert.Equal("50", returns.Totals.AttributedCashRefundText);
        Assert.Equal("320", returns.Totals.CostRelievedKnownText);
        Assert.Equal(1, returns.Totals.CostUnknownLines);
        var returnRowA = returns.Items.Single(x => x.Id == returnA.Id);
        Assert.Equal("200", returnRowA.SupplierCreditText);   // original terms incl. bonus spread
        Assert.Equal("100", returnRowA.Lines.Single().OriginalPublicPriceText);
        Assert.Equal("20", returnRowA.Lines.Single().OriginalDiscountPercentText);
        Assert.Equal("2", returnRowA.Lines.Single().OriginalBonusQuantityText);

        // Price comparison: same product/unit/packaging only; last and best.
        var prices = await service.PriceComparisonAsync(
            new PriceComparisonRequest(from, to, null, product.Id, null, null, "invoiceDate", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Equal(2, prices.GroupCount);
        Assert.Equal(1, prices.UnknownPriceLines);
        Assert.Equal(1, prices.UnknownDiscountLines);
        var boxRow = prices.Items.Single(x => x.UnitId == box.Id);
        Assert.Equal("100", boxRow.PublicPriceText);
        Assert.Equal("20", boxRow.DiscountPercentText);
        Assert.Equal("20", boxRow.DiscountAmountPerUnitText);
        Assert.Equal("80", boxRow.NetUnitCostText);           // 100 @20% = 80
        Assert.Equal("66.666667", boxRow.EffectiveUnitCostText); // 800 / 12 incl. bonus
        Assert.Equal("20", boxRow.BonusPercentText);
        Assert.True(boxRow.IsLastForGroup && boxRow.IsBestForGroup);
        Assert.Equal("80", boxRow.SupplierLastBuyPriceText);
        var stripGroup = prices.Groups.Single(x => x.UnitId == strip.Id);
        Assert.Equal("100", stripGroup.LastEffectiveUnitCostText);
        Assert.Equal("45", stripGroup.BestEffectiveUnitCostText);
        Assert.Equal(b.NameAr, stripGroup.BestSupplierNameAr);

        // Options for searchable comboboxes.
        Assert.Contains(await service.SupplierOptionsAsync(marker, null, 20, CancellationToken.None),
            x => x.Id == a.Id);
        Assert.Contains(await service.ProductOptionsAsync(marker, null, 20, CancellationToken.None),
            x => x.Id == product.Id);
        Assert.Contains(await service.UnitOptionsAsync(marker, null, 20, CancellationToken.None),
            x => x.Id == box.Id);

        // Export = screen rows, order, totals and count.
        var csv = await service.ExportSuppliersReportCsvAsync(
            new SuppliersReportRequest(from, to, marker, null, null, null, "dueTo", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1 + 6 + 1, lines.Length);
        Assert.Contains("970", lines[^1]);
        Assert.Contains("105", lines[^1]);
        Assert.Contains(rowC.Code, lines[1]);
        var purchasesCsv = await service.ExportPurchasesAnalysisCsvAsync(
            new PurchasesAnalysisRequest(from, to, null, null, null, null, null, null, "invoice", marker, "value", "desc", 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.Contains("2400", purchasesCsv);
        var pdf = await service.ExportSupplierAgingPdfAsync(
            new SupplierAgingRequest(to, marker, null, null, null, null, 1, 25),
            FullPermissions, CancellationToken.None);
        Assert.True(pdf.Length > 1000);

        // Masking: balance/contact/cost null (never zero), filters rejected,
        // supplier identity masked without suppliers.view, export masked too.
        var restricted = new HashSet<string>(StringComparer.Ordinal)
            { "reports.operational.view", "suppliers.view", "purchases.view", "inventory.stores.view", "reports.export.standard" };
        var masked = await service.SuppliersReportAsync(
            new SuppliersReportRequest(from, to, marker, null, null, null, null, null, 1, 25),
            restricted, CancellationToken.None);
        Assert.All(masked.Items, row =>
        {
            Assert.Null(row.DueToSupplierText);
            Assert.Null(row.Phone);
            Assert.Null(row.PeriodPurchasesValueText);
        });
        Assert.Null(masked.Totals.DueToTotalText);
        Assert.Null(masked.TopCreditors);
        Assert.Null(masked.TopSuppliers);
        await Assert.ThrowsAsync<ApplicationBlockedException>(() => service.SuppliersReportAsync(
            new SuppliersReportRequest(from, to, marker, null, "dueTo", null, null, null, 1, 25),
            restricted, CancellationToken.None));
        var maskedCsv = await service.ExportSuppliersReportCsvAsync(
            new SuppliersReportRequest(from, to, marker, null, null, null, null, null, 1, 25),
            restricted, CancellationToken.None);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);
        Assert.DoesNotContain("970", maskedCsv);
        Assert.DoesNotContain("01111111111", maskedCsv);
        var noSupplierIdentity = new HashSet<string>(StringComparer.Ordinal)
            { "reports.operational.view", "purchases.view", "inventory.stores.view", "reports.export.standard" };
        var maskedPurchases = await service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, null, null, null, null, null, null, "invoice", marker, null, null, 1, 25),
            noSupplierIdentity, CancellationToken.None);
        Assert.All(maskedPurchases.Items, row =>
        {
            Assert.Null(row.SupplierId);
            Assert.Equal("محجوب بالصلاحية", row.SupplierNameAr);
            Assert.Null(row.ValueText);
        });
        await Assert.ThrowsAsync<ApplicationBlockedException>(() => service.PurchasesAnalysisAsync(
            new PurchasesAnalysisRequest(from, to, a.Id, null, null, null, null, null, "invoice", null, null, null, 1, 25),
            noSupplierIdentity, CancellationToken.None));

        // Registry parity: advertised only with base permissions, gated filters/columns.
        var catalog = await service.CatalogAsync(FullPermissions, CancellationToken.None);
        foreach (var id in new[]
                 {
                     "suppliers.balances", "suppliers.statement", "suppliers.aging",
                     "purchases.analysis", "purchases.orders", "purchases.returns",
                     "purchases.price-comparison",
                 })
            Assert.Contains(catalog, x => x.Id == id);
        Assert.Contains(catalog, x => x.Id == "suppliers.balances" && x.Route == "/reports/suppliers");
        Assert.True(ReportRegistry.CanUseFilter("suppliers.balances", "direction", FullPermissions));
        Assert.False(ReportRegistry.CanUseFilter("suppliers.balances", "direction", restricted));
        Assert.False(ReportRegistry.CanUseColumn("suppliers.balances", "contact", restricted));
        Assert.True(ReportRegistry.CanUseColumn("suppliers.balances", "contact", FullPermissions));
        Assert.False(ReportRegistry.CanUseColumn("purchases.analysis", "value", restricted));
        Assert.False(ReportRegistry.CanUseFilter("purchases.analysis", "supplierId", noSupplierIdentity));

        await tx.RollbackAsync();
    }
}
