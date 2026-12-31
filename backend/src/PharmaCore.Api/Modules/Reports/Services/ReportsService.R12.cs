using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Services;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R12 products: Product360, catalog quality and price changes.
/// Screen, print, CSV, XLSX and PDF consume these same DTO rows. Purchases
/// and supplier-terms history reuse the R11 reports verbatim (same rows, same
/// basis labels) instead of a second calculation; sales use the §8/§9 posted
/// basis, stock/expiry the expiry-report scope, valuation the cost-layer
/// definition. Cost/profit, supplier identity and employee identity are
/// masked (null, never zero) without their permission everywhere.</summary>
public sealed partial class ReportsService
{
    private static bool CanR12Cost(ISet<string> permissions) =>
        permissions.Contains("reports.cost.view") || permissions.Contains("purchases.financial.view");
    private static bool CanR12Supplier(ISet<string> permissions) =>
        permissions.Contains("suppliers.view");

    private static string LifecycleLabelAr(string lifecycle) => lifecycle switch
    {
        "Active" => "نشط",
        "Draft" => "مسودة",
        "Retired" => "موقوف / متقاعد",
        _ => lifecycle,
    };

    private static string IdentifierKindLabelAr(string kind) => kind switch
    {
        "PrintBarcode" => "باركود قابل للمسح",
        "ProductCode" => "كود الصنف",
        "InternalCode" => "كود داخلي",
        "FastCode" => "كود سريع",
        _ => "معرّف آخر",
    };

    private static string PriceKindLabelAr(string kind) => kind switch
    {
        "Base" => "سعر جمهور الوحدة الكاملة",
        "Derived" => "محسوب تلقائيًا من الوحدة الكاملة",
        "ManualFixed" => "ثابت يدويًا",
        _ => kind,
    };

    private static string StockStatusLabelAr(string status) => status switch
    {
        "Available" => "رصيد مثبت",
        "EstablishedZero" => "مثبت بصفر",
        "NotEstablished" => "رصيد غير مثبت",
        "UnresolvedUnit" => "وحدة غير محسومة",
        "UnresolvedStore" => "مخزن غير محسوم",
        "BlockedPendingApproval" => "محجوب لحين الاعتماد",
        _ => status,
    };

    private static string ExpiryBucketLabelAr(string bucket) => bucket switch
    {
        "Expired" => "منتهية الصلاحية",
        "NearExpiry" => "قربت تنتهي خلال 180 يوم",
        "UnknownExpiry" => "بدون تاريخ صلاحية مثبت",
        "Valid" => "سارية بعد فترة قرب الانتهاء",
        "NotTracked" => "لا تُتابع صلاحيته",
        _ => bucket,
    };

    private static string MovementTypeLabelAr(string type) => type switch
    {
        "Opening" => "رصيد افتتاحي",
        "Receipt" => "استلام شراء",
        "Sale" => "بيع",
        "PurchaseReturn" => "مرتجع مشتريات",
        "SalesReturn" => "مرتجع بيع",
        "Adjustment" => "تسوية / جرد",
        "TransferOut" => "تحويل صادر",
        "TransferIn" => "تحويل وارد",
        _ => type,
    };

    private static string LabelStatusLabelAr(string status) => status switch
    {
        "Pending" => "في الانتظار",
        "Printed" => "اتطبع",
        "Cancelled" => "اتلغى",
        _ => status,
    };

    private static string PriceSourceLabelAr(string source) => source switch
    {
        "BulkPrice" => "تحديث جماعي",
        "SinglePrice" => "تعديل سعر فردي",
        "Purchase" => "من فاتورة شراء",
        "Manual" => "يدوي",
        "DerivedFromBase" => "محسوب من تغيير سعر الوحدة الكاملة",
        "ManualFixedPreserved" => "ثابت يدويًا — لم يتغير",
        _ => "غير مسجل المصدر",
    };

    private static ExactRational? ExactQty(string? numerator, string? denominator, decimal? fallback)
    {
        if (BigInteger.TryParse(numerator, out var n) && BigInteger.TryParse(denominator, out var d)
            && !d.IsZero && ExactRational.TryCreate(n, d, out var exact))
            return exact;
        return fallback.HasValue ? ExactRational.FromDecimal(fallback.Value) : null;
    }

    private static string QtyText(ExactRational value) =>
        value.TryToDecimal(out var dec) ? Fmt(dec) : value.ToString();

    private static string? QtyText(ExactRational? value) =>
        value.HasValue ? QtyText(value.Value) : null;

    private static R12UnitQuantityDto[] UnitQuantities(
        IEnumerable<(Guid UnitId, string UnitNameAr, ExactRational Quantity)> rows) =>
        rows.GroupBy(x => (x.UnitId, x.UnitNameAr))
            .Select(g => new R12UnitQuantityDto(g.Key.UnitId, g.Key.UnitNameAr,
                QtyText(g.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(x.Quantity)))))
            .OrderBy(x => x.UnitNameAr, StringComparer.Ordinal).ToArray();

    /// <summary>Item code resolution identical to the label rule: a unique
    /// ProductCode/InternalCode, else the legacy source id, else unknown.
    /// Ambiguous codes are disclosed, never guessed; never the barcode.</summary>
    private static (string? Code, bool Ambiguous) ResolveItemCode(
        IReadOnlyList<ProductIdentifier> identifiers, string? legacySourceId)
    {
        var codes = identifiers
            .Where(x => x.Kind is "ProductCode" or "InternalCode"
                && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .OrderBy(x => x.Kind == "ProductCode" ? 0 : 1).ThenBy(x => x.RawValue, StringComparer.Ordinal)
            .Select(x => x.RawValue.Trim()).Where(x => x.Length > 0)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (codes.Length == 1) return (codes[0], false);
        if (codes.Length > 1) return (null, true);
        return (string.IsNullOrWhiteSpace(legacySourceId) ? null : legacySourceId.Trim(), false);
    }

    private async Task<Dictionary<Guid, string>> UserNamesAsync(
        IEnumerable<Guid?> userIds, bool include, CancellationToken ct)
    {
        if (!include) return [];
        var ids = userIds.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await db.UserAccounts.AsNoTracking().Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
    }

    private static string? UserName(Dictionary<Guid, string> names, Guid? id, bool include) =>
        include && id.HasValue && names.TryGetValue(id.Value, out var name) ? name : null;

    // ---------- Product360 ----------

    public async Task<Product360Response> Product360Async(
        Product360Request request, ISet<string> permissions, CancellationToken ct)
    {
        var (from, to) = R9Period(request.From, request.To);
        var product = await db.CatalogProducts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.ProductId, ct)
            ?? throw InvalidField("productId", "الصنف غير موجود.");
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var horizonEnd = businessDate.AddDays(180);
        var includeCost = CanR12Cost(permissions);
        var includeSupplier = CanR12Supplier(permissions);
        var includeEmployee = CanEmployee(permissions);
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));

        var identifiers = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id)
            .OrderBy(x => x.Kind).ThenBy(x => x.RawValue).ToListAsync(ct);
        var (itemCode, itemCodeAmbiguous) = ResolveItemCode(identifiers, product.LegacySourceId);

        var packaging = await db.ProductPackagingDefinitions.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id && x.Status == PackagingDefinitionStatus.Approved)
            .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
        var levels = packaging is null
            ? new List<ProductPackagingLevel>()
            : await db.ProductPackagingLevels.AsNoTracking()
                .Where(x => x.ProductPackagingDefinitionId == packaging.Id)
                .OrderBy(x => x.LevelOrder).ToListAsync(ct);
        var unitIds = levels.Select(x => x.UnitDefinitionId).ToHashSet();
        var prices = await db.ProductSalePrices.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id && x.Status == SalePriceStatus.Active
                && x.EffectiveToUtc == null)
            .OrderBy(x => x.UnitDefinitionId).ToListAsync(ct);
        unitIds.UnionWith(prices.Select(x => x.UnitDefinitionId));
        var unitNames = await db.UnitDefinitions.AsNoTracking()
            .Where(x => unitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x, ct);
        string UnitName(Guid id) => unitNames.TryGetValue(id, out var unit) ? unit.NameAr : "وحدة غير معروفة";

        var baseLevel = levels.OrderBy(x => x.LevelOrder).FirstOrDefault();
        var basePrice = baseLevel is null ? null
            : prices.FirstOrDefault(x => x.UnitDefinitionId == baseLevel.UnitDefinitionId);
        var priceNames = await UserNamesAsync(prices.Select(x => x.CreatedByUserId), includeEmployee, ct);
        var currentPrices = prices.Select(price =>
        {
            var level = levels.FirstOrDefault(x => x.UnitDefinitionId == price.UnitDefinitionId);
            string? exactText = null, examples = null, warning = null;
            if (level is not null && basePrice is not null && level.LevelOrder > 1)
            {
                var derived = ProductPricingCalculator.DerivedUnitPrice(
                    basePrice.Price, level.UnitsPerReferenceUnit);
                if (price.PriceKind == SalePriceKind.Derived)
                {
                    exactText = ProductPricingCalculator.ExactText(derived);
                    examples = string.Join(" · ", Enumerable.Range(1, 3).Select(qty =>
                        $"{qty} = {Fmt(ProductPricingCalculator.LineTotal(ExactRational.FromDecimal(qty), derived))}"));
                }
                else if (price.PriceKind == SalePriceKind.ManualFixed)
                {
                    warning = ProductPricingCalculator.ManualFixedWarning(
                        UnitName(price.UnitDefinitionId), price.Price, basePrice.Price,
                        level.UnitsPerReferenceUnit);
                    exactText = ProductPricingCalculator.ExactText(derived);
                }
            }
            return new Product360PriceDto(price.Id, price.UnitDefinitionId,
                UnitName(price.UnitDefinitionId), Fmt(price.Price), price.PriceKind.ToString(),
                PriceKindLabelAr(price.PriceKind.ToString()), exactText, examples, warning,
                price.EffectiveFromUtc,
                includeEmployee ? price.CreatedByUserId : null,
                UserName(priceNames, price.CreatedByUserId, includeEmployee));
        }).OrderBy(x => levels.FirstOrDefault(l => l.UnitDefinitionId == x.UnitId)?.LevelOrder ?? 99)
          .ThenBy(x => x.UnitNameAr, StringComparer.Ordinal).ToArray();

        // Stock: every position of the product (physical), sellable by the
        // expiry-report rule, valuation by the cost-layer definition.
        var positions = await (from balance in db.StockBalances.AsNoTracking()
                               join identity in db.StockIdentities.AsNoTracking()
                                   on balance.StockIdentityId equals identity.Id
                               join store in db.StoreLocations.AsNoTracking()
                                   on identity.StoreLocationId equals store.Id
                               join unit in db.UnitDefinitions.AsNoTracking()
                                   on identity.UnitDefinitionId equals unit.Id
                               where identity.CatalogProductId == product.Id
                               where request.StoreId == null || identity.StoreLocationId == request.StoreId
                               select new { Balance = balance, Identity = identity, Store = store, Unit = unit })
            .ToListAsync(ct);
        var identityIds = positions.Select(x => x.Identity.Id).ToArray();
        var layers = includeCost
            ? await db.InventoryCostLayers.AsNoTracking()
                .Where(x => identityIds.Contains(x.StockIdentityId)
                    && x.RemainingQuantityNumerator != "0").ToListAsync(ct)
            : [];
        var layerByIdentity = layers.GroupBy(x => x.StockIdentityId).ToDictionary(g => g.Key, g => new
        {
            KnownValue = g.Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                .Sum(x => x.RemainingValue ?? 0m),
            KnownCount = g.Count(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero),
            UnknownCount = g.Count(x => x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)),
        });
        var stockSuppliers = includeSupplier
            ? await PurchasesReader.ReadSuppliersByStockIdentityAsync(identityIds, ct)
            : null;
        var supplierCodes = new Dictionary<Guid, string?>();
        if (includeSupplier && stockSuppliers is not null)
        {
            var supplierIds = stockSuppliers.Values
                .Select(x => x.SupplierId).Distinct().ToArray();
            var suppliers = await db.Suppliers.AsNoTracking()
                .Where(x => supplierIds.Contains(x.Id)).ToListAsync(ct);
            foreach (var supplier in suppliers)
                supplierCodes[supplier.Id] = !string.IsNullOrWhiteSpace(supplier.LegacyOriginalCodeRaw)
                    ? supplier.LegacyOriginalCodeRaw.Trim()
                    : supplier.Code.StartsWith("LEG-", StringComparison.Ordinal)
                        && !string.IsNullOrWhiteSpace(supplier.LegacySourceId)
                        ? supplier.LegacySourceId.Trim() : supplier.Code;
        }

        bool IsSellable(InventoryStockStatus status, StoreLocationLifecycle store,
            DateOnly? expiry, BatchIdentityStatus batch, string provenance)
        {
            if (status != InventoryStockStatus.Available) return false;
            if (store != StoreLocationLifecycle.Active) return false;
            if (!string.Equals(provenance, "MODERN", StringComparison.Ordinal)) return false;
            if (batch is not (BatchIdentityStatus.Verified or BatchIdentityStatus.Absent
                or BatchIdentityStatus.ExpiryOnly)) return false;
            if (batch is BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly
                && !expiry.HasValue) return false;
            if (batch == BatchIdentityStatus.Absent && expiry.HasValue) return false;
            if (expiry.HasValue && expiry.Value < businessDate) return false;
            return true;
        }
        string Bucket(DateOnly? expiry) => expiry is null
            ? product.IsExpiryTracked ? "UnknownExpiry" : "NotTracked"
            : expiry.Value < businessDate ? "Expired"
            : expiry.Value <= horizonEnd ? "NearExpiry" : "Valid";

        var stockRows = positions.Select(row =>
        {
            var sellable = IsSellable(row.Balance.Status, row.Store.Lifecycle,
                row.Identity.ExpiryDate, row.Identity.BatchIdentityStatus, row.Identity.Provenance);
            var bucket = Bucket(row.Identity.ExpiryDate);
            layerByIdentity.TryGetValue(row.Identity.Id, out var cost);
            PharmaCore.Api.Modules.SuppliersPurchases.Interfaces.StockIdentitySupplier? supplier = null;
            stockSuppliers?.TryGetValue(row.Identity.Id, out supplier);
            return new Product360StockRowDto(
                row.Identity.Id, row.Store.Id, row.Store.NameAr, row.Unit.Id, row.Unit.NameAr,
                QtyText(ExactQty(row.Balance.ExactQuantityNumerator,
                    row.Balance.ExactQuantityDenominator, row.Balance.Quantity)),
                row.Balance.Status.ToString(), StockStatusLabelAr(row.Balance.Status.ToString()),
                row.Identity.ExpiryDate,
                row.Identity.ExpiryDate is { } expiry ? expiry.DayNumber - businessDate.DayNumber : null,
                bucket, ExpiryBucketLabelAr(bucket),
                row.Identity.BatchReference, row.Identity.BatchIdentityStatus.ToString(),
                sellable,
                sellable ? null : row.Balance.Status != InventoryStockStatus.Available
                    ? StockStatusLabelAr(row.Balance.Status.ToString())
                    : bucket == "Expired" ? "منتهية الصلاحية" : "بيانات التشغيلة/الصلاحية غير مثبتة للبيع",
                supplier?.SupplierId is { } sid && supplierCodes.TryGetValue(sid, out var code) ? code : null,
                supplier?.SupplierNameAr,
                includeCost && cost is { KnownCount: > 0 } ? Fmt(cost.KnownValue) : null,
                !includeCost ? null : cost is { KnownCount: > 0, UnknownCount: 0 } ? "Known"
                    : cost is { KnownCount: > 0 } ? "Partial" : "Unknown",
                !includeCost ? null : cost is { KnownCount: > 0, UnknownCount: 0 } ? "تكلفة معروفة"
                    : cost is { KnownCount: > 0 } ? "تكلفة جزئية" : "تكلفة غير محسومة");
        }).OrderBy(x => x.ExpiryDate.HasValue ? 0 : 1).ThenBy(x => x.ExpiryDate)
          .ThenBy(x => x.StoreNameAr, StringComparer.Ordinal).ThenBy(x => x.StockIdentityId).ToArray();

        var physical = positions
            .Select(x => (x.Unit.Id, x.Unit.NameAr,
                Qty: ExactQty(x.Balance.ExactQuantityNumerator, x.Balance.ExactQuantityDenominator, x.Balance.Quantity)))
            .Where(x => x.Qty.HasValue)
            .Select(x => (x.Id, x.NameAr, x.Qty!.Value)).ToArray();
        var sellableQty = positions
            .Where(x => IsSellable(x.Balance.Status, x.Store.Lifecycle, x.Identity.ExpiryDate,
                x.Identity.BatchIdentityStatus, x.Identity.Provenance))
            .Select(x => (x.Unit.Id, x.Unit.NameAr,
                Qty: ExactQty(x.Balance.ExactQuantityNumerator, x.Balance.ExactQuantityDenominator, x.Balance.Quantity)))
            .Where(x => x.Qty.HasValue)
            .Select(x => (x.Id, x.NameAr, x.Qty!.Value)).ToArray();
        // Expiry-risk counts: expiry-report scope (Available, tracked or dated).
        var expiryScope = positions.Where(x =>
            x.Balance.Status == InventoryStockStatus.Available
            && (product.IsExpiryTracked || x.Identity.ExpiryDate != null)).ToArray();
        var knownPhysical = layerByIdentity.Values.Where(x => x.KnownCount > 0).Sum(x => x.KnownValue);
        var sellableIdentityIds = positions
            .Where(x => IsSellable(x.Balance.Status, x.Store.Lifecycle, x.Identity.ExpiryDate,
                x.Identity.BatchIdentityStatus, x.Identity.Provenance))
            .Select(x => x.Identity.Id).ToHashSet();
        var knownSellable = layerByIdentity
            .Where(x => sellableIdentityIds.Contains(x.Key) && x.Value.KnownCount > 0)
            .Sum(x => x.Value.KnownValue);
        var anyKnownCost = layerByIdentity.Values.Any(x => x.KnownCount > 0);
        var stockTotals = new Product360StockTotalsDto(
            UnitQuantities(physical), UnitQuantities(sellableQty),
            positions.Count, sellableIdentityIds.Count,
            positions.Count(x => ExactQty(x.Balance.ExactQuantityNumerator,
                x.Balance.ExactQuantityDenominator, x.Balance.Quantity) is null),
            expiryScope.Count(x => Bucket(x.Identity.ExpiryDate) == "Expired"),
            expiryScope.Count(x => Bucket(x.Identity.ExpiryDate) == "NearExpiry"),
            expiryScope.Count(x => x.Identity.ExpiryDate == null),
            expiryScope.Count(x => Bucket(x.Identity.ExpiryDate) == "Valid"),
            includeCost && anyKnownCost ? Fmt(knownPhysical) : null,
            includeCost && anyKnownCost ? Fmt(knownSellable) : null,
            includeCost ? positions.Count(x => layerByIdentity.TryGetValue(x.Identity.Id, out var c)
                && c.KnownCount > 0 && c.UnknownCount == 0) : null,
            includeCost ? positions.Count(x => layerByIdentity.TryGetValue(x.Identity.Id, out var c)
                && c.KnownCount > 0 && c.UnknownCount > 0) : null,
            includeCost ? positions.Count(x => !layerByIdentity.TryGetValue(x.Identity.Id, out var c)
                || c.KnownCount == 0) : null);

        // Sales: posted invoices in the Africa/Cairo period (§8/§9 basis).
        var saleLines = await (from line in db.SaleLines.AsNoTracking()
                               join doc in db.SaleDocuments.AsNoTracking()
                                   on line.SaleDocumentId equals doc.Id
                               where line.CatalogProductId == product.Id
                                   && doc.Status == SaleDocumentStatus.Posted
                                   && doc.PostedAtUtc >= fromUtc && doc.PostedAtUtc < untilUtc
                                   && (request.StoreId == null || doc.StoreLocationId == request.StoreId)
                               select new { Line = line, Doc = doc }).ToListAsync(ct);
        var saleLineIds = saleLines.Select(x => x.Line.Id).ToArray();
        // Returns: return-event period, commercial value from the original
        // line net allocation (§9); unlinked lines stay unknown.
        var returnLines = await (from line in db.SaleReturnLines.AsNoTracking()
                                 join doc in db.SaleReturns.AsNoTracking()
                                     on line.SaleReturnId equals doc.Id
                                 where doc.Status == SaleReturnStatus.Posted
                                     && doc.CreatedAtUtc >= fromUtc && doc.CreatedAtUtc < untilUtc
                                     && (line.CatalogProductId == product.Id
                                         || (line.OriginalSaleLineId != null
                                             && db.SaleLines.Any(s => s.Id == line.OriginalSaleLineId
                                                 && s.CatalogProductId == product.Id)))
                                     && (request.StoreId == null || doc.StoreLocationId == request.StoreId)
                                 select new { Line = line, Doc = doc }).ToListAsync(ct);
        var originalIds = returnLines.Where(x => x.Line.OriginalSaleLineId.HasValue)
            .Select(x => x.Line.OriginalSaleLineId!.Value).Distinct().ToArray();
        var originals = await db.SaleLines.AsNoTracking()
            .Where(x => originalIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        // Cumulative allocation per original line, oldest return first (§9).
        var priorReturned = new Dictionary<Guid, ExactRational>();
        if (originalIds.Length > 0)
        {
            var prior = await (from line in db.SaleReturnLines.AsNoTracking()
                               join doc in db.SaleReturns.AsNoTracking()
                                   on line.SaleReturnId equals doc.Id
                               where doc.Status == SaleReturnStatus.Posted
                                   && line.OriginalSaleLineId != null
                                   && originalIds.Contains(line.OriginalSaleLineId.Value)
                                   && doc.CreatedAtUtc < fromUtc
                               select line).ToListAsync(ct);
            foreach (var line in prior)
            {
                var qty = ExactQty(line.ExactQuantityNumerator, line.ExactQuantityDenominator, null)
                    ?? ExactRational.Zero;
                priorReturned[line.OriginalSaleLineId!.Value] =
                    (priorReturned.TryGetValue(line.OriginalSaleLineId.Value, out var priorQty) ? priorQty : ExactRational.Zero).Add(qty);
            }
        }
        var returnCommercial = new Dictionary<Guid, decimal?>();
        var runningReturned = new Dictionary<Guid, ExactRational>(priorReturned);
        foreach (var row in returnLines.OrderBy(x => x.Doc.CreatedAtUtc).ThenBy(x => x.Line.Id))
        {
            if (row.Line.OriginalSaleLineId is not { } originalId
                || !originals.TryGetValue(originalId, out var original))
            {
                returnCommercial[row.Line.Id] = null;
                continue;
            }
            var originalQty = ExactQty(original.ExactQuantityNumerator,
                original.ExactQuantityDenominator, null);
            var returnedQty = ExactQty(row.Line.ExactQuantityNumerator,
                row.Line.ExactQuantityDenominator, null);
            if (originalQty is null || returnedQty is null || originalQty.Value.IsZero)
            {
                returnCommercial[row.Line.Id] = null;
                continue;
            }
            var before = runningReturned.TryGetValue(originalId, out var runningQty) ? runningQty : ExactRational.Zero;
            var after = before.Add(returnedQty.Value);
            runningReturned[originalId] = after;
            decimal Alloc(ExactRational qty) =>
                ProductPricingCalculator.RoundToPiaster(
                    ExactRational.FromDecimal(original.LineTotal)
                        .Multiply(qty).Divide(originalQty.Value));
            returnCommercial[row.Line.Id] = Alloc(after) - Alloc(before);
        }
        // Cost reversal: verified SaleReturnRestore cost movements (§9).
        var returnMovementIds = returnLines.Where(x => x.Line.InventoryMovementId.HasValue)
            .Select(x => x.Line.InventoryMovementId!.Value).ToArray();
        var costMovements = includeCost && returnMovementIds.Length > 0
            ? await db.InventoryCostMovements.AsNoTracking()
                .Where(x => x.StockMovementId != null && returnMovementIds.Contains(x.StockMovementId.Value)).ToListAsync(ct)
            : [];
        var reversalByMovement = costMovements
            .GroupBy(x => x.StockMovementId!.Value)
            .ToDictionary(g => g.Key, g => g
                .Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                .Sum(x => Math.Abs(x.Amount ?? 0m)));

        var salesUnitIds = saleLines.Select(x => x.Line.UnitDefinitionId)
            .Concat(returnLines.Select(x => x.Line.UnitDefinitionId
                ?? (x.Line.OriginalSaleLineId is { } oid && originals.TryGetValue(oid, out var o)
                    ? o.UnitDefinitionId : Guid.Empty)))
            .Where(x => x != Guid.Empty).Distinct().ToArray();
        var salesUnitNames = await db.UnitDefinitions.AsNoTracking()
            .Where(x => salesUnitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        string SalesUnitName(Guid id) =>
            salesUnitNames.TryGetValue(id, out var name) ? name
            : saleLines.FirstOrDefault(x => x.Line.UnitDefinitionId == id)?.Line.UnitNameArSnapshot
              ?? "وحدة غير معروفة";

        Product360SalesUnitDto SalesUnit(Guid unitId)
        {
            var lines = saleLines.Where(x => x.Line.UnitDefinitionId == unitId).ToArray();
            var returns = returnLines.Where(x =>
                (x.Line.UnitDefinitionId ?? (x.Line.OriginalSaleLineId is { } oid
                    && originals.TryGetValue(oid, out var o) ? o.UnitDefinitionId : Guid.Empty)) == unitId)
                .ToArray();
            var qty = lines.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(
                ExactQty(x.Line.ExactQuantityNumerator, x.Line.ExactQuantityDenominator, null)
                ?? ExactRational.Zero));
            var returnQty = returns.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(
                ExactQty(x.Line.ExactQuantityNumerator, x.Line.ExactQuantityDenominator, null)
                ?? ExactRational.Zero));
            var net = lines.Sum(x => x.Line.LineTotal);
            var knownCostLines = lines.Where(x =>
                x.Line.CostStatus is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero
                && x.Line.CostAmount.HasValue).ToArray();
            var knownCost = knownCostLines.Sum(x => x.Line.CostAmount!.Value);
            var knownNet = knownCostLines.Sum(x => x.Line.LineTotal);
            var returnKnown = returns.Sum(x => returnCommercial.GetValueOrDefault(x.Line.Id) ?? 0m);
            var reversalKnown = returns
                .Where(x => x.Line.InventoryMovementId.HasValue
                    && reversalByMovement.ContainsKey(x.Line.InventoryMovementId.Value))
                .Sum(x => reversalByMovement[x.Line.InventoryMovementId!.Value]);
            var reversalUnknown = returns.Count(x => x.Line.Disposition != ReturnDisposition.Rejected
                && !(x.Line.InventoryMovementId.HasValue
                    && reversalByMovement.ContainsKey(x.Line.InventoryMovementId.Value)));
            return new(unitId, SalesUnitName(unitId), QtyText(qty), lines.Length,
                lines.Select(x => x.Doc.Id).Distinct().Count(),
                Fmt(lines.Sum(x => x.Line.GrossAmount)),
                Fmt(lines.Sum(x => x.Line.GrossAmount - x.Line.LineTotal)),
                Fmt(net),
                includeCost && knownCostLines.Length > 0 ? Fmt(knownCost) : null,
                includeCost ? knownCostLines.Length : null,
                includeCost ? lines.Length - knownCostLines.Length : null,
                includeCost && knownCostLines.Length > 0 ? Fmt(knownNet - knownCost) : null,
                includeCost && net != 0 ? Fmt(knownNet / net * 100m) : null,
                QtyText(returnQty), returns.Length, Fmt(returnKnown),
                returns.Count(x => returnCommercial.GetValueOrDefault(x.Line.Id) is null),
                includeCost && returns.Length > reversalUnknown ? Fmt(reversalKnown) : null,
                includeCost ? reversalUnknown : null,
                Fmt(net - returnKnown));
        }
        var salesByUnit = salesUnitIds.Select(SalesUnit)
            .OrderByDescending(x => decimal.Parse(x.NetText, CultureInfo.InvariantCulture))
            .ThenBy(x => x.UnitNameAr, StringComparer.Ordinal).ToArray();
        var allKnownCostLines = saleLines.Where(x =>
            x.Line.CostStatus is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero
            && x.Line.CostAmount.HasValue).ToArray();
        var salesNet = saleLines.Sum(x => x.Line.LineTotal);
        var salesTotals = new Product360SalesTotalsDto(
            saleLines.Count, saleLines.Select(x => x.Doc.Id).Distinct().Count(),
            Fmt(saleLines.Sum(x => x.Line.GrossAmount)),
            Fmt(saleLines.Sum(x => x.Line.GrossAmount - x.Line.LineTotal)),
            Fmt(salesNet),
            includeCost && allKnownCostLines.Length > 0
                ? Fmt(allKnownCostLines.Sum(x => x.Line.CostAmount!.Value)) : null,
            includeCost ? allKnownCostLines.Length : null,
            includeCost ? saleLines.Count - allKnownCostLines.Length : null,
            includeCost && allKnownCostLines.Length > 0
                ? Fmt(allKnownCostLines.Sum(x => x.Line.LineTotal)
                    - allKnownCostLines.Sum(x => x.Line.CostAmount!.Value)) : null,
            includeCost && salesNet != 0
                ? Fmt(allKnownCostLines.Sum(x => x.Line.LineTotal) / salesNet * 100m) : null,
            returnLines.Count,
            Fmt(returnLines.Sum(x => returnCommercial.GetValueOrDefault(x.Line.Id) ?? 0m)),
            returnLines.Count(x => returnCommercial.GetValueOrDefault(x.Line.Id) is null),
            Fmt(salesNet - returnLines.Sum(x => returnCommercial.GetValueOrDefault(x.Line.Id) ?? 0m)),
            saleLines.Count == 0 ? null : saleLines.Max(x => x.Doc.PostedAtUtc));

        // Purchases + supplier terms history: the R11 reports themselves.
        PurchasesAnalysisResponse? purchases = null;
        PriceComparisonResponse? termsHistory = null;
        if (permissions.Contains("purchases.view"))
        {
            purchases = await PurchasesAnalysisAsync(new PurchasesAnalysisRequest(
                from, to, null, product.Id, null, request.StoreId, null, null, "item",
                null, "value", "desc", 1, 25), permissions, ct);
            termsHistory = await PriceComparisonAsync(new PriceComparisonRequest(
                from, to, null, product.Id, null, null, "invoiceDate", "desc", 1, 25),
                permissions, ct);
        }
        var associations = includeSupplier
            ? await (from assoc in db.SupplierProductAssociations.AsNoTracking()
                     join supplier in db.Suppliers.AsNoTracking()
                         on assoc.SupplierId equals supplier.Id
                     where assoc.CatalogProductId == product.Id
                     orderby assoc.LastTermsAtUtc descending
                     select new { Assoc = assoc, Supplier = supplier }).ToListAsync(ct)
            : [];
        var supplierLastTerms = associations.Select(row => new Product360SupplierTermsDto(
            row.Supplier.Id, row.Supplier.NameAr,
            !string.IsNullOrWhiteSpace(row.Supplier.LegacyOriginalCodeRaw)
                ? row.Supplier.LegacyOriginalCodeRaw.Trim()
                : row.Supplier.Code.StartsWith("LEG-", StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(row.Supplier.LegacySourceId)
                    ? row.Supplier.LegacySourceId.Trim() : row.Supplier.Code,
            row.Assoc.SupplierProductCode,
            includeCost && row.Assoc.LastPublicPrice.HasValue ? Fmt(row.Assoc.LastPublicPrice.Value) : null,
            includeCost && row.Assoc.LastDiscountPercent.HasValue ? Fmt(row.Assoc.LastDiscountPercent.Value) : null,
            includeCost && row.Assoc.LastBuyPrice.HasValue ? Fmt(row.Assoc.LastBuyPrice.Value) : null,
            row.Assoc.LastTermsAtUtc, row.Assoc.IsActive)).ToArray();

        var shortages = await db.InventoryShortages.AsNoTracking()
            .Where(x => x.ProductId == product.Id
                && (x.Status == InventoryShortageStatus.Pending
                    || x.Status == InventoryShortageStatus.PartiallyFulfilled)
                && (request.StoreId == null || x.StoreId == request.StoreId))
            .OrderByDescending(x => x.CreatedAtUtc).Take(25).ToListAsync(ct);
        var shortageStoreIds = shortages.Select(s => s.StoreId).Distinct().ToArray();
        var shortageStores = await db.StoreLocations.AsNoTracking()
            .Where(x => shortageStoreIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var shortageUnitIds = shortages.Select(s => s.UnitDefinitionId).Distinct().ToArray();
        var shortageUnits = await db.UnitDefinitions.AsNoTracking()
            .Where(x => shortageUnitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var shortageSupplierIds = shortages.Where(s => s.PreferredSupplierId.HasValue)
            .Select(s => s.PreferredSupplierId!.Value).Distinct().ToArray();
        var shortageSuppliers = includeSupplier
            ? await db.Suppliers.AsNoTracking()
                .Where(x => shortageSupplierIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct)
            : [];
        var shortageRows = shortages.Select(row => new Product360ShortageDto(
            row.Id, row.StoreId,
            shortageStores.TryGetValue(row.StoreId, out var storeName) ? storeName : "مخزن غير معروف",
            row.UnitDefinitionId,
            shortageUnits.TryGetValue(row.UnitDefinitionId, out var unitName) ? unitName : "وحدة غير معروفة",
            QtyText(ExactQty(row.RequestedNumerator, row.RequestedDenominator, null)) ?? "غير محسومة",
            row.Status.ToString(),
            row.Status == InventoryShortageStatus.Pending ? "ناقص لسه" : "اتنفذ جزئيًا",
            row.Source.ToString(), row.CreatedAtUtc,
            row.PreferredSupplierId is { } sid
                && shortageSuppliers.TryGetValue(sid, out var supplierName) ? supplierName : null))
            .ToArray();

        var orderLines = await (from line in db.PurchaseOrderLines.AsNoTracking()
                                join order in db.PurchaseOrders.AsNoTracking()
                                    on line.PurchaseOrderId equals order.Id
                                where line.CatalogProductId == product.Id
                                    && (order.Status == PurchaseOrderStatus.Open
                                        || order.Status == PurchaseOrderStatus.PartiallyReceived)
                                    && (request.StoreId == null || order.StoreLocationId == request.StoreId)
                                select new { Line = line, Order = order }).ToListAsync(ct);
        var orderLineIds = orderLines.Select(x => x.Line.Id).ToArray();
        var allocations = orderLineIds.Length == 0 ? []
            : await db.PurchaseOrderAllocations.AsNoTracking()
                .Where(x => orderLineIds.Contains(x.PurchaseOrderLineId)).ToListAsync(ct);
        var orderUnitIds = orderLines.Select(o => o.Line.UnitDefinitionId).Distinct().ToArray();
        var orderUnits = await db.UnitDefinitions.AsNoTracking()
            .Where(x => orderUnitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var onOrder = orderLines.GroupBy(x => x.Line.UnitDefinitionId).Select(group =>
        {
            var ordered = group.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(
                ExactQty(x.Line.OrderedNumerator, x.Line.OrderedDenominator, null) ?? ExactRational.Zero));
            var lineIds = group.Select(x => x.Line.Id).ToHashSet();
            var received = allocations.Where(a => lineIds.Contains(a.PurchaseOrderLineId)
                    && a.Status == PurchaseOrderAllocationStatus.Posted)
                .Aggregate(ExactRational.Zero, (sum, a) => sum.Add(
                    ExactQty(a.QuantityNumerator, a.QuantityDenominator, null) ?? ExactRational.Zero));
            var reserved = allocations.Where(a => lineIds.Contains(a.PurchaseOrderLineId)
                    && a.Status == PurchaseOrderAllocationStatus.Reserved)
                .Aggregate(ExactRational.Zero, (sum, a) => sum.Add(
                    ExactQty(a.QuantityNumerator, a.QuantityDenominator, null) ?? ExactRational.Zero));
            var remaining = ordered.Subtract(received).Subtract(reserved);
            if (remaining.IsNegative) remaining = ExactRational.Zero;
            return new Product360OnOrderDto(group.Key,
                orderUnits.TryGetValue(group.Key, out var name) ? name : "وحدة غير معروفة",
                QtyText(ordered), QtyText(received), QtyText(remaining),
                group.Select(x => x.Order.Id).Distinct().Count());
        }).OrderBy(x => x.UnitNameAr, StringComparer.Ordinal).ToArray();

        var movements = await db.StockMovements.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id
                && x.State == StockMovementState.Posted
                && x.EffectiveAtUtc >= fromUtc && x.EffectiveAtUtc < untilUtc
                && (request.StoreId == null || x.StoreLocationId == request.StoreId))
            .ToListAsync(ct);
        var movementUnitIds = movements.Select(m => m.UnitDefinitionId).Distinct().ToArray();
        var movementUnits = await db.UnitDefinitions.AsNoTracking()
            .Where(x => movementUnitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var movementsSummary = movements
            .GroupBy(x => (x.MovementType, x.UnitDefinitionId))
            .Select(group => new Product360MovementSummaryDto(
                group.Key.MovementType.ToString(),
                MovementTypeLabelAr(group.Key.MovementType.ToString()),
                group.Key.UnitDefinitionId,
                movementUnits.TryGetValue(group.Key.UnitDefinitionId, out var name)
                    ? name : "وحدة غير معروفة",
                group.Count(),
                QtyText(group.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(
                    ExactQty(x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.Quantity)
                    ?? ExactRational.Zero))),
                group.Max(x => (DateTimeOffset?)x.EffectiveAtUtc)))
            .OrderByDescending(x => x.LastAtUtc).ToArray();

        var stocktakes = await db.StockCountItems.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id
                && x.CountedAtUtc >= fromUtc && x.CountedAtUtc < untilUtc)
            .OrderByDescending(x => x.CountedAtUtc).ThenByDescending(x => x.Id)
            .Take(25).ToListAsync(ct);
        var countNames = await UserNamesAsync(
            stocktakes.Select(x => (Guid?)x.CountedByUserId), includeEmployee, ct);
        var stocktakeRows = stocktakes.Select(row =>
        {
            var before = ExactQty(row.BeforeExactNumerator, row.BeforeExactDenominator, null)
                ?? ExactRational.Zero;
            var after = ExactQty(row.AfterExactNumerator, row.AfterExactDenominator, null)
                ?? ExactRational.Zero;
            return new Product360StocktakeDto(row.Id, row.StockCountSessionId, row.CountedAtUtc,
                row.Status.ToString(), QtyText(before), QtyText(after),
                QtyText(after.Subtract(before)),
                includeEmployee ? row.CountedByUserId : null,
                UserName(countNames, row.CountedByUserId, includeEmployee),
                $"/inventory/counts/{row.StockCountSessionId}");
        }).ToArray();

        var ingredients = await db.ProductActiveIngredients.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id).ToListAsync(ct);
        var documented = product.AlternativeDataStatus == AlternativeDataStatus.Documented
            && !string.IsNullOrWhiteSpace(product.DosageFormCode) && ingredients.Count > 0;
        var alternatives = new List<Product360AlternativeDto>();
        if (documented)
        {
            var keys = ingredients.Select(x => x.MatchKey).Distinct().ToArray();
            var matches = await (from ingredient in db.ProductActiveIngredients.AsNoTracking()
                                 join other in db.CatalogProducts.AsNoTracking()
                                     on ingredient.CatalogProductId equals other.Id
                                 where keys.Contains(ingredient.MatchKey)
                                     && other.Id != product.Id
                                     && other.AlternativeDataStatus == AlternativeDataStatus.Documented
                                     && other.DosageFormCode == product.DosageFormCode
                                     && other.Lifecycle == ProductLifecycle.Active
                                 select new { Ingredient = ingredient, Other = other }).ToListAsync(ct);
            alternatives = matches.GroupBy(x => x.Other.Id)
                .Where(g => keys.All(key => g.Any(x => x.Ingredient.MatchKey == key)))
                .Select(g => new Product360AlternativeDto(g.Key, g.First().Other.NameAr,
                    g.First().Other.NameEn,
                    string.Join(" + ", g.Select(x =>
                        $"{x.Ingredient.IngredientName} {x.Ingredient.StrengthText}").Distinct()),
                    AlternativeMatching.DosageForms.TryGetValue(
                        product.DosageFormCode!, out var form) ? form : product.DosageFormCode,
                    $"/reports/product-360?productId={g.Key}"))
                .OrderBy(x => x.NameAr, StringComparer.Ordinal).Take(25).ToList();
        }

        var recentPriceChanges = (await PriceChangesAsync(new PriceChangesRequest(
            null, null, product.Id, null, null, null, null, "effective", "desc", 1, 10),
            permissions, ct, ignorePeriod: true)).Items;
        var labels = await db.ProductLabelPrintQueueItems.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Take(25).ToListAsync(ct);
        var labelCounts = await db.ProductLabelPrintQueueItems.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id)
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var labelUnitIds = labels.Select(l => l.UnitDefinitionId).Distinct().ToArray();
        var labelUnits = await db.UnitDefinitions.AsNoTracking()
            .Where(x => labelUnitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var labelRows = labels.Select(row => new Product360LabelDto(
            row.Id, row.UnitDefinitionId,
            labelUnits.TryGetValue(row.UnitDefinitionId, out var name) ? name : "وحدة غير معروفة",
            row.PriceTextSnapshot, row.BarcodeValueSnapshot, row.ItemCodeSnapshot,
            includeSupplier ? row.SupplierCodeSnapshot : null,
            row.Quantity, row.Status.ToString(), LabelStatusLabelAr(row.Status.ToString()),
            PriceSourceLabelAr(row.Source), row.CreatedAtUtc, row.PrintedAtUtc, row.CancelledAtUtc))
            .ToArray();

        var auditRows = await db.SecurityAuditLogs.AsNoTracking()
            .Where(x => x.ResourceType == "catalog_product" && x.ResourceId == product.Id.ToString())
            .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
            .Take(25).ToListAsync(ct);
        var auditNames = await UserNamesAsync(auditRows.Select(x => x.ActorUserId),
            includeEmployee, ct);
        var audit = auditRows.Select(row => new Product360AuditDto(
            row.Id, row.EventType, row.Action, row.Result, row.Reason,
            includeEmployee ? row.ActorUserId : null,
            UserName(auditNames, row.ActorUserId, includeEmployee), row.OccurredAtUtc)).ToArray();

        var documents = new List<Product360DocumentDto>();
        documents.AddRange(saleLines.GroupBy(x => x.Doc).Select(g => new Product360DocumentDto(
            "sale", "فاتورة بيع", g.Key.Id, g.Key.DocumentNumber.ToString(CultureInfo.InvariantCulture),
            g.Key.PostedAtUtc ?? g.Key.CreatedAtUtc,
            string.Join(" · ", g.Select(x => $"{QtyText(ExactQty(x.Line.ExactQuantityNumerator, x.Line.ExactQuantityDenominator, null))} {x.Line.UnitNameArSnapshot}")),
            Fmt(g.Sum(x => x.Line.LineTotal)), $"/sales/{g.Key.Id}")));
        documents.AddRange(returnLines.GroupBy(x => x.Doc).Select(g => new Product360DocumentDto(
            "sale-return", "مرتجع بيع", g.Key.Id,
            g.Key.DocumentNumber.ToString(CultureInfo.InvariantCulture), g.Key.CreatedAtUtc,
            g.Key.Reason,
            Fmt(g.Sum(x => returnCommercial.GetValueOrDefault(x.Line.Id) ?? 0m)),
            "/reports/sales-returns")));
        var purchaseDocs = await (from line in db.PurchaseLines.AsNoTracking()
                                  join doc in db.PurchaseDocuments.AsNoTracking()
                                      on line.PurchaseDocumentId equals doc.Id
                                  where line.CatalogProductId == product.Id
                                      && doc.Status == PurchaseDocumentStatus.Posted
                                      && doc.InvoiceDate >= @from && doc.InvoiceDate <= to
                                      && (request.StoreId == null || doc.StoreLocationId == request.StoreId)
                                  select new { Line = line, Doc = doc }).ToListAsync(ct);
        documents.AddRange(purchaseDocs.GroupBy(x => x.Doc).Select(g => new Product360DocumentDto(
            "purchase", "فاتورة شراء", g.Key.Id, g.Key.InvoiceNumber,
            g.Key.PostedAtUtc ?? g.Key.CreatedAtUtc,
            includeSupplier ? null : "المورد محجوب بالصلاحية",
            includeCost ? Fmt(g.Sum(x => x.Line.LineTotal)) : null,
            $"/purchases/{g.Key.Id}")));
        var recentDocuments = documents.OrderByDescending(x => x.OccurredAtUtc)
            .ThenByDescending(x => x.DocumentId).Take(25).ToArray();

        return new(from, to, pharmacyCalendar.TimeZoneId, businessDate, 180,
            product.Id, product.NameAr, product.NameEn, product.Lifecycle.ToString(),
            LifecycleLabelAr(product.Lifecycle.ToString()), product.IsExpiryTracked,
            itemCode, itemCodeAmbiguous,
            identifiers.Select(x => new Product360IdentifierDto(x.Kind,
                IdentifierKindLabelAr(x.Kind), x.RawValue, x.ReviewState, x.Provenance)).ToArray(),
            product.LegacySourceId, product.CreatedAtUtc, product.UpdatedAtUtc,
            packaging?.VersionNumber,
            packaging is null ? "لا توجد عبوة معتمدة" : "عبوة معتمدة",
            levels.Select(x => new Product360PackagingLevelDto(x.UnitDefinitionId,
                UnitName(x.UnitDefinitionId),
                unitNames.TryGetValue(x.UnitDefinitionId, out var u) ? u.NameEn : null,
                x.LevelOrder, Fmt(x.UnitsPerReferenceUnit), x.Sellable, x.Purchasable)).ToArray(),
            currentPrices, stockRows, stockTotals, salesByUnit, salesTotals,
            purchases, termsHistory, supplierLastTerms, shortageRows, onOrder,
            movementsSummary, stocktakeRows,
            product.AlternativeDataStatus.ToString(),
            documented ? "موثقة (مادة فعالة وتركيز وشكل)" : "غير موثقة — لا تُعرض بدائل",
            ingredients.Select(x => $"{x.IngredientName} {x.StrengthText}").ToArray(),
            alternatives, recentPriceChanges, labelRows,
            labelCounts.FirstOrDefault(x => x.Status == ProductLabelQueueStatus.Pending)?.Count ?? 0,
            labelCounts.FirstOrDefault(x => x.Status == ProductLabelQueueStatus.Printed)?.Count ?? 0,
            labelCounts.FirstOrDefault(x => x.Status == ProductLabelQueueStatus.Cancelled)?.Count ?? 0,
            audit, recentDocuments, includeCost, includeSupplier, includeEmployee, clock.UtcNow);
    }

    // ---------- Catalog quality ----------

    private static readonly (string Issue, string LabelAr, string Severity)[] QualityIssues =
    [
        ("missing-barcode", "بدون باركود قابل للمسح", "critical"),
        ("ambiguous-barcode", "باركود ملتبس / مكرر", "critical"),
        ("missing-item-code", "بدون كود صنف", "warning"),
        ("ambiguous-item-code", "كود صنف ملتبس", "warning"),
        ("missing-name-ar", "بدون اسم عربي", "critical"),
        ("missing-name-en", "بدون اسم إنجليزي", "info"),
        ("missing-price", "بدون سعر جمهور ساري", "critical"),
        ("packaging-not-approved", "عبوة غير معتمدة", "critical"),
        ("expiry-policy-conflict", "تعارض سياسة الصلاحية", "warning"),
        ("alternatives-undocumented", "بدائل غير موثقة", "info"),
        ("retired-with-stock", "موقوف ولسه عنده رصيد", "warning"),
        ("duplicate-candidate", "مرشح تكرار", "warning"),
    ];

    private static string SeverityLabelAr(string severity) => severity switch
    {
        "critical" => "حرج — يوقف الشغل",
        "warning" => "يحتاج مراجعة",
        _ => "تحسين",
    };

    private static string NormalizeNameKey(string? value) =>
        string.Join(' ', (value ?? "").Trim().ToLowerInvariant()
            .Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries));

    public async Task<CatalogQualityResponse> CatalogQualityAsync(
        CatalogQualityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        if (request.Page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var products = await db.CatalogProducts.AsNoTracking().ToListAsync(ct);
        var identifiers = await db.ProductIdentifiers.AsNoTracking().ToListAsync(ct);
        var identifiersByProduct = identifiers.GroupBy(x => x.CatalogProductId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var barcodeOwners = identifiers
            .Where(x => x.Kind == "PrintBarcode" && x.ReviewState != "REJECTED")
            .GroupBy(x => x.NormalizedValue.Trim().ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.Select(x => x.CatalogProductId).Distinct().ToArray());
        var activePrices = await db.ProductSalePrices.AsNoTracking()
            .Where(x => x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .Select(x => x.CatalogProductId).Distinct().ToListAsync(ct);
        var pricedProducts = activePrices.ToHashSet();
        var approvedPackaging = (await db.ProductPackagingDefinitions.AsNoTracking()
            .Where(x => x.Status == PackagingDefinitionStatus.Approved)
            .Select(x => x.CatalogProductId).Distinct().ToListAsync(ct)).ToHashSet();
        var stockByProduct = (await (from balance in db.StockBalances.AsNoTracking()
                                     join identity in db.StockIdentities.AsNoTracking()
                                         on balance.StockIdentityId equals identity.Id
                                     where balance.Status == InventoryStockStatus.Available
                                         && balance.Quantity != null && balance.Quantity != 0
                                     select identity.CatalogProductId).Distinct().ToListAsync(ct))
            .ToHashSet();
        var expiryConflict = (await (from identity in db.StockIdentities.AsNoTracking()
                                     join product in db.CatalogProducts.AsNoTracking()
                                         on identity.CatalogProductId equals product.Id
                                     where (!product.IsExpiryTracked && identity.ExpiryDate != null)
                                         || (product.IsExpiryTracked
                                             && identity.BatchIdentityStatus == BatchIdentityStatus.Absent
                                             && identity.ExpiryDate != null)
                                     select identity.CatalogProductId).Distinct().ToListAsync(ct))
            .ToHashSet();
        var nameGroups = products
            .GroupBy(x => NormalizeNameKey(x.NameAr))
            .Where(g => g.Key.Length > 0 && g.Count() > 1)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToArray());

        var rows = new List<CatalogQualityRowDto>();
        void Add(CatalogProduct product, string issue, string detail,
            string actionLabel, string actionPath, string? itemCode, string? barcode)
        {
            var meta = QualityIssues.First(x => x.Issue == issue);
            rows.Add(new(product.Id, product.NameAr, product.NameEn,
                product.Lifecycle.ToString(), LifecycleLabelAr(product.Lifecycle.ToString()),
                itemCode, barcode, issue, meta.LabelAr, meta.Severity,
                SeverityLabelAr(meta.Severity), detail, actionLabel, actionPath,
                product.UpdatedAtUtc));
        }
        foreach (var product in products)
        {
            var ids = identifiersByProduct.GetValueOrDefault(product.Id) ?? [];
            var (itemCode, itemAmbiguous) = ResolveItemCode(ids, product.LegacySourceId);
            var barcodes = ids.Where(x => x.Kind == "PrintBarcode"
                    && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
                .Select(x => x.RawValue.Trim()).Where(x => x.Length > 0)
                .Distinct(StringComparer.Ordinal).ToArray();
            var barcode = barcodes.Length == 1 ? barcodes[0] : null;
            var active = product.Lifecycle == ProductLifecycle.Active;
            if (active && barcodes.Length == 0)
                Add(product, "missing-barcode",
                    "الصنف النشط بدون باركود مسجل؛ المسح مش هيوصله. كود الصنف مش باركود.",
                    "إصلاح الباركود", $"/products/{product.Id}/edit", itemCode, barcode);
            var sharedBarcode = barcodes.Any(value =>
                barcodeOwners.TryGetValue(value.ToLowerInvariant(), out var owners)
                && owners.Length > 1);
            if (barcodes.Length > 1 || sharedBarcode
                || ids.Any(x => x.Kind == "PrintBarcode" && x.ReviewState == "COLLISION"))
                Add(product, "ambiguous-barcode",
                    barcodes.Length > 1
                        ? $"مسجل {barcodes.Length} باركود مختلف للصنف."
                        : "نفس الباركود مسجل على أكتر من صنف أو في حالة تصادم.",
                    "مراجعة الباركود", $"/products/{product.Id}/edit", itemCode, barcode);
            if (itemAmbiguous)
                Add(product, "ambiguous-item-code",
                    "أكتر من كود صنف مختلف؛ الليبل مش هيطبع كود لحد ما يتحسم.",
                    "حسم كود الصنف", $"/products/{product.Id}/edit", itemCode, barcode);
            else if (itemCode is null)
                Add(product, "missing-item-code",
                    "بدون كود صنف ولا رقم مصدر قديم؛ الليبل هيطلع من غير كود.",
                    "إضافة كود الصنف", $"/products/{product.Id}/edit", itemCode, barcode);
            if (string.IsNullOrWhiteSpace(product.NameAr))
                Add(product, "missing-name-ar", "الاسم العربي فاضي.",
                    "تعديل الاسم", $"/products/{product.Id}/edit", itemCode, barcode);
            if (active && string.IsNullOrWhiteSpace(product.NameEn))
                Add(product, "missing-name-en",
                    "الاسم الإنجليزي غير مسجل؛ الليبل الإنجليزي هيرجع للعربي.",
                    "إضافة الاسم الإنجليزي", $"/products/{product.Id}/edit", itemCode, barcode);
            if (active && !pricedProducts.Contains(product.Id))
                Add(product, "missing-price",
                    "صنف نشط بدون سعر جمهور ساري؛ البيع هيقف أو يحتاج سعر يدوي.",
                    "ضبط السعر", $"/products/{product.Id}", itemCode, barcode);
            if (active && !approvedPackaging.Contains(product.Id))
                Add(product, "packaging-not-approved",
                    "لا توجد عبوة معتمدة؛ الوحدات والتحويلات غير محسومة.",
                    "اعتماد العبوة", $"/products/{product.Id}/packaging", itemCode, barcode);
            if (expiryConflict.Contains(product.Id))
                Add(product, "expiry-policy-conflict",
                    product.IsExpiryTracked
                        ? "الصنف يتابع الصلاحية لكن في رصيد بتشغيلة «بدون» وتاريخ صلاحية معًا."
                        : "الصنف لا يتابع الصلاحية لكن في رصيد مسجل له تاريخ صلاحية.",
                    "مراجعة المخزون", "/reports/expiry", itemCode, barcode);
            if (active && product.AlternativeDataStatus != AlternativeDataStatus.Documented)
                Add(product, "alternatives-undocumented",
                    "المادة الفعالة/التركيز/الشكل غير موثقة؛ مش هيظهر كبديل في البيع.",
                    "توثيق البدائل", $"/products/{product.Id}", itemCode, barcode);
            if (product.Lifecycle == ProductLifecycle.Retired
                && stockByProduct.Contains(product.Id))
                Add(product, "retired-with-stock",
                    "الصنف موقوف ولسه عنده رصيد مثبت غير صفر.",
                    "مراجعة الرصيد", $"/reports/product-360?productId={product.Id}",
                    itemCode, barcode);
            if (nameGroups.TryGetValue(NormalizeNameKey(product.NameAr), out var twins)
                && twins.Length > 1)
                Add(product, "duplicate-candidate",
                    $"نفس الاسم العربي مسجل على {twins.Length} صنف؛ راجع التكرار قبل الدمج.",
                    "مراجعة التكرارات", "/duplicates", itemCode, barcode);
        }

        var search = NormalizeSearch(request.Search);
        var filtered = rows.AsEnumerable();
        if (search is not null)
            filtered = filtered.Where(x =>
                x.ProductNameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (x.ProductNameEn?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.ItemCode?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Barcode?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        if (!string.IsNullOrWhiteSpace(request.Issue) && request.Issue != "all")
        {
            if (QualityIssues.All(x => x.Issue != request.Issue))
                throw InvalidField("issue", "نوع المشكلة غير معروف.");
            filtered = filtered.Where(x => x.Issue == request.Issue);
        }
        if (!string.IsNullOrWhiteSpace(request.Severity) && request.Severity != "all")
        {
            if (request.Severity is not ("critical" or "warning" or "info"))
                throw InvalidField("severity", "درجة الخطورة غير معروفة.");
            filtered = filtered.Where(x => x.Severity == request.Severity);
        }
        if (!string.IsNullOrWhiteSpace(request.Lifecycle) && request.Lifecycle != "all")
        {
            if (!Enum.TryParse<ProductLifecycle>(request.Lifecycle, true, out _))
                throw InvalidField("lifecycle", "حالة الصنف غير معروفة.");
            filtered = filtered.Where(x => string.Equals(
                x.Lifecycle, request.Lifecycle, StringComparison.OrdinalIgnoreCase));
        }
        var filteredList = filtered.ToList();
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        int SeverityRank(string severity) => severity switch
        {
            "critical" => 0, "warning" => 1, _ => 2,
        };
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "product" => descending
                ? filteredList.OrderByDescending(x => x.ProductNameAr, StringComparer.Ordinal)
                : filteredList.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal),
            "updated" => descending
                ? filteredList.OrderByDescending(x => x.ProductUpdatedAtUtc)
                : filteredList.OrderBy(x => x.ProductUpdatedAtUtc),
            "issue" => descending
                ? filteredList.OrderByDescending(x => x.IssueLabelAr, StringComparer.Ordinal)
                : filteredList.OrderBy(x => x.IssueLabelAr, StringComparer.Ordinal),
            // Default management order: critical first, then newest updated.
            _ => filteredList.OrderBy(x => SeverityRank(x.Severity))
                .ThenByDescending(x => x.ProductUpdatedAtUtc),
        };
        var orderedList = ordered.ThenBy(x => x.ProductId).ThenBy(x => x.Issue, StringComparer.Ordinal)
            .ToList();
        var totals = new CatalogQualityTotalsDto(
            filteredList.Count,
            filteredList.Select(x => x.ProductId).Distinct().Count(),
            filteredList.Count(x => x.Severity == "critical"),
            filteredList.Count(x => x.Severity == "warning"),
            filteredList.Count(x => x.Severity == "info"),
            QualityIssues.Select(meta => new CatalogQualityIssueTotalDto(
                    meta.Issue, meta.LabelAr, meta.Severity, SeverityLabelAr(meta.Severity),
                    filteredList.Count(x => x.Issue == meta.Issue)))
                .Where(x => x.Count > 0).ToArray());
        var items = orderedList.Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize).ToArray();
        return new(pharmacyCalendar.TimeZoneId, businessDate, items,
            request.Page, request.PageSize, orderedList.Count, totals, clock.UtcNow);
    }

    // ---------- Price changes ----------

    public Task<PriceChangesResponse> PriceChangesAsync(
        PriceChangesRequest request, ISet<string> permissions, CancellationToken ct) =>
        PriceChangesAsync(request, permissions, ct, ignorePeriod: false);

    private async Task<PriceChangesResponse> PriceChangesAsync(
        PriceChangesRequest request, ISet<string> permissions, CancellationToken ct,
        bool ignorePeriod)
    {
        R9PageSize(request.PageSize);
        if (request.Page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        var (from, to) = ignorePeriod
            ? (DateOnly.MinValue, DateOnly.MaxValue) : R9Period(request.From, request.To);
        var fromUtc = ignorePeriod ? DateTimeOffset.MinValue
            : pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = ignorePeriod ? DateTimeOffset.MaxValue
            : pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var includeEmployee = CanEmployee(permissions);

        var query = db.ProductSalePrices.AsNoTracking().AsQueryable();
        if (request.ProductId.HasValue)
            query = query.Where(x => x.CatalogProductId == request.ProductId.Value);
        if (request.UnitId.HasValue)
            query = query.Where(x => x.UnitDefinitionId == request.UnitId.Value);
        if (!string.IsNullOrWhiteSpace(request.Kind) && request.Kind != "all")
        {
            if (!Enum.TryParse<SalePriceKind>(request.Kind, true, out var kind))
                throw InvalidField("kind", "نوع السعر غير معروف.");
            query = query.Where(x => x.PriceKind == kind);
        }
        var allPrices = await query.ToListAsync(ct);
        var productIds = allPrices.Select(x => x.CatalogProductId).Distinct().ToArray();
        var products = await db.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var search = NormalizeSearch(request.Search);
        if (search is not null)
        {
            var matching = products.Values.Where(p =>
                    p.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (p.NameEn?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(p => p.Id).ToHashSet();
            var identifierMatches = await db.ProductIdentifiers.AsNoTracking()
                .Where(x => EF.Functions.ILike(x.NormalizedValue,
                    $"%{search.Replace("%", "\\%").Replace("_", "\\_")}%", "\\"))
                .Select(x => x.CatalogProductId).Distinct().ToListAsync(ct);
            matching.UnionWith(identifierMatches);
            allPrices = allPrices.Where(x => matching.Contains(x.CatalogProductId)).ToList();
            productIds = allPrices.Select(x => x.CatalogProductId).Distinct().ToArray();
        }
        var identifiers = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId)).ToListAsync(ct);
        var identifiersByProduct = identifiers.GroupBy(x => x.CatalogProductId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var priceUnitIds = allPrices.Select(p => p.UnitDefinitionId).Distinct().ToArray();
        var unitNames = await db.UnitDefinitions.AsNoTracking()
            .Where(x => priceUnitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var priceIds = allPrices.Select(x => x.Id).ToArray();
        var labelItems = await db.ProductLabelPrintQueueItems.AsNoTracking()
            .Where(x => x.ProductSalePriceId != null && priceIds.Contains(x.ProductSalePriceId.Value))
            .ToListAsync(ct);
        var labelsByPrice = labelItems.GroupBy(x => x.ProductSalePriceId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var batchIds = labelItems.Where(x => x.Source == "BulkPrice"
                && Guid.TryParse(x.SourceReferenceId, out _))
            .Select(x => Guid.Parse(x.SourceReferenceId!)).Distinct().ToArray();
        var batches = batchIds.Length == 0
            ? new Dictionary<Guid, ProductPriceBulkBatch>()
            : await db.ProductPriceBulkBatches.AsNoTracking()
                .Where(x => batchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        // Approved packaging for derived/manual-fixed explanation.
        var packagingByProduct = (await db.ProductPackagingDefinitions.AsNoTracking()
                .Where(x => productIds.Contains(x.CatalogProductId)
                    && x.Status == PackagingDefinitionStatus.Approved)
                .ToListAsync(ct))
            .GroupBy(x => x.CatalogProductId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.VersionNumber).First());
        var packagingIds = packagingByProduct.Values.Select(x => x.Id).ToArray();
        var levelsByPackaging = (await db.ProductPackagingLevels.AsNoTracking()
                .Where(x => packagingIds.Contains(x.ProductPackagingDefinitionId)).ToListAsync(ct))
            .GroupBy(x => x.ProductPackagingDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.LevelOrder).ToList());
        var actorNames = await UserNamesAsync(
            allPrices.Select(x => x.CreatedByUserId), includeEmployee, ct);

        // Old price = previous price row for the same product+unit.
        var previousByPrice = new Dictionary<Guid, ProductSalePrice?>();
        foreach (var group in allPrices.GroupBy(x => (x.CatalogProductId, x.UnitDefinitionId)))
        {
            ProductSalePrice? previous = null;
            foreach (var price in group.OrderBy(x => x.EffectiveFromUtc)
                         .ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id))
            {
                previousByPrice[price.Id] = previous;
                previous = price;
            }
        }
        // Current base price per product for manual-fixed warnings. Queried
        // separately so unit/kind filters never hide the base price.
        var activePrices = await db.ProductSalePrices.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId)
                && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .ToListAsync(ct);
        var currentBase = new Dictionary<Guid, ProductSalePrice>();
        foreach (var (productId, packaging) in packagingByProduct)
        {
            var baseLevel = levelsByPackaging.GetValueOrDefault(packaging.Id)
                ?.OrderBy(x => x.LevelOrder).FirstOrDefault();
            if (baseLevel is null) continue;
            var basePrice = activePrices
                .Where(x => x.CatalogProductId == productId
                    && x.UnitDefinitionId == baseLevel.UnitDefinitionId)
                .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
            if (basePrice is not null) currentBase[productId] = basePrice;
        }

        var rows = allPrices
            .Where(x => x.EffectiveFromUtc >= fromUtc && x.EffectiveFromUtc < untilUtc)
            .Select(price =>
            {
                var product = products.GetValueOrDefault(price.CatalogProductId);
                var (itemCode, _) = product is null
                    ? (null, false)
                    : ResolveItemCode(
                        identifiersByProduct.GetValueOrDefault(product.Id) ?? [],
                        product.LegacySourceId);
                var previous = previousByPrice.GetValueOrDefault(price.Id);
                var labels = labelsByPrice.GetValueOrDefault(price.Id) ?? [];
                var bulkLabel = labels.FirstOrDefault(x => x.Source == "BulkPrice"
                    && Guid.TryParse(x.SourceReferenceId, out _));
                Guid? batchId = bulkLabel is not null
                    ? Guid.Parse(bulkLabel.SourceReferenceId!) : null;
                var source = bulkLabel is not null ? "BulkPrice"
                    : labels.FirstOrDefault()?.Source
                      ?? (price.PriceKind == SalePriceKind.Derived ? "DerivedFromBase" : "Unknown");
                string? exactText = null, examples = null, warning = null;
                if (packagingByProduct.TryGetValue(price.CatalogProductId, out var packaging)
                    && levelsByPackaging.TryGetValue(packaging.Id, out var levels))
                {
                    var level = levels.FirstOrDefault(x => x.UnitDefinitionId == price.UnitDefinitionId);
                    if (level is not null && level.LevelOrder > 1
                        && currentBase.TryGetValue(price.CatalogProductId, out var basePrice))
                    {
                        var derived = ProductPricingCalculator.DerivedUnitPrice(
                            basePrice.Price, level.UnitsPerReferenceUnit);
                        exactText = ProductPricingCalculator.ExactText(derived);
                        if (price.PriceKind == SalePriceKind.Derived)
                            examples = string.Join(" · ", Enumerable.Range(1, 3).Select(qty =>
                                $"{qty} = {Fmt(ProductPricingCalculator.LineTotal(ExactRational.FromDecimal(qty), derived))}"));
                        else if (price.PriceKind == SalePriceKind.ManualFixed
                                 && price.Status == SalePriceStatus.Active)
                            warning = ProductPricingCalculator.ManualFixedWarning(
                                unitNames.GetValueOrDefault(price.UnitDefinitionId, "الوحدة"),
                                price.Price, basePrice.Price, level.UnitsPerReferenceUnit);
                    }
                }
                return new PriceChangeRowDto(
                    price.Id, price.CatalogProductId, product?.NameAr ?? "صنف غير متاح",
                    product?.NameEn, itemCode, price.UnitDefinitionId,
                    unitNames.GetValueOrDefault(price.UnitDefinitionId, "وحدة غير معروفة"),
                    previous is null ? null : Fmt(previous.Price), Fmt(price.Price),
                    previous is null ? null : Fmt(price.Price - previous.Price),
                    previous is null || previous.Price == 0 ? null
                        : Fmt((price.Price - previous.Price) / previous.Price * 100m),
                    price.PriceKind.ToString(), PriceKindLabelAr(price.PriceKind.ToString()),
                    exactText, examples, warning,
                    price.Status.ToString(),
                    price.Status == SalePriceStatus.Active ? "ساري" : "انتهى",
                    price.EffectiveFromUtc, price.EffectiveToUtc,
                    includeEmployee ? price.CreatedByUserId : null,
                    UserName(actorNames, price.CreatedByUserId, includeEmployee),
                    source, PriceSourceLabelAr(source), batchId,
                    batchId is { } bid && batches.TryGetValue(bid, out var batch)
                        ? batch.Reason : null,
                    labels.Count(x => x.Status == ProductLabelQueueStatus.Pending),
                    labels.Count(x => x.Status == ProductLabelQueueStatus.Printed),
                    labels.Count(x => x.Status == ProductLabelQueueStatus.Cancelled));
            }).ToList();
        if (!string.IsNullOrWhiteSpace(request.Source) && request.Source != "all")
        {
            if (request.Source is not ("BulkPrice" or "SinglePrice" or "Purchase"
                or "Manual" or "DerivedFromBase" or "Unknown"))
                throw InvalidField("source", "مصدر تغيير السعر غير معروف.");
            rows = rows.Where(x => x.Source == request.Source).ToList();
        }
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "product" => descending
                ? rows.OrderByDescending(x => x.ProductNameAr, StringComparer.Ordinal)
                : rows.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal),
            "newprice" => descending
                ? rows.OrderByDescending(x => decimal.Parse(x.NewPriceText, CultureInfo.InvariantCulture))
                : rows.OrderBy(x => decimal.Parse(x.NewPriceText, CultureInfo.InvariantCulture)),
            "change" => descending
                ? rows.OrderByDescending(x => x.ChangeText is null ? decimal.MinValue
                    : decimal.Parse(x.ChangeText, CultureInfo.InvariantCulture))
                : rows.OrderBy(x => x.ChangeText is null ? decimal.MaxValue
                    : decimal.Parse(x.ChangeText, CultureInfo.InvariantCulture)),
            _ => descending
                ? rows.OrderByDescending(x => x.EffectiveFromUtc)
                : rows.OrderBy(x => x.EffectiveFromUtc),
        };
        var orderedList = ordered.ThenByDescending(x => x.PriceId).ToList();
        var totals = new PriceChangesTotalsDto(
            rows.Count, rows.Select(x => x.ProductId).Distinct().Count(),
            rows.Count(x => x.PriceKind == "Base"),
            rows.Count(x => x.PriceKind == "Derived"),
            rows.Count(x => x.PriceKind == "ManualFixed"),
            rows.Count(x => x.Source == "BulkPrice"),
            rows.Count(x => x.ChangeText is not null
                && decimal.Parse(x.ChangeText, CultureInfo.InvariantCulture) > 0),
            rows.Count(x => x.ChangeText is not null
                && decimal.Parse(x.ChangeText, CultureInfo.InvariantCulture) < 0),
            rows.Count(x => x.OldPriceText is null),
            rows.Sum(x => x.PendingLabels), rows.Sum(x => x.PrintedLabels),
            rows.Sum(x => x.CancelledLabels));
        var items = orderedList.Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize).ToArray();
        return new(ignorePeriod ? pharmacyCalendar.GetBusinessDate(clock.UtcNow).AddDays(-29) : from,
            ignorePeriod ? pharmacyCalendar.GetBusinessDate(clock.UtcNow) : to,
            pharmacyCalendar.TimeZoneId, items, request.Page, request.PageSize,
            orderedList.Count, totals, includeEmployee, clock.UtcNow);
    }

    // ---------- Exports: same rows, full filtered result, cap rejected ----------

    private static string R12Cell(string? value, bool include, string unknown = "غير محسوم") =>
        value ?? (include ? unknown : "محجوب بالصلاحية");

    public async Task<string> ExportProduct360CsvAsync(
        Product360Request request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await Product360Async(request, permissions, ct);
        var rows = Product360ExportRows(report);
        if (rows.Count > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل).");
        return R9Csv("ملف الصنف 360",
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            FilterSummary(("الصنف", $"{report.NameAr} ({report.ItemCode ?? "بدون كود"})"),
                ("المخزن", request.StoreId?.ToString())),
            rows.Count,
            ["القسم", "البند", "القيمة", "تفاصيل / أساس الرقم"],
            rows, ["الإجمالي", "عدد السجلات", rows.Count.ToString(CultureInfo.InvariantCulture), ""]);
    }

    public async Task<byte[]> ExportProduct360PdfAsync(
        Product360Request request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await Product360Async(request, permissions, ct);
        var rows = Product360ExportRows(report);
        if (rows.Count > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل).");
        return R9Pdf("ملف الصنف 360",
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            $"الصنف: {report.NameAr} · كود الصنف: {report.ItemCode ?? "غير مسجل"} (الكود مش الباركود)",
            rows.Count, ["القسم", "البند", "القيمة", "تفاصيل / أساس الرقم"], rows,
            ["الإجمالي", "عدد السجلات", rows.Count.ToString(CultureInfo.InvariantCulture), ""],
            $"مبيعات الفترة بعد الخصم قبل المرتجعات: {report.SalesTotals.NetText} ج.م");
    }

    private static List<string[]> Product360ExportRows(Product360Response r)
    {
        var rows = new List<string[]>
        {
            new[] { "الهوية", "الاسم العربي", r.NameAr, r.LifecycleLabelAr },
            new[] { "الهوية", "الاسم الإنجليزي", r.NameEn ?? "غير مسجل", "" },
            new[] { "الهوية", "كود الصنف (مش الباركود)",
                r.ItemCode ?? (r.ItemCodeAmbiguous ? "ملتبس" : "غير مسجل"), "" },
        };
        rows.AddRange(r.Identifiers.Select(x => new[]
            { "المعرّفات", x.KindLabelAr, x.Value, $"{x.ReviewState} · {x.Provenance}" }));
        rows.AddRange(r.PackagingLevels.Select(x => new[]
            { "العبوة", x.UnitNameAr, x.UnitsPerReferenceUnitText,
              $"مستوى {x.LevelOrder} · بيع: {(x.Sellable ? "نعم" : "لا")} · شراء: {(x.Purchasable ? "نعم" : "لا")}" }));
        rows.AddRange(r.CurrentPrices.Select(x => new[]
            { "الأسعار الحالية", x.UnitNameAr, x.PriceText,
              $"{x.PriceKindLabelAr}{(x.ExactPriceText is null ? "" : $" · الدقيق: {x.ExactPriceText}")}{(x.WarningAr is null ? "" : $" · {x.WarningAr}")}" }));
        rows.AddRange(r.Stock.Select(x => new[]
            { "المخزون", $"{x.StoreNameAr} · {x.UnitNameAr}",
              x.QuantityText ?? "غير محسومة",
              $"{x.StockStatusLabelAr} · صلاحية: {x.ExpiryDate?.ToString("yyyy-MM-dd") ?? "غير مثبتة"} ({x.ExpiryBucketLabelAr}) · تشغيلة: {x.BatchReference ?? "غير مسجلة"} · قابل للبيع: {(x.Sellable ? "نعم" : "لا")} · كود المورد: {R12Cell(x.SupplierCode, r.IncludeSupplier, "غير معروف")} · قيمة تكلفة معروفة: {R12Cell(x.KnownCostValueText, r.IncludeCost)}" }));
        rows.Add(new[] { "المخزون", "الرصيد الفعلي بالوحدة",
            string.Join(" · ", r.StockTotals.PhysicalQuantities.Select(q => $"{q.QuantityText} {q.UnitNameAr}")),
            "الوحدات لا تُجمع" });
        rows.Add(new[] { "المخزون", "القابل للبيع بالوحدة",
            string.Join(" · ", r.StockTotals.SellableQuantities.Select(q => $"{q.QuantityText} {q.UnitNameAr}")),
            "بنفس قاعدة تقرير الصلاحية" });
        rows.Add(new[] { "المخزون", "قيمة التكلفة المعروفة (فعلي / قابل للبيع)",
            $"{R12Cell(r.StockTotals.KnownPhysicalValueText, r.IncludeCost)} / {R12Cell(r.StockTotals.KnownSellableValueText, r.IncludeCost)}",
            "طبقات تكلفة موثقة فقط؛ غير المحسوم لا يدخل صفرًا" });
        rows.AddRange(r.SalesByUnit.Select(x => new[]
            { "مبيعات الفترة", x.UnitNameAr, x.NetText,
              $"كمية {x.QuantityText} · قبل الخصم {x.GrossText} · خصم {x.DiscountText} · مرتجعات تجارية معروفة {x.ReturnCommercialKnownText} · صافي بعد مرتجعات الفترة المعروفة {x.NetAfterReturnsKnownText} · ربح معروف {R12Cell(x.KnownProfitText, r.IncludeCost)} (تغطية {R12Cell(x.ProfitCoveragePercentText, r.IncludeCost)}%)" }));
        rows.Add(new[] { "مبيعات الفترة", "الإجمالي", r.SalesTotals.NetText,
            $"مبيعات الأصناف بعد الخصم قبل المرتجعات · مرتجعات تجارية معروفة {r.SalesTotals.ReturnCommercialKnownText} · صافي بعد مرتجعات الفترة المعروفة {r.SalesTotals.NetAfterReturnsKnownText}" });
        if (r.Purchases is not null)
            rows.AddRange(r.Purchases.Items.Select(x => new[]
                { "مشتريات الفترة", x.LabelAr, R12Cell(x.ValueText, r.IncludeCost),
                  "صافي تكلفة سطور الصنف الموزعة بعد خصم ومصاريف الفاتورة (نفس تحليل المشتريات R11)" }));
        if (r.SupplierTermsHistory is not null)
            rows.AddRange(r.SupplierTermsHistory.Items.Select(x => new[]
                { "شروط الموردين", $"{x.SupplierNameAr} · {x.UnitNameAr}",
                  R12Cell(x.EffectiveUnitCostText, r.IncludeCost),
                  $"فاتورة {x.InvoiceNumber} · {x.InvoiceDate:yyyy-MM-dd} · سعر جمهور {R12Cell(x.PublicPriceText, r.IncludeCost)} · خصم {R12Cell(x.DiscountPercentText, r.IncludeCost)}% (نفس مقارنة الأسعار R11)" }));
        rows.AddRange(r.Shortages.Select(x => new[]
            { "النواقص", $"{x.StoreNameAr} · {x.UnitNameAr}", x.RequestedText, x.StatusLabelAr }));
        rows.AddRange(r.OnOrder.Select(x => new[]
            { "طلبيات مفتوحة", x.UnitNameAr, x.RemainingText,
              $"مطلوب {x.OrderedText} · مستلم {x.ReceivedText} · متبقي" }));
        rows.AddRange(r.MovementsSummary.Select(x => new[]
            { "حركات الفترة", $"{x.MovementTypeLabelAr} · {x.UnitNameAr}", x.QuantityText,
              $"{x.Count} حركة مرحلة" }));
        rows.AddRange(r.Stocktakes.Select(x => new[]
            { "الجرد", x.CountedAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
              x.VarianceText, $"قبل {x.BeforeText} · بعد {x.AfterText} (وحدة مرجعية)" }));
        rows.AddRange(r.Alternatives.Select(x => new[]
            { "بدائل موثقة", x.NameAr, x.IngredientText,
              $"{x.DosageFormLabelAr} · نفس المادة والتركيز والشكل فقط، بدون ادعاء تكافؤ علاجي" }));
        rows.AddRange(r.RecentPriceChanges.Select(x => new[]
            { "تغيرات الأسعار", x.UnitNameAr, x.NewPriceText,
              $"قديم {x.OldPriceText ?? "أول سعر"} · {x.PriceKindLabelAr} · {x.SourceLabelAr} · {x.EffectiveFromUtc:yyyy-MM-dd}" }));
        rows.AddRange(r.RecentLabels.Select(x => new[]
            { "ليبل", x.UnitNameAr, x.PriceTextSnapshot,
              $"{x.StatusLabelAr} · باركود {x.BarcodeValueSnapshot ?? "غير مسجل"} · كود صنف {x.ItemCodeSnapshot ?? "غير مسجل"} · كود مورد {R12Cell(x.SupplierCodeSnapshot, r.IncludeSupplier, "غير معروف")}" }));
        rows.AddRange(r.RecentDocuments.Select(x => new[]
            { "مستندات", $"{x.KindLabelAr} {x.DocumentNumber}",
              x.AmountText ?? "محجوب بالصلاحية",
              x.OccurredAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) }));
        rows.AddRange(r.RecentAudit.Select(x => new[]
            { "تدقيق", x.Action, x.Result,
              $"{x.OccurredAtUtc:yyyy-MM-dd HH:mm} · {R12Cell(x.ActorName, r.IncludeEmployee, "غير مسجل")}" }));
        return rows;
    }

    public async Task<string> ExportCatalogQualityCsvAsync(
        CatalogQualityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await CatalogQualityAsync(
                request with { Page = page, PageSize = 1000 }, permissions, ct);
            return ((IReadOnlyList<CatalogQualityRowDto>)result.Items, result.TotalCount);
        }, ct);
        var first = await CatalogQualityAsync(request with { Page = 1, PageSize = 1 }, permissions, ct);
        return R9Csv("جودة بيانات الأصناف", $"كما في {first.BusinessDate:yyyy-MM-dd}",
            FilterSummary(("بحث", request.Search), ("المشكلة", request.Issue),
                ("الخطورة", request.Severity), ("الحالة", request.Lifecycle)),
            total,
            ["الصنف", "الاسم الإنجليزي", "الحالة", "كود الصنف", "الباركود", "المشكلة",
             "الخطورة", "التفاصيل", "الإجراء", "آخر تحديث للصنف"],
            rows.Select(x => new[]
            {
                x.ProductNameAr, x.ProductNameEn ?? "غير مسجل", x.LifecycleLabelAr,
                x.ItemCode ?? "غير مسجل", x.Barcode ?? "غير مسجل/ملتبس",
                x.IssueLabelAr, x.SeverityLabelAr, x.DetailAr, x.ActionLabelAr,
                x.ProductUpdatedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            }),
            ["الإجمالي", "", "", "", "", $"{first.Totals.IssueCount} مشكلة",
             $"حرج {first.Totals.CriticalCount} · مراجعة {first.Totals.WarningCount} · تحسين {first.Totals.InfoCount}",
             $"{first.Totals.ProductCount} صنف", "", ""]);
    }

    public async Task<byte[]> ExportCatalogQualityPdfAsync(
        CatalogQualityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await CatalogQualityAsync(
                request with { Page = page, PageSize = 1000 }, permissions, ct);
            return ((IReadOnlyList<CatalogQualityRowDto>)result.Items, result.TotalCount);
        }, ct);
        var first = await CatalogQualityAsync(request with { Page = 1, PageSize = 1 }, permissions, ct);
        return R9Pdf("جودة بيانات الأصناف", $"كما في {first.BusinessDate:yyyy-MM-dd}",
            FilterSummary(("بحث", request.Search), ("المشكلة", request.Issue),
                ("الخطورة", request.Severity), ("الحالة", request.Lifecycle)),
            total,
            ["الصنف", "كود الصنف", "الباركود", "المشكلة", "الخطورة", "الإجراء"],
            rows.Select(x => new[]
            {
                x.ProductNameAr, x.ItemCode ?? "غير مسجل", x.Barcode ?? "غير مسجل/ملتبس",
                x.IssueLabelAr, x.SeverityLabelAr, x.ActionLabelAr,
            }).ToArray(),
            ["الإجمالي", "", "", $"{first.Totals.IssueCount} مشكلة",
             $"حرج {first.Totals.CriticalCount}", ""],
            $"{first.Totals.ProductCount} صنف عنده مشاكل");
    }

    public async Task<string> ExportPriceChangesCsvAsync(
        PriceChangesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (rows, total, first) = await ReadAllPriceChangesAsync(request, permissions, ct);
        return R9Csv("تغيرات أسعار الجمهور",
            $"{first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} ({first.TimeZoneId})",
            FilterSummary(("بحث", request.Search), ("النوع", request.Kind),
                ("المصدر", request.Source)),
            total, PriceChangeHeaders(),
            rows.Select(x => PriceChangeCells(x, first.IncludeEmployee)),
            PriceChangeTotalsRow(first.Totals));
    }

    public async Task<byte[]> ExportPriceChangesPdfAsync(
        PriceChangesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (rows, total, first) = await ReadAllPriceChangesAsync(request, permissions, ct);
        return R9Pdf("تغيرات أسعار الجمهور",
            $"{first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} ({first.TimeZoneId})",
            FilterSummary(("بحث", request.Search), ("النوع", request.Kind),
                ("المصدر", request.Source)),
            total, PriceChangeHeaders(),
            rows.Select(x => PriceChangeCells(x, first.IncludeEmployee)).ToArray(),
            PriceChangeTotalsRow(first.Totals),
            $"{first.Totals.ChangeCount} تغيير على {first.Totals.ProductCount} صنف");
    }

    private async Task<(IReadOnlyList<PriceChangeRowDto> Rows, int Total, PriceChangesResponse First)>
        ReadAllPriceChangesAsync(
            PriceChangesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await PriceChangesAsync(
                request with { Page = page, PageSize = 1000 }, permissions, ct);
            return ((IReadOnlyList<PriceChangeRowDto>)result.Items, result.TotalCount);
        }, ct);
        var first = await PriceChangesAsync(request with { Page = 1, PageSize = 1 }, permissions, ct);
        return (rows, total, first);
    }

    private static string[] PriceChangeHeaders() =>
    [
        "الصنف", "كود الصنف", "الوحدة", "السعر القديم", "السعر الجديد", "التغيير",
        "التغيير %", "النوع", "السعر الدقيق", "أمثلة الدفع", "تنبيه", "الحالة",
        "ساري من", "الموظف", "المصدر", "دفعة جماعية", "ليبل منتظر", "ليبل اتطبع", "ليبل اتلغى",
    ];

    private static string[] PriceChangeCells(PriceChangeRowDto x, bool includeEmployee) =>
    [
        x.ProductNameAr, x.ItemCode ?? "غير مسجل", x.UnitNameAr,
        x.OldPriceText ?? "أول سعر", x.NewPriceText, x.ChangeText ?? "—",
        x.ChangePercentText ?? "—", x.PriceKindLabelAr, x.ExactPriceText ?? "—",
        x.PayableExamplesText ?? "—", x.WarningAr ?? "—", x.StatusLabelAr,
        x.EffectiveFromUtc.ToString("O", CultureInfo.InvariantCulture),
        R12Cell(x.ActorName, includeEmployee, "غير مسجل"),
        x.SourceLabelAr, x.BulkBatchId?.ToString() ?? "—",
        x.PendingLabels.ToString(CultureInfo.InvariantCulture),
        x.PrintedLabels.ToString(CultureInfo.InvariantCulture),
        x.CancelledLabels.ToString(CultureInfo.InvariantCulture),
    ];

    private static string[] PriceChangeTotalsRow(PriceChangesTotalsDto t) =>
    [
        "الإجمالي", $"{t.ProductCount} صنف", "", "", "", "", "",
        $"كاملة {t.BaseCount} · محسوبة {t.DerivedCount} · ثابتة يدويًا {t.ManualFixedCount}",
        "", "", "", "", "", "", $"جماعي {t.BulkCount}", "",
        t.PendingLabels.ToString(CultureInfo.InvariantCulture),
        t.PrintedLabels.ToString(CultureInfo.InvariantCulture),
        t.CancelledLabels.ToString(CultureInfo.InvariantCulture),
    ];
}
