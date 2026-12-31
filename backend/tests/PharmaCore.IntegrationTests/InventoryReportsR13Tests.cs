using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Services;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R13 inventory: movement card opening+in-out±adjustment/reversal=
/// closing=current stock, stocktake 2+2+2 -> 2+2+0 with natural mixed units
/// and sales-during-count separated, shortages on-order not double-suggested,
/// zero-without-minimum exception, unknown cost/value never zero, dashboard
/// expiry/shortages = reports, masking and export = screen.</summary>
public sealed class InventoryReportsR13Tests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }
    private sealed class FakeAudit : IAuditService
    {
        public void Record(AuditEventData data) { }
        public Task RecordAndSaveAsync(AuditEventData data, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed class FakeAuditQuery : IAuditQueryService
    {
        public Task<PagedResult<AuditEventResponse>> QueryAsync(Guid actorUserId, AuditQueryRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<AuditEventResponse>([], 1, 1, 0));
    }
    private sealed class FakeUser(Guid id) : ICurrentUserContext
    {
        public Guid? UserId => id;
        public string? Username => "r13";
        public string? DisplayName => "R13";
        public Guid? SessionId => Guid.NewGuid();
        public bool MustChangePassword => false;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permissionCode, long? storeId = null) => true;
        public bool HasAnyPermission(params string[] permissionCodes) => true;
    }
    private sealed class FakeAlerts : IOwnerAlertsService
    {
        public Task<OwnerAlertsResponse> GetAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new OwnerAlertsResponse(new DateOnly(2026, 12, 31), "Africa/Cairo", 0, 0, 0, []));
    }

    private static readonly HashSet<string> FullPermissions = new(StringComparer.Ordinal)
    {
        "reports.operational.view", "inventory.stock.view", "inventory.stores.view",
        "inventory.shortage.view", "reports.cost.view", "suppliers.view", "purchases.view",
        "purchases.financial.view", "employees.list.view", "reports.employee.view",
        "reports.export.standard", "sales.receipt.reprint", "products.catalog.view",
    };

    [ExpiryReportFact]
    public async Task R13_inventory_reports_reconcile_mask_and_export()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 30, 23, 30, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        Assert.Equal(new DateOnly(2026, 12, 31), calendar.GetBusinessDate(clock.UtcNow));
        var marker = Guid.NewGuid().ToString("N")[..8];
        DateTimeOffset At(int month, int day, int hour = 10) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);
        string Key() => Guid.NewGuid().ToString("N");

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن R13 {marker}", Lifecycle = StoreLocationLifecycle.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"علبة-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"شريط-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var tablet = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"قرص-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var actor = new UserAccount
        {
            Id = Guid.NewGuid(), Username = $"r13-{marker}", NormalizedUsername = $"R13-{marker}",
            DisplayName = $"موظف R13 {marker}", Status = AccountStatus.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        CatalogProduct Product(string name) => new()
        {
            Id = Guid.NewGuid(), NameAr = name, NameEn = "R13 Product",
            Lifecycle = ProductLifecycle.Active, IsExpiryTracked = true,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(12, 20),
        };
        var main = Product($"صنف R13 الرئيسي {marker}");
        var counted = Product($"صنف R13 الجرد {marker}");
        var natural = Product($"صنف R13 طبيعي {marker}");
        var slow = Product($"صنف R13 راكد {marker}");
        var zero = Product($"صنف R13 صفر {marker}");
        var unknown = Product($"صنف R13 مجهول {marker}");
        var manual = Product($"صنف R13 يدوي {marker}");
        var supplier = new Supplier
        {
            Id = Guid.NewGuid(), Code = $"SUP-{marker}", NameAr = $"مورد R13 {marker}",
            LegacyOriginalCodeRaw = "1", Lifecycle = SupplierLifecycle.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        db.AddRange(store, box, strip, tablet, actor, main, counted, natural, slow, zero, unknown, manual, supplier);
        db.Add(new ProductIdentifier
        {
            Id = Guid.NewGuid(), CatalogProductId = main.Id, Kind = "ProductCode",
            RawValue = "7758", NormalizedValue = "7758", ReviewState = "APPROVED",
            Provenance = "MODERN", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        });

        void Packaging(CatalogProduct p)
        {
            var definition = new ProductPackagingDefinition
            {
                Id = Guid.NewGuid(), CatalogProductId = p.Id, VersionNumber = 1,
                Status = PackagingDefinitionStatus.Approved, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            };
            db.Add(definition);
            db.AddRange(
                new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = box.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true },
                new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = strip.Id, LevelOrder = 2, UnitsPerReferenceUnit = 3m, Sellable = true, Purchasable = false },
                new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = tablet.Id, LevelOrder = 3, UnitsPerReferenceUnit = 30m, Sellable = true, Purchasable = false });
        }
        foreach (var p in new[] { main, counted, natural, slow, zero, unknown, manual }) Packaging(p);

        ProductSalePrice Price(CatalogProduct p, decimal price) => new()
        {
            Id = Guid.NewGuid(), CatalogProductId = p.Id, UnitDefinitionId = box.Id,
            Price = price, PriceKind = SalePriceKind.Base, Currency = "EGP",
            Status = SalePriceStatus.Active, EffectiveFromUtc = At(12, 1),
            CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 1),
        };
        var mainPrice = Price(main, 100m);
        db.AddRange(mainPrice, Price(slow, 50m));

        (StockIdentity Identity, StockBalance Balance) Position(
            CatalogProduct p, UnitDefinition unit, string qtyNumerator, string qtyDenominator,
            DateOnly? expiry, BatchIdentityStatus batchStatus,
            InventoryStockStatus status = InventoryStockStatus.Available, string? batchRef = null)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = p.Id, StoreLocationId = store.Id,
                UnitDefinitionId = unit.Id, ExpiryDate = expiry, BatchIdentityStatus = batchStatus,
                BatchReference = batchRef, StockIdentityKey = Key(), Provenance = "MODERN",
                CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            };
            var balance = new StockBalance
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id,
                Quantity = decimal.Parse(qtyNumerator) / decimal.Parse(qtyDenominator),
                ExactQuantityNumerator = qtyNumerator, ExactQuantityDenominator = qtyDenominator,
                Status = status, EvidenceSource = "MODERN", UpdatedAtUtc = At(12, 20),
            };
            db.AddRange(identity, balance);
            return (identity, balance);
        }
        var mainBox = Position(main, box, "6", "1", new DateOnly(2027, 1, 30), BatchIdentityStatus.Verified, batchRef: $"B-{marker}");
        var mainStrip = Position(main, strip, "4", "1", new DateOnly(2026, 12, 1), BatchIdentityStatus.Verified, batchRef: $"E-{marker}");
        var countedA = Position(counted, box, "2", "1", new DateOnly(2027, 2, 1), BatchIdentityStatus.Verified, batchRef: $"A-{marker}");
        var countedB = Position(counted, box, "2", "1", new DateOnly(2027, 3, 1), BatchIdentityStatus.Verified, batchRef: $"BB-{marker}");
        var countedC = Position(counted, box, "0", "1", new DateOnly(2027, 4, 1), BatchIdentityStatus.Verified,
            InventoryStockStatus.EstablishedZero, $"C-{marker}");
        var naturalPos = Position(natural, box, "19", "5", new DateOnly(2027, 5, 1), BatchIdentityStatus.Verified, batchRef: $"N-{marker}");
        var slowPos = Position(slow, box, "4", "1", new DateOnly(2027, 12, 1), BatchIdentityStatus.Verified, batchRef: $"S-{marker}");
        Position(zero, box, "0", "1", new DateOnly(2027, 6, 1), BatchIdentityStatus.Verified, InventoryStockStatus.EstablishedZero);
        Position(unknown, box, "3", "1", null, BatchIdentityStatus.NotSupplied);
        Position(manual, box, "1", "1", new DateOnly(2027, 6, 1), BatchIdentityStatus.Verified);

        StockMovement Movement((StockIdentity Identity, StockBalance Balance) pos, CatalogProduct p,
            UnitDefinition unit, string qty, StockMovementType type, DateTimeOffset at,
            string sourceModule = "inventory", string? sourceId = null,
            InventoryLossReason? lossReason = null, ReturnStockDisposition? disposition = null,
            Guid? reversalOf = null, Guid? countItemId = null, string? sourceLineId = null,
            InventoryCostStatus costStatus = InventoryCostStatus.Unknown)
        {
            var movement = new StockMovement
            {
                Id = Guid.NewGuid(), StockIdentityId = pos.Identity.Id, CatalogProductId = p.Id,
                StoreLocationId = store.Id, UnitDefinitionId = unit.Id,
                Quantity = decimal.Parse(qty), ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
                MovementType = type, State = StockMovementState.Posted, SourceModule = sourceModule,
                SourceDocumentId = sourceId ?? Key(), SourceLineId = sourceLineId,
                IdempotencyKey = Key(), ActorUserId = actor.Id, LossReason = lossReason,
                ReturnDisposition = disposition, ReversalOfMovementId = reversalOf,
                StockCountItemId = countItemId, CostStatus = costStatus,
                EffectiveAtUtc = at, CreatedAtUtc = at, PostedAtUtc = at,
            };
            db.Add(movement);
            return movement;
        }
        // Main box: prior receipt 10 (opening), sale -2, damage loss -1,
        // reversal +1, non-balance damaged return +1 (excluded) => closing 8?
        // 10-2-1+1 = 8; current seeded 6 needs one more -2 sale below.
        var mainReceipt = Movement(mainBox, main, box, "10", StockMovementType.Receipt, At(12, 5), "purchases");
        var saleDoc = new SaleDocument
        {
            Id = Guid.NewGuid(), DocumentNumber = 93001, StoreLocationId = store.Id,
            Status = SaleDocumentStatus.Posted, Currency = "EGP", IdempotencyKey = Key(),
            RequestFingerprint = Key(), ActorUserId = actor.Id, Total = 200m, Subtotal = 200m,
            CreatedAtUtc = At(12, 15), PostedAtUtc = At(12, 15),
        };
        db.AddRange(saleDoc, new SaleLine
        {
            Id = Guid.NewGuid(), SaleDocumentId = saleDoc.Id, LineNumber = 1,
            CatalogProductId = main.Id, UnitDefinitionId = box.Id, StockIdentityId = mainBox.Identity.Id,
            PriceId = mainPrice.Id, ProductNameArSnapshot = main.NameAr, UnitNameArSnapshot = box.NameAr,
            QuantityText = "2", ExactQuantityNumerator = "2", ExactQuantityDenominator = "1",
            UnitPrice = 100m, GrossAmount = 200m, LineTotal = 200m,
            CostStatus = InventoryCostStatus.Verified, CostAmount = 160m,
        });
        var mainSale = Movement(mainBox, main, box, "-2", StockMovementType.Sale, At(12, 15), "sales", saleDoc.Id.ToString());
        Movement(mainBox, main, box, "-2", StockMovementType.Sale, At(12, 16), "sales", saleDoc.Id.ToString());
        var mainLoss = Movement(mainBox, main, box, "-1", StockMovementType.Adjustment, At(12, 17),
            lossReason: InventoryLossReason.DamageWriteOff, costStatus: InventoryCostStatus.Verified);
        var mainReversal = Movement(mainBox, main, box, "1", StockMovementType.Adjustment, At(12, 18),
            reversalOf: mainLoss.Id);
        Movement(mainBox, main, box, "1", StockMovementType.SalesReturn, At(12, 19), "sales",
            disposition: ReturnStockDisposition.Quarantine);
        // Main strip (expired): prior receipt 5, expiry write-off -1 => 4.
        Movement(mainStrip, main, strip, "5", StockMovementType.Receipt, At(11, 5), "purchases");
        var stripLoss = Movement(mainStrip, main, strip, "-1", StockMovementType.Adjustment, At(12, 17),
            lossReason: InventoryLossReason.ExpiryWriteOff);
        // Counted product: A receipt 3 then sale -1 during count => 2; B 2; C 2 then count -2 => 0.
        Movement(countedA, counted, box, "3", StockMovementType.Receipt, At(12, 5), "purchases");
        Movement(countedB, counted, box, "2", StockMovementType.Receipt, At(12, 5), "purchases");
        Movement(countedC, counted, box, "2", StockMovementType.Receipt, At(12, 5), "purchases");
        Movement(naturalPos, natural, box, "4", StockMovementType.Receipt, At(12, 5), "purchases");

        var session = new StockCountSession
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Kind = StockCountKind.Full,
            Status = StockCountSessionStatus.InProgress, CreatedByUserId = actor.Id,
            CreatedAtUtc = At(12, 22, 9), UpdatedAtUtc = At(12, 22, 9),
        };
        db.Add(session);
        foreach (var p in new[] { counted, natural, slow, zero })
            db.Add(new StockCountScopeProduct
            {
                Id = Guid.NewGuid(), StockCountSessionId = session.Id,
                CatalogProductId = p.Id, CreatedAtUtc = At(12, 22, 9),
            });
        string Snapshot() => "{\"levels\":[{\"levelOrder\":1,\"unitNameAr\":\"" + box.NameAr + "\"}]}";
        var countedItem = new StockCountItem
        {
            Id = Guid.NewGuid(), StockCountSessionId = session.Id, CatalogProductId = counted.Id,
            Status = StockCountItemStatus.Posted, IdempotencyKey = Key(), RequestFingerprint = Key(),
            ExpectedFingerprint = Key(), BeforeExactNumerator = "6", BeforeExactDenominator = "1",
            AfterExactNumerator = "4", AfterExactDenominator = "1",
            PackagingSnapshotJson = Snapshot(), CountedByUserId = actor.Id, CountedAtUtc = At(12, 22, 12),
        };
        var naturalItem = new StockCountItem
        {
            Id = Guid.NewGuid(), StockCountSessionId = session.Id, CatalogProductId = natural.Id,
            Status = StockCountItemStatus.Posted, IdempotencyKey = Key(), RequestFingerprint = Key(),
            ExpectedFingerprint = Key(), BeforeExactNumerator = "4", BeforeExactDenominator = "1",
            AfterExactNumerator = "19", AfterExactDenominator = "5",
            PackagingSnapshotJson = Snapshot(), CountedByUserId = actor.Id, CountedAtUtc = At(12, 22, 13),
        };
        db.AddRange(countedItem, naturalItem);
        StockCountItemLine CountLine(StockCountItem item, DateOnly expiry, string before, string after, string components)
        {
            var line = new StockCountItemLine
            {
                Id = Guid.NewGuid(), StockCountItemId = item.Id,
                BeforeExpiryDate = expiry, AfterExpiryDate = expiry,
                BeforeExactNumerator = before, BeforeExactDenominator = "1",
                AfterExactNumerator = after, AfterExactDenominator = "1",
                ComponentsJson = components,
            };
            db.Add(line);
            return line;
        }
        string Components(params (UnitDefinition Unit, string Qty)[] parts) =>
            "[" + string.Join(",", parts.Select(x =>
                "{\"unitDefinitionId\":\"" + x.Unit.Id + "\",\"unitNameAr\":\"" + x.Unit.NameAr + "\",\"quantityText\":\"" + x.Qty + "\"}")) + "]";
        CountLine(countedItem, new DateOnly(2027, 2, 1), "2", "2", Components((box, "2")));
        CountLine(countedItem, new DateOnly(2027, 3, 1), "2", "2", Components((box, "1"), (strip, "3")));
        var countedLineC = CountLine(countedItem, new DateOnly(2027, 4, 1), "2", "0", Components((box, "0")));
        var naturalLine = new StockCountItemLine
        {
            Id = Guid.NewGuid(), StockCountItemId = naturalItem.Id,
            BeforeExpiryDate = new DateOnly(2027, 5, 1), AfterExpiryDate = new DateOnly(2027, 5, 1),
            BeforeExactNumerator = "4", BeforeExactDenominator = "1",
            AfterExactNumerator = "19", AfterExactDenominator = "5",
            ComponentsJson = Components((box, "3"), (strip, "2"), (tablet, "4")),
        };
        db.Add(naturalLine);
        // Sale during count (09:00 session, 10:00 sale, 12:00 posting).
        Movement(countedA, counted, box, "-1", StockMovementType.Sale, At(12, 22, 10), "sales", saleDoc.Id.ToString());
        var countMovement = Movement(countedC, counted, box, "-2", StockMovementType.Adjustment, At(12, 22, 12),
            lossReason: InventoryLossReason.CountCorrection, countItemId: countedItem.Id,
            sourceLineId: countedLineC.Id.ToString(), costStatus: InventoryCostStatus.Verified);
        var naturalCountMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = naturalPos.Identity.Id, CatalogProductId = natural.Id,
            StoreLocationId = store.Id, UnitDefinitionId = box.Id, Quantity = -0.2m,
            ExactQuantityNumerator = "-1", ExactQuantityDenominator = "5",
            MovementType = StockMovementType.Adjustment, State = StockMovementState.Posted,
            SourceModule = "inventory", SourceDocumentId = Key(), SourceLineId = naturalLine.Id.ToString(),
            IdempotencyKey = Key(), ActorUserId = actor.Id,
            LossReason = InventoryLossReason.CountCorrection, StockCountItemId = naturalItem.Id,
            EffectiveAtUtc = At(12, 22, 13), CreatedAtUtc = At(12, 22, 13), PostedAtUtc = At(12, 22, 13),
        };
        db.Add(naturalCountMovement);

        // Cost layers + cost evidence.
        InventoryCostLayer Layer((StockIdentity Identity, StockBalance Balance) pos, StockMovement source,
            InventoryCostStatus status, decimal? remainingValue, string remainingQty) => new()
        {
            Id = Guid.NewGuid(), StockIdentityId = pos.Identity.Id, SourceStockMovementId = source.Id,
            SourceDocumentId = Key(), Status = status, RemainingValue = remainingValue,
            OriginalValue = remainingValue, SourceAmount = remainingValue,
            OriginalQuantityNumerator = remainingQty, OriginalQuantityDenominator = "1",
            RemainingQuantityNumerator = remainingQty, RemainingQuantityDenominator = "1",
            EffectiveAtUtc = At(12, 5), CreatedAtUtc = At(12, 5),
        };
        var mainLayer = Layer(mainBox, mainReceipt, InventoryCostStatus.Verified, 480m, "6");
        var stripLayer = Layer(mainStrip, stripLoss, InventoryCostStatus.Unknown, null, "4");
        var slowLayer = Layer(slowPos, Movement(slowPos, slow, box, "4", StockMovementType.Receipt, At(12, 5), "purchases"), InventoryCostStatus.Verified, 120m, "4");
        db.AddRange(mainLayer, stripLayer, slowLayer);
        void CostMovement(StockMovement movement, InventoryCostLayer layer, InventoryCostMovementKind kind,
            InventoryCostStatus status, decimal? amount, string qty)
        {
            db.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = movement.StockIdentityId,
                CostLayerId = layer.Id, ActorUserId = actor.Id, Kind = kind, Status = status,
                QuantityNumerator = qty, QuantityDenominator = "1", Amount = amount,
                IdempotencyKey = Key(), EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = movement.EffectiveAtUtc,
            });
        }
        CostMovement(mainSale, mainLayer, InventoryCostMovementKind.SaleIssue, InventoryCostStatus.Verified, -160m, "-2");
        CostMovement(mainLoss, mainLayer, InventoryCostMovementKind.Adjustment, InventoryCostStatus.Verified, -80m, "-1");
        CostMovement(mainReversal, mainLayer, InventoryCostMovementKind.Reversal, InventoryCostStatus.Verified, 80m, "1");
        CostMovement(stripLoss, stripLayer, InventoryCostMovementKind.Adjustment, InventoryCostStatus.Unknown, null, "-1");
        CostMovement(countMovement, mainLayer, InventoryCostMovementKind.Adjustment, InventoryCostStatus.Verified, -160m, "-2");
        CostMovement(naturalCountMovement, mainLayer, InventoryCostMovementKind.Adjustment, InventoryCostStatus.Unknown, null, "-1");

        // Purchase + supplier terms + on-order for main.
        var purchase = new PurchaseDocument
        {
            Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id,
            InvoiceNumber = $"INV-{marker}", PaymentMode = "Credit", PaidAmount = 0m,
            InvoiceDate = new DateOnly(2026, 12, 5), Status = PurchaseDocumentStatus.Posted,
            Subtotal = 800m, GrandTotal = 800m, IdempotencyKey = Key(),
            CreatedByUserId = actor.Id, PostedByUserId = actor.Id, PostedAtUtc = At(12, 5),
            CreatedAtUtc = At(12, 5), UpdatedAtUtc = At(12, 5),
        };
        var purchaseLine = new PurchaseLine
        {
            Id = Guid.NewGuid(), PurchaseDocumentId = purchase.Id, LineNumber = 1,
            CatalogProductId = main.Id, UnitDefinitionId = box.Id,
            QuantityText = "10", BonusQuantityText = "0", PublicPrice = 100m,
            DiscountPercent = 20m, UnitCost = 80m, LineTotal = 800m,
            ExpiryDate = new DateOnly(2027, 1, 30), BatchReference = $"B-{marker}",
        };
        db.AddRange(purchase, purchaseLine, new SupplierProductAssociation
        {
            Id = Guid.NewGuid(), SupplierId = supplier.Id, CatalogProductId = main.Id,
            SupplierProductCode = $"SP-{marker}", LastBuyPrice = 80m, LastPublicPrice = 100m,
            LastDiscountPercent = 20m, LastTermsAtUtc = At(12, 5), LastPurchaseLineId = purchaseLine.Id,
            IsActive = true, CreatedAtUtc = At(12, 5), UpdatedAtUtc = At(12, 5),
        });
        Guid SeedSecondPurchase()
        {
            var second = new PurchaseDocument
            {
                Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id,
                InvoiceNumber = $"INV2-{marker}", PaymentMode = "Credit", PaidAmount = 0m,
                InvoiceDate = new DateOnly(2026, 12, 6), Status = PurchaseDocumentStatus.Posted,
                Subtotal = 160m, GrandTotal = 160m, IdempotencyKey = Key(),
                CreatedByUserId = actor.Id, PostedByUserId = actor.Id, PostedAtUtc = At(12, 6),
                CreatedAtUtc = At(12, 6), UpdatedAtUtc = At(12, 6),
            };
            db.Add(second);
            return second.Id;
        }
        var order = new PurchaseOrder
        {
            Id = Guid.NewGuid(), OrderNumber = $"PO-{marker}", SupplierId = supplier.Id,
            StoreLocationId = store.Id, Status = PurchaseOrderStatus.Open,
            IdempotencyKey = Key(), RequestFingerprint = Key(), CreatedByUserId = actor.Id,
            CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
        };
        var orderLine = new PurchaseOrderLine
        {
            Id = Guid.NewGuid(), PurchaseOrderId = order.Id, LineNumber = 1,
            CatalogProductId = main.Id, UnitDefinitionId = box.Id,
            OrderedNumerator = "10", OrderedDenominator = "1",
            ExpectedPublicPrice = 100m, ExpectedDiscountPercent = 20m,
        };
        db.AddRange(order, orderLine,
            new PurchaseOrderAllocation
            {
                Id = Guid.NewGuid(), PurchaseOrderLineId = orderLine.Id, PurchaseDocumentId = purchase.Id,
                QuantityNumerator = "4", QuantityDenominator = "1",
                BonusNumerator = "0", BonusDenominator = "1",
                Status = PurchaseOrderAllocationStatus.Reserved, CreatedByUserId = actor.Id,
                CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
            },
            new PurchaseOrderAllocation
            {
                Id = Guid.NewGuid(), PurchaseOrderLineId = orderLine.Id,
                PurchaseDocumentId = SeedSecondPurchase(),
                QuantityNumerator = "2", QuantityDenominator = "1",
                BonusNumerator = "0", BonusDenominator = "1",
                Status = PurchaseOrderAllocationStatus.Posted, CreatedByUserId = actor.Id,
                CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
            });

        // Shortage settings: main automatic, unknown unknown, manual manual.
        void Minimum(CatalogProduct p, string minimum, string? target) => db.Add(new ProductStoreMinimumStock
        {
            Id = Guid.NewGuid(), ProductId = p.Id, StoreId = store.Id, UnitDefinitionId = box.Id,
            MinimumNumerator = minimum, MinimumDenominator = "1",
            TargetNumerator = target, TargetDenominator = target is null ? null : "1",
            UpdatedByUserId = actor.Id, CreatedAtUtc = At(12, 1), UpdatedAtUtc = At(12, 21),
        });
        Minimum(main, "10", "12");
        Minimum(unknown, "5", null);
        db.Add(new InventoryShortage
        {
            Id = Guid.NewGuid(), ProductId = manual.Id, StoreId = store.Id, UnitDefinitionId = box.Id,
            RequestedNumerator = "5", RequestedDenominator = "1", IdempotencyKey = Key(),
            Source = InventoryShortageSource.Manual, Status = InventoryShortageStatus.Pending,
            CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
        });
        await db.SaveChangesAsync();

        var audit = new FakeAudit();
        var user = new FakeUser(actor.Id);
        var packagingReader = new ProductPackagingService(db, audit, user, clock);
        var inventoryRead = new InventoryReadService(db,
            new ProductsCatalogService(db, audit, new FakeAuditQuery(), user, clock),
            packagingReader, clock, calendar);
        var shortageService = new InventoryShortageService(db, packagingReader, inventoryRead, user, audit, clock);
        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db, calendar, clock), shortageService, new FakeAlerts());

        var from = new DateOnly(2026, 12, 10);
        var to = new DateOnly(2026, 12, 31);

        // Movement card: opening 10 + in 0 - out 4 ± adjustment -1 ± reversal 1 = 6 = current.
        var movements = await service.StockMovementsAsync(
            new StockMovementsRequest(from, to, main.Id, store.Id, null, null, null, null, null, 1, 100),
            FullPermissions, default);
        var mainSummary = movements.Identities.Single(x => x.StockIdentityId == mainBox.Identity.Id);
        Assert.Equal("10", mainSummary.OpeningText);
        Assert.Equal("4", mainSummary.OutText);
        Assert.Equal("-1", mainSummary.AdjustmentNetText);
        Assert.Equal("1", mainSummary.ReversalNetText);
        Assert.Equal("1", mainSummary.NonBalanceReturnText);
        Assert.Equal("6", mainSummary.ClosingText);
        Assert.Equal("6", mainSummary.CurrentBalanceText);
        Assert.True(mainSummary.ReconcilesToCurrent);
        var stripSummary = movements.Identities.Single(x => x.StockIdentityId == mainStrip.Identity.Id);
        Assert.Equal("5", stripSummary.OpeningText);
        Assert.Equal("4", stripSummary.ClosingText);
        Assert.NotNull(stripSummary.ReferenceQuantityText); // approved-packaging conversion, labelled
        Assert.Contains("بالعبوة المعتمدة", stripSummary.ReferenceNoteAr);
        Assert.Equal(1, movements.Totals.NonBalanceReturnCount);
        Assert.Equal(1, movements.Totals.ReversalCount);
        var returnRow = movements.Items.Single(x => x.MovementType == "SalesReturn");
        Assert.False(returnRow.AffectsBalance);
        Assert.Equal("6", returnRow.RunningBalanceText); // unchanged by the non-balance return
        Assert.Contains(movements.Items, x => x.SourcePath == $"/sales/invoices/{saleDoc.Id}");
        Assert.All(movements.Items, x => Assert.Equal(actor.DisplayName, x.ActorName));

        // Stocktake: 2+2+2 -> 2+2+0, natural 3 boxes+2 strips+4 tablets=19/5.
        var stocktake = await service.StocktakeVariancesAsync(
            new StocktakeVariancesRequest(from, to, null, store.Id, session.Id, null, null, null, null, null, null, 1, 100),
            FullPermissions, default);
        var countedRow = stocktake.Items.Single(x => x.ProductId == counted.Id);
        Assert.Equal("6", countedRow.ExpectedText);
        Assert.Equal("4", countedRow.CountedText);
        Assert.Equal("-2", countedRow.VarianceText);
        Assert.Equal(new[] { "2", "2", "2" }, countedRow.Lines.Select(x => x.ExpectedText).ToArray());
        Assert.Equal(new[] { "2", "2", "0" }, countedRow.Lines.Select(x => x.CountedText).ToArray());
        Assert.Equal("-160", countedRow.KnownVarianceValueText);
        Assert.Equal(1, countedRow.SalesDuringCountMovements);
        Assert.Contains("1", countedRow.SalesDuringCountText);
        var naturalRow = stocktake.Items.Single(x => x.ProductId == natural.Id);
        Assert.Equal("3.8", naturalRow.CountedText); // 19/5 exact
        Assert.Contains("3", naturalRow.Lines.Single().ComponentsText);
        Assert.Null(naturalRow.KnownVarianceValueText); // unknown value, never zero
        Assert.Equal(2, stocktake.Totals.UncountedProductCount);
        Assert.Equal(1, stocktake.Totals.OpenSessionCount);
        var sessionSummary = stocktake.Sessions.Single(x => x.SessionId == session.Id);
        Assert.Equal(4, sessionSummary.ScopeProductCount);
        Assert.Equal(2, sessionSummary.CountedProductCount);
        Assert.Equal("50", sessionSummary.CompletionPercentText);
        Assert.True(sessionSummary.AgeDays >= 8);

        // Shortages: suggested 6, on-order remaining 4, after = 2 (not double).
        var shortages = await service.ShortagesReportAsync(
            new ShortagesReportRequest(null, store.Id, null, null, marker, null, null, 1, 100),
            FullPermissions, default);
        var mainShortage = shortages.Items.Single(x => x.ProductId == main.Id);
        Assert.Equal("automatic", mainShortage.Category);
        Assert.Equal("6", mainShortage.SellableText);
        Assert.Equal("6", mainShortage.SuggestedText);
        Assert.Equal("10", mainShortage.OnOrderOrderedText);
        Assert.Equal("4", mainShortage.OnOrderReservedText);
        Assert.Equal("2", mainShortage.OnOrderReceivedText);
        Assert.Equal("4", mainShortage.OnOrderRemainingText);
        Assert.Equal("2", mainShortage.SuggestedAfterOnOrderText);
        Assert.Equal("160", mainShortage.ExpectedOrderValueText);
        Assert.Equal("1", mainShortage.SupplierCode);
        Assert.NotNull(mainShortage.DemandPerDayText);
        Assert.Contains(mainShortage.Actions, x => x.Path.StartsWith("/purchase-orders/new"));
        var manualRow = shortages.Items.Single(x => x.ProductId == manual.Id);
        Assert.Equal("manual", manualRow.Category);
        Assert.Equal("4", manualRow.ManualRemainingText);
        Assert.Null(manualRow.ExpectedOrderValueText); // unknown, never zero
        var zeroRow = shortages.Items.Single(x => x.ProductId == zero.Id);
        Assert.Equal("zero-without-minimum", zeroRow.Category);
        Assert.Null(zeroRow.MinimumText);
        var unknownRow = shortages.Items.Single(x => x.ProductId == unknown.Id);
        Assert.Equal("unknown", unknownRow.Category);
        Assert.Null(unknownRow.SellableText);
        Assert.Null(unknownRow.SuggestedAfterOnOrderText);

        // Dashboard parity (global): expiry 180 and automatic+manual shortages.
        var dashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(
            "custom", from, to, null, "value", "desc", 1, 25), FullPermissions, default);
        var expiryAll = await service.ExpiryReportAsync(new ExpiryReportRequest(
            null, null, "All", 180, null, null, false, null, null, 1, 100),
            includeCost: true, includeSupplier: true, default);
        Assert.Equal(expiryAll.Summary.ExpiredCount, dashboard.Inventory!.ExpiredCount);
        Assert.Equal(expiryAll.Summary.NearExpiryCount, dashboard.Inventory.NearExpiryCount);
        Assert.Equal(expiryAll.Summary.UnknownExpiryCount, dashboard.Inventory.UnknownExpiryCount);
        var shortagesAll = await service.ShortagesReportAsync(
            new ShortagesReportRequest(null, null, null, null, null, null, null, 1, 100),
            FullPermissions, default);
        Assert.Equal(shortagesAll.Totals.AutomaticCount, dashboard.Inventory.AutomaticShortagesCount);
        Assert.Equal(shortagesAll.Totals.ManualCount, dashboard.Inventory.ManualShortagesCount);
        Assert.All(expiryAll.Items, x => Assert.NotEmpty(x.Actions!));

        // Slow-moving value/last sale; valuation public separate from cost.
        var slowReport = await service.SlowMovingAsync(
            new SlowMovingRequest(90, store.Id, 1, 25, null, slow.Id, null, null, null),
            FullPermissions, default);
        var slowRow = Assert.Single(slowReport.Items);
        Assert.Equal("NoVerifiedSalesHistory", slowRow.ActivityStatus);
        Assert.Equal("120", slowRow.KnownCostValueText);
        Assert.Equal("200", slowRow.PublicPriceValueText);
        Assert.Null(slowRow.LastPostedSaleAtUtc);
        var valuation = await service.InventoryValuationAsync(
            new InventoryValuationRequest { StoreId = store.Id, Search = marker, Page = 1, PageSize = 100 }, default);
        Assert.Equal("600", valuation.KnownValueText);
        Assert.Equal("600", valuation.KnownSellableValueText);
        Assert.Equal("800", valuation.KnownPublicPriceValueText);
        Assert.Equal(1, valuation.UnknownPublicPriceLayerCount);
        Assert.Contains(valuation.Items, x => x.RemainingValueText is null); // unknown cost not zero

        // Losses vs count correction separate.
        var losses = await service.InventoryLossesAsync(
            new InventoryLossesRequest(from, to, store.Id, null, 1, 100, marker, null, null, null),
            FullPermissions, default);
        Assert.Equal(2, losses.TotalCount);
        Assert.Equal("80", losses.KnownLossValueText);
        Assert.Equal(1, losses.UnknownCostCount);
        Assert.Equal(2, losses.CountCorrectionCount);
        Assert.Contains(losses.ByReason!, x => x.Reason == "DamageWriteOff");
        Assert.DoesNotContain(losses.ByReason!, x => x.Reason == "CountCorrection");

        // Masking: no cost/supplier/employee sides, never zero.
        var maskedPermissions = new HashSet<string>(StringComparer.Ordinal)
        {
            "reports.operational.view", "inventory.stock.view", "inventory.stores.view",
        };
        var maskedMovements = await service.StockMovementsAsync(
            new StockMovementsRequest(from, to, main.Id, store.Id, null, null, null, null, null, 1, 100),
            maskedPermissions, default);
        Assert.False(maskedMovements.IncludeCost);
        Assert.All(maskedMovements.Items, x => Assert.Null(x.KnownCostValueText));
        Assert.All(maskedMovements.Items, x => Assert.Null(x.ActorName));
        var maskedShortages = await service.ShortagesReportAsync(
            new ShortagesReportRequest(null, store.Id, null, null, marker, null, null, 1, 100),
            maskedPermissions, default);
        Assert.All(maskedShortages.Items, x => Assert.Null(x.SupplierNameAr));
        Assert.All(maskedShortages.Items, x => Assert.Null(x.ExpectedOrderValueText));
        var maskedCsv = await service.ExportShortagesCsvAsync(
            new ShortagesReportRequest(null, store.Id, null, null, marker, null, null, 1, 100),
            maskedPermissions, default);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);

        // Export = screen.
        var movementsCsv = await service.ExportStockMovementsCsvAsync(
            new StockMovementsRequest(from, to, main.Id, store.Id, null, null, null, null, null, 1, 100),
            FullPermissions, default);
        Assert.Contains("كارت حركة الصنف", movementsCsv);
        Assert.Contains(main.NameAr, movementsCsv);
        Assert.Contains("7758", movementsCsv);
        var stocktakePdf = await service.ExportStocktakeVariancesPdfAsync(
            new StocktakeVariancesRequest(from, to, null, store.Id, session.Id, null, null, null, null, null, null, 1, 100),
            FullPermissions, default);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(stocktakePdf, 0, 5));
        var shortagesCsv = await service.ExportShortagesCsvAsync(
            new ShortagesReportRequest(null, store.Id, null, null, marker, null, null, 1, 100),
            FullPermissions, default);
        Assert.Contains("النواقص واقتراح الطلب", shortagesCsv);
        Assert.Contains(mainShortage.SuggestedAfterOnOrderText!, shortagesCsv);
        var slowPdf = await service.ExportSlowMovingPdfAsync(
            new SlowMovingRequest(90, store.Id, 1, 25, null, slow.Id, null, null, null),
            FullPermissions, default);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(slowPdf, 0, 5));
        var lossesPdf = await service.ExportInventoryLossesPdfAsync(
            new InventoryLossesRequest(from, to, store.Id, null, 1, 100, marker, null, null, null),
            FullPermissions, default);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(lossesPdf, 0, 5));
        var valuationPdf = await service.ExportInventoryValuationPdfAsync(
            new InventoryValuationRequest { StoreId = store.Id, Search = marker, Page = 1, PageSize = 100 }, default);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(valuationPdf, 0, 5));

        // Registry parity.
        var catalog = await service.CatalogAsync(FullPermissions, default);
        foreach (var id in new[]
        {
            "inventory.stock-movements", "inventory.stocktake-variances", "inventory.shortages",
            "inventory.slow-moving", "inventory.losses", "inventory.valuation", "inventory.expiry",
        })
        {
            var definition = Assert.Single(catalog, x => x.Id == id);
            Assert.Contains("CSV", definition.SupportedExports);
            Assert.Contains("XLSX", definition.SupportedExports);
            Assert.Contains("PDF", definition.SupportedExports);
            Assert.Contains("PRINT", definition.SupportedExports);
        }

        await tx.RollbackAsync();
    }
}
