using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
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
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R12 products: Product360 totals equal the sales/purchases/stock/
/// expiry reports for the same filters, mixed units stay separate, unknown
/// cost/price never becomes zero, item code 7758 is not the barcode, derived
/// 100/3 vs manual-fixed 40, catalog-quality issues, masking and
/// export = screen.</summary>
public sealed class ProductsReportsR12Tests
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
        "reports.operational.view", "products.catalog.view", "inventory.stock.view",
        "inventory.stores.view", "reports.cost.view", "suppliers.view", "purchases.view",
        "purchases.financial.view", "employees.list.view", "reports.employee.view",
        "reports.export.standard", "sales.receipt.reprint",
    };

    [ExpiryReportFact]
    public async Task R12_product360_quality_and_price_changes_reconcile_and_mask()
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
        DateTimeOffset At(int month, int day) => new(2026, month, day, 10, 0, 0, TimeSpan.Zero);
        string Key() => Guid.NewGuid().ToString("N");

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن R12 {marker}", Lifecycle = StoreLocationLifecycle.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var box = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"علبة-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var strip = new UnitDefinition { Id = Guid.NewGuid(), NameAr = $"شريط-{marker}", CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        var actor = new UserAccount
        {
            Id = Guid.NewGuid(), Username = $"r12-{marker}", NormalizedUsername = $"R12-{marker}",
            DisplayName = $"موظف R12 {marker}", Status = AccountStatus.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        CatalogProduct Product(string name, ProductLifecycle lifecycle = ProductLifecycle.Active,
            string? nameEn = "R12 Product", bool documented = false) => new()
        {
            Id = Guid.NewGuid(), NameAr = name, NameEn = nameEn, Lifecycle = lifecycle,
            IsExpiryTracked = true, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(12, 20),
            AlternativeDataStatus = documented ? AlternativeDataStatus.Documented : AlternativeDataStatus.Undocumented,
            DosageFormCode = documented ? "Tablet" : null,
        };
        var product = Product($"صنف R12 الرئيسي {marker}", documented: true);
        var alternative = Product($"صنف R12 بديل {marker}", documented: true);
        var manual = Product($"صنف R12 يدوي {marker}");
        var bad = Product($"صنف R12 ناقص {marker}", nameEn: null);
        var retired = Product($"صنف R12 موقوف {marker}", ProductLifecycle.Retired);
        var supplier = new Supplier
        {
            Id = Guid.NewGuid(), Code = $"SUP-{marker}", NameAr = $"مورد R12 {marker}",
            LegacyOriginalCodeRaw = "1", Lifecycle = SupplierLifecycle.Active,
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        db.AddRange(store, box, strip, actor, product, alternative, manual, bad, retired, supplier);

        ProductIdentifier Identifier(CatalogProduct p, string kind, string value) => new()
        {
            Id = Guid.NewGuid(), CatalogProductId = p.Id, Kind = kind,
            RawValue = value, NormalizedValue = value.ToLowerInvariant(),
            ReviewState = "APPROVED", Provenance = "MODERN",
            CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        db.AddRange(
            Identifier(product, "ProductCode", "7758"),
            Identifier(product, "PrintBarcode", $"622{marker}"),
            Identifier(alternative, "PrintBarcode", $"623{marker}"),
            Identifier(manual, "PrintBarcode", $"624{marker}"));
        foreach (var p in new[] { product, alternative })
            db.Add(new ProductActiveIngredient
            {
                Id = Guid.NewGuid(), CatalogProductId = p.Id,
                IngredientName = $"Paracetamol {marker}", IngredientNormalized = $"paracetamol {marker}",
                StrengthValue = 500m, StrengthUnitCode = "mg", StrengthText = "500 mg",
                MatchKey = $"paracetamol {marker}|500|mg",
                CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            });

        ProductPackagingDefinition Packaging(CatalogProduct p)
        {
            var definition = new ProductPackagingDefinition
            {
                Id = Guid.NewGuid(), CatalogProductId = p.Id, VersionNumber = 1,
                Status = PackagingDefinitionStatus.Approved,
                CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            };
            db.Add(definition);
            db.AddRange(
                new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = box.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true },
                new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = strip.Id, LevelOrder = 2, UnitsPerReferenceUnit = 3m, Sellable = true, Purchasable = false });
            return definition;
        }
        var packaging = Packaging(product);
        Packaging(alternative);
        Packaging(manual);

        ProductSalePrice Price(CatalogProduct p, UnitDefinition unit, decimal price,
            SalePriceKind kind, DateTimeOffset effective, SalePriceStatus status = SalePriceStatus.Active) => new()
        {
            Id = Guid.NewGuid(), CatalogProductId = p.Id, UnitDefinitionId = unit.Id,
            Price = price, PriceKind = kind, Currency = "EGP", Status = status,
            EffectiveFromUtc = effective,
            EffectiveToUtc = status == SalePriceStatus.Retired ? At(12, 10) : null,
            CreatedByUserId = actor.Id, CreatedAtUtc = effective,
        };
        var oldBase = Price(product, box, 90m, SalePriceKind.Base, At(11, 1), SalePriceStatus.Retired);
        var basePrice = Price(product, box, 100m, SalePriceKind.Base, At(12, 10));
        var derivedStrip = Price(product, strip, 33.3333m, SalePriceKind.Derived, At(12, 10));
        var manualBase = Price(manual, box, 100m, SalePriceKind.Base, At(12, 5));
        var manualStrip = Price(manual, strip, 40m, SalePriceKind.ManualFixed, At(12, 5));
        db.AddRange(oldBase, basePrice, derivedStrip, manualBase, manualStrip,
            Price(alternative, box, 95m, SalePriceKind.Base, At(12, 5)));

        var batch = new ProductPriceBulkBatch
        {
            Id = Guid.NewGuid(), IdempotencyKey = Key(), RequestFingerprint = Key(),
            Reason = $"تحديث جماعي {marker}", ChangedCount = 1, UnchangedCount = 0,
            ResultJson = "{}", CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 10),
        };
        db.Add(batch);
        ProductLabelPrintQueueItem Label(ProductSalePrice price, ProductLabelQueueStatus status,
            string source, string? reference = null) => new()
        {
            Id = Guid.NewGuid(), CatalogProductId = price.CatalogProductId,
            UnitDefinitionId = price.UnitDefinitionId, ProductSalePriceId = price.Id,
            PriceTextSnapshot = price.Price.ToString("0.####"),
            BarcodeValueSnapshot = $"622{marker}", ItemCodeSnapshot = "7758",
            SupplierCodeSnapshot = "1", Quantity = 1, Status = status, Source = source,
            SourceReferenceId = reference, CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 10),
            PrintedAtUtc = status == ProductLabelQueueStatus.Printed ? At(12, 11) : null,
            CancelledAtUtc = status == ProductLabelQueueStatus.Cancelled ? At(12, 11) : null,
        };
        db.AddRange(
            Label(basePrice, ProductLabelQueueStatus.Pending, "BulkPrice", batch.Id.ToString()),
            Label(basePrice, ProductLabelQueueStatus.Printed, "BulkPrice", batch.Id.ToString()),
            Label(derivedStrip, ProductLabelQueueStatus.Cancelled, "Manual"));

        (StockIdentity Identity, StockBalance Balance) Position(
            CatalogProduct p, UnitDefinition unit, decimal qty, DateOnly? expiry,
            BatchIdentityStatus batchStatus, string? batchRef = null)
        {
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = p.Id, StoreLocationId = store.Id,
                UnitDefinitionId = unit.Id, ExpiryDate = expiry,
                BatchIdentityStatus = batchStatus, BatchReference = batchRef,
                StockIdentityKey = Key(), Provenance = "MODERN",
                CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            };
            var balance = new StockBalance
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = qty,
                ExactQuantityNumerator = ((long)qty).ToString(), ExactQuantityDenominator = "1",
                Status = InventoryStockStatus.Available, EvidenceSource = "MODERN",
                UpdatedAtUtc = At(12, 20),
            };
            db.AddRange(identity, balance);
            return (identity, balance);
        }
        var near = Position(product, box, 10m, new DateOnly(2027, 1, 30),
            BatchIdentityStatus.Verified, $"B-{marker}");
        var expired = Position(product, strip, 5m, new DateOnly(2026, 12, 1),
            BatchIdentityStatus.Verified, $"E-{marker}");
        var unknownExpiry = Position(product, box, 2m, null, BatchIdentityStatus.NotSupplied);
        Position(retired, box, 3m, new DateOnly(2027, 6, 1),
            BatchIdentityStatus.Verified, $"R-{marker}");
        var receiptMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = near.Identity.Id,
            CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = box.Id,
            Quantity = 10m, ExactQuantityNumerator = "10", ExactQuantityDenominator = "1",
            MovementType = StockMovementType.Receipt, State = StockMovementState.Posted,
            SourceModule = "purchases", SourceDocumentId = Key(),
            IdempotencyKey = Key(), ActorUserId = actor.Id,
            EffectiveAtUtc = At(12, 5), CreatedAtUtc = At(12, 5), PostedAtUtc = At(12, 5),
        };
        var expiredMovement = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = expired.Identity.Id,
            CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = strip.Id,
            Quantity = 5m, ExactQuantityNumerator = "5", ExactQuantityDenominator = "1",
            MovementType = StockMovementType.Receipt, State = StockMovementState.Posted,
            SourceModule = "purchases", SourceDocumentId = Key(),
            IdempotencyKey = Key(), ActorUserId = actor.Id,
            EffectiveAtUtc = At(11, 5), CreatedAtUtc = At(11, 5), PostedAtUtc = At(11, 5),
        };
        db.AddRange(receiptMovement, expiredMovement);
        db.AddRange(
            new InventoryCostLayer
            {
                Id = Guid.NewGuid(), StockIdentityId = near.Identity.Id,
                SourceStockMovementId = receiptMovement.Id,
                SourceDocumentId = Key(), Status = InventoryCostStatus.Verified,
                RemainingValue = 600m, OriginalValue = 800m, SourceAmount = 800m,
                OriginalQuantityNumerator = "10", OriginalQuantityDenominator = "1",
                RemainingQuantityNumerator = "10", RemainingQuantityDenominator = "1",
                EffectiveAtUtc = At(12, 5), CreatedAtUtc = At(12, 5),
            },
            new InventoryCostLayer
            {
                Id = Guid.NewGuid(), StockIdentityId = expired.Identity.Id,
                SourceStockMovementId = expiredMovement.Id,
                SourceDocumentId = Key(), Status = InventoryCostStatus.Unknown,
                RemainingValue = null,
                OriginalQuantityNumerator = "5", OriginalQuantityDenominator = "1",
                RemainingQuantityNumerator = "5", RemainingQuantityDenominator = "1",
                EffectiveAtUtc = At(12, 5), CreatedAtUtc = At(12, 5),
            });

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
            CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            PackagingDefinitionId = packaging.Id, PackagingVersionNumber = 1,
            QuantityText = "10", BonusQuantityText = "0", PublicPrice = 100m,
            DiscountPercent = 20m, UnitCost = 80m, LineTotal = 800m,
            ExpiryDate = new DateOnly(2027, 1, 30), BatchReference = $"B-{marker}",
        };
        var receipt = new GoodsReceipt
        {
            Id = Guid.NewGuid(), PurchaseDocumentId = purchase.Id, IdempotencyKey = Key(),
            Status = GoodsReceiptStatus.Posted, PostedAtUtc = At(12, 5),
            CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 5), UpdatedAtUtc = At(12, 5),
        };
        db.AddRange(purchase, purchaseLine, receipt, new GoodsReceiptLine
        {
            Id = Guid.NewGuid(), GoodsReceiptId = receipt.Id, PurchaseLineId = purchaseLine.Id,
            StockIdentityId = near.Identity.Id, UnitDefinitionId = box.Id,
            QuantityText = "10", CostStatus = "Verified", CostAmount = 800m,
        }, new SupplierProductAssociation
        {
            Id = Guid.NewGuid(), SupplierId = supplier.Id, CatalogProductId = product.Id,
            SupplierProductCode = $"SP-{marker}", LastBuyPrice = 80m, LastPublicPrice = 100m,
            LastDiscountPercent = 20m, LastTermsAtUtc = At(12, 5),
            LastPurchaseLineId = purchaseLine.Id, IsActive = true,
            CreatedAtUtc = At(12, 5), UpdatedAtUtc = At(12, 5),
        });

        SaleDocument Sale(long number, DateTimeOffset posted) => new()
        {
            Id = Guid.NewGuid(), DocumentNumber = number, StoreLocationId = store.Id,
            Status = SaleDocumentStatus.Posted, Currency = "EGP", IdempotencyKey = Key(),
            RequestFingerprint = Key(), ActorUserId = actor.Id,
            CreatedAtUtc = posted, PostedAtUtc = posted,
        };
        SaleLine Line(SaleDocument doc, UnitDefinition unit, string qty, decimal gross,
            decimal total, InventoryCostStatus costStatus, decimal? cost) => new()
        {
            Id = Guid.NewGuid(), SaleDocumentId = doc.Id, LineNumber = 1,
            CatalogProductId = product.Id, UnitDefinitionId = unit.Id,
            StockIdentityId = near.Identity.Id, PriceId = basePrice.Id,
            ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = unit.NameAr,
            QuantityText = qty, ExactQuantityNumerator = qty, ExactQuantityDenominator = "1",
            UnitPrice = total, GrossAmount = gross, LineTotal = total,
            PackagingDefinitionId = packaging.Id, PackagingVersionNumber = 1,
            CostStatus = costStatus, CostAmount = cost,
        };
        var sale1 = Sale(91001, At(12, 15));
        sale1.Total = 180m; sale1.Subtotal = 200m;
        var saleLine1 = Line(sale1, box, "2", 200m, 180m, InventoryCostStatus.Verified, 160m);
        var sale2 = Sale(91002, At(12, 16));
        sale2.Total = 66.67m; sale2.Subtotal = 66.67m;
        var saleLine2 = Line(sale2, strip, "2", 66.67m, 66.67m, InventoryCostStatus.Unknown, null);
        db.AddRange(sale1, saleLine1, sale2, saleLine2);

        var saleReturn = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = 92001, OriginalSaleId = sale1.Id,
            StoreLocationId = store.Id, RefundMethod = "Cash", TotalRefundAmount = 90m,
            Status = SaleReturnStatus.Posted, IdempotencyKey = Key(), RequestFingerprint = Key(),
            ActorUserId = actor.Id, Reason = $"مرتجع {marker}", CreatedAtUtc = At(12, 20),
        };
        db.AddRange(saleReturn, new SaleReturnLine
        {
            Id = Guid.NewGuid(), SaleReturnId = saleReturn.Id, OriginalSaleLineId = saleLine1.Id,
            CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            StockIdentityId = near.Identity.Id, QuantityText = "1",
            ExactQuantityNumerator = "1", ExactQuantityDenominator = "1",
            Disposition = ReturnDisposition.Available,
        });

        db.Add(new InventoryShortage
        {
            Id = Guid.NewGuid(), ProductId = product.Id, StoreId = store.Id,
            UnitDefinitionId = strip.Id, RequestedNumerator = "6", RequestedDenominator = "1",
            PreferredSupplierId = supplier.Id, IdempotencyKey = Key(),
            Source = InventoryShortageSource.Manual, Status = InventoryShortageStatus.Pending,
            CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
        });
        var order = new PurchaseOrder
        {
            Id = Guid.NewGuid(), OrderNumber = $"PO-{marker}", SupplierId = supplier.Id,
            StoreLocationId = store.Id, Status = PurchaseOrderStatus.Open,
            IdempotencyKey = Key(), RequestFingerprint = Key(), CreatedByUserId = actor.Id,
            CreatedAtUtc = At(12, 21), UpdatedAtUtc = At(12, 21),
        };
        db.AddRange(order, new PurchaseOrderLine
        {
            Id = Guid.NewGuid(), PurchaseOrderId = order.Id, LineNumber = 1,
            CatalogProductId = product.Id, UnitDefinitionId = box.Id,
            OrderedNumerator = "20", OrderedDenominator = "1",
            ExpectedPublicPrice = 100m, ExpectedDiscountPercent = 20m,
        });
        db.Add(new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = near.Identity.Id,
            CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = box.Id,
            Quantity = -2m, ExactQuantityNumerator = "-2", ExactQuantityDenominator = "1",
            MovementType = StockMovementType.Sale, State = StockMovementState.Posted,
            SourceModule = "sales", SourceDocumentId = sale1.Id.ToString(),
            IdempotencyKey = Key(), ActorUserId = actor.Id,
            EffectiveAtUtc = At(12, 15), CreatedAtUtc = At(12, 15), PostedAtUtc = At(12, 15),
        });
        var countSession = new StockCountSession
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id,
            CreatedByUserId = actor.Id, CreatedAtUtc = At(12, 22), UpdatedAtUtc = At(12, 22),
        };
        db.AddRange(countSession, new StockCountItem
        {
            Id = Guid.NewGuid(), StockCountSessionId = countSession.Id,
            CatalogProductId = product.Id, IdempotencyKey = Key(),
            RequestFingerprint = Key(), ExpectedFingerprint = Key(),
            BeforeExactNumerator = "12", BeforeExactDenominator = "1",
            AfterExactNumerator = "10", AfterExactDenominator = "1",
            CountedByUserId = actor.Id, CountedAtUtc = At(12, 22),
        });
        db.Add(new SecurityAuditLog
        {
            Id = Guid.NewGuid(), EventType = "PRODUCT_SALE_PRICE_CREATED", Module = "products",
            Action = "bulk_price_update", ResourceType = "catalog_product",
            ResourceId = product.Id.ToString(), ActorUserId = actor.Id,
            Result = "SUCCESS", OccurredAtUtc = At(12, 10),
        });
        await db.SaveChangesAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db, calendar, clock), new FakeShortages(), new FakeAlerts());

        var from = new DateOnly(2026, 12, 1);
        var to = new DateOnly(2026, 12, 31);
        var report = await service.Product360Async(
            new Product360Request(product.Id, from, to, store.Id), FullPermissions, default);

        // Identity: item code is not the barcode; supplier code only when known.
        Assert.Equal("7758", report.ItemCode);
        Assert.Contains(report.Identifiers, x => x.Kind == "PrintBarcode" && x.Value == $"622{marker}");
        Assert.DoesNotContain(report.Identifiers, x => x.Kind == "PrintBarcode" && x.Value == "7758");
        var nearRow = report.Stock.Single(x => x.StockIdentityId == near.Identity.Id);
        Assert.Equal("1", nearRow.SupplierCode);
        Assert.True(nearRow.Sellable);
        Assert.Null(report.Stock.Single(x => x.StockIdentityId == unknownExpiry.Identity.Id).SupplierCode);

        // Derived price exactness.
        var stripPrice = report.CurrentPrices.Single(x => x.UnitId == strip.Id);
        Assert.Equal("100/3", stripPrice.ExactPriceText);
        Assert.Equal("1 = 33.33 · 2 = 66.67 · 3 = 100", stripPrice.PayableExamplesText);

        // Mixed units separate; sales totals reconcile.
        Assert.Equal(2, report.SalesByUnit.Count);
        var boxSales = report.SalesByUnit.Single(x => x.UnitId == box.Id);
        Assert.Equal("2", boxSales.QuantityText);
        Assert.Equal("180", boxSales.NetText);
        Assert.Equal("90", boxSales.ReturnCommercialKnownText);
        Assert.Equal("90", boxSales.NetAfterReturnsKnownText);
        Assert.Equal("20", boxSales.KnownProfitText);
        var stripSales = report.SalesByUnit.Single(x => x.UnitId == strip.Id);
        Assert.Null(stripSales.KnownProfitText); // unknown cost, never zero profit
        Assert.Equal(1, stripSales.UnknownCostLines);
        Assert.Equal("246.67", report.SalesTotals.NetText);
        Assert.Equal("156.67", report.SalesTotals.NetAfterReturnsKnownText);

        // Dashboard product performance = Product360 sales for same period.
        var dashboard = await service.OwnerDashboardAsync(new OwnerDashboardRequest(
            "custom", from, to, marker, "value", "desc", 1, 25), FullPermissions, default);
        var dashboardRows = dashboard.Products!.Items.Where(x => x.ProductId == product.Id).ToArray();
        Assert.Equal(report.SalesTotals.NetText,
            dashboardRows.Sum(x => decimal.Parse(x.LineValueText)).ToString("0.####"));

        // Purchases embedded = R11 purchases analysis item grain.
        var purchases = await service.PurchasesAnalysisAsync(new PurchasesAnalysisRequest(
            from, to, null, product.Id, null, store.Id, null, null, "item",
            null, "value", "desc", 1, 25), FullPermissions, default);
        Assert.Equal(purchases.Totals.ValueText, report.Purchases!.Totals.ValueText);
        Assert.Equal("800", report.Purchases.Totals.ValueText);
        Assert.Contains(report.SupplierTermsHistory!.Items,
            x => x.EffectiveUnitCostText == "80" && x.IsLastForGroup);

        // Expiry counts = expiry report for the same product/store.
        var expiry = await service.ExpiryReportAsync(new ExpiryReportRequest(
            marker, store.Id, "All", 180, null, null, false, null, null, 1, 100),
            includeCost: true, includeSupplier: true, default);
        var expiryForProduct = expiry.Items.Where(x => x.ProductId == product.Id).ToArray();
        Assert.Equal(report.StockTotals.ExpiredCount,
            expiryForProduct.Count(x => x.Bucket == "Expired"));
        Assert.Equal(report.StockTotals.NearExpiryCount,
            expiryForProduct.Count(x => x.Bucket == "NearExpiry"));
        Assert.Equal(report.StockTotals.UnknownExpiryCount,
            expiryForProduct.Count(x => x.Bucket == "UnknownExpiry"));
        Assert.Equal("600", report.StockTotals.KnownPhysicalValueText);
        Assert.Equal("600", report.StockTotals.KnownSellableValueText);
        Assert.Equal(2, report.StockTotals.UnknownCostPositions); // expired unknown layer + no-layer position

        Assert.Contains(report.Alternatives, x => x.ProductId == alternative.Id);
        Assert.Single(report.Shortages);
        Assert.Equal("20", report.OnOrder.Single().RemainingText);
        Assert.Equal("-2", report.Stocktakes.Single().VarianceText);
        Assert.Equal(1, report.PendingLabelCount);
        Assert.Contains(report.RecentAudit, x => x.Action == "bulk_price_update");

        // Manual-fixed preserved with warning.
        var manualReport = await service.Product360Async(
            new Product360Request(manual.Id, from, to, null), FullPermissions, default);
        var manualStripPrice = manualReport.CurrentPrices.Single(x => x.UnitId == strip.Id);
        Assert.Equal("40", manualStripPrice.PriceText);
        Assert.NotNull(manualStripPrice.WarningAr);

        // Catalog quality finds the seeded issues with fix links.
        var quality = await service.CatalogQualityAsync(new CatalogQualityRequest(
            marker, null, null, null, null, null, 1, 100), FullPermissions, default);
        Assert.Contains(quality.Items, x => x.ProductId == bad.Id && x.Issue == "missing-barcode");
        Assert.Contains(quality.Items, x => x.ProductId == bad.Id && x.Issue == "missing-price");
        Assert.Contains(quality.Items, x => x.ProductId == bad.Id && x.Issue == "packaging-not-approved");
        Assert.Contains(quality.Items, x => x.ProductId == retired.Id && x.Issue == "retired-with-stock");
        Assert.All(quality.Items, x => Assert.False(string.IsNullOrWhiteSpace(x.ActionPath)));
        Assert.Equal(quality.TotalCount, quality.Totals.IssueCount);

        // Price changes: old/new, bulk batch, labels, manual warning.
        var changes = await service.PriceChangesAsync(new PriceChangesRequest(
            from, to, product.Id, null, null, null, null, "effective", "desc", 1, 25),
            FullPermissions, default);
        var baseChange = changes.Items.Single(x => x.PriceId == basePrice.Id);
        Assert.Equal("90", baseChange.OldPriceText);
        Assert.Equal("100", baseChange.NewPriceText);
        Assert.Equal("BulkPrice", baseChange.Source);
        Assert.Equal(batch.Id, baseChange.BulkBatchId);
        Assert.Equal(1, baseChange.PendingLabels);
        Assert.Equal(1, baseChange.PrintedLabels);
        var manualChanges = await service.PriceChangesAsync(new PriceChangesRequest(
            from, to, manual.Id, strip.Id, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.NotNull(manualChanges.Items.Single().WarningAr);
        Assert.Equal("40", manualChanges.Items.Single().NewPriceText);

        // Masking: no cost/supplier/employee/purchases sides, never zero.
        var maskedPermissions = new HashSet<string>(StringComparer.Ordinal)
        {
            "reports.operational.view", "products.catalog.view",
            "inventory.stock.view", "inventory.stores.view",
        };
        var masked = await service.Product360Async(
            new Product360Request(product.Id, from, to, store.Id), maskedPermissions, default);
        Assert.Null(masked.SalesTotals.KnownProfitText);
        Assert.Null(masked.StockTotals.KnownPhysicalValueText);
        Assert.All(masked.Stock, x => Assert.Null(x.SupplierCode));
        Assert.Null(masked.Purchases);
        Assert.Empty(masked.SupplierLastTerms);
        var maskedCsv = await service.ExportProduct360CsvAsync(
            new Product360Request(product.Id, from, to, store.Id), maskedPermissions, default);
        Assert.Contains("محجوب بالصلاحية", maskedCsv);
        Assert.DoesNotContain("600", maskedCsv);

        // Export = screen rows.
        var csv = await service.ExportProduct360CsvAsync(
            new Product360Request(product.Id, from, to, store.Id), FullPermissions, default);
        Assert.Contains("7758", csv);
        Assert.Contains(report.SalesTotals.NetText, csv);
        Assert.Contains("ملف الصنف 360", csv);
        var qualityCsv = await service.ExportCatalogQualityCsvAsync(new CatalogQualityRequest(
            marker, null, null, null, null, null, 1, 25), FullPermissions, default);
        Assert.Contains("جودة بيانات الأصناف", qualityCsv);
        var changesPdf = await service.ExportPriceChangesPdfAsync(new PriceChangesRequest(
            from, to, product.Id, null, null, null, null, null, null, 1, 25),
            FullPermissions, default);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(changesPdf, 0, 5));

        // Registry parity.
        var catalog = await service.CatalogAsync(FullPermissions, default);
        Assert.Contains(catalog, x => x.Id == "products.360");
        Assert.Contains(catalog, x => x.Id == "products.catalog-quality");
        Assert.Contains(catalog, x => x.Id == "products.price-changes");

        await tx.RollbackAsync();
    }
}
