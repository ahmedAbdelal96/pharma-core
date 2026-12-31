using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R13 shortages report. Automatic rows use the configured
/// minimum/target only (no invented threshold); manual rows keep their
/// requested/remaining definition; zero-stock products without a minimum are
/// an explicit exception category. On-order remaining follows the R11 order
/// definition (ordered − reserved − received, clamped at zero, per exact
/// unit over Open/PartiallyReceived orders) and is subtracted from the
/// suggestion so it is never ordered twice. Demand/coverage appear only
/// from trustworthy posted-sale history and are labelled as an average.</summary>
public sealed partial class ReportsService
{
    public async Task<ShortagesReportResponse> ShortagesReportAsync(
        ShortagesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R13Page(request.Page, request.PageSize);
        var includeCost = CanR13Cost(permissions);
        var includeSupplier = permissions.Contains("suppliers.view");
        if (request.SupplierId.HasValue && !includeSupplier)
            throw new PharmaCore.Api.Common.Exceptions.ApplicationBlockedException(
                "فلتر المورد يحتاج صلاحية عرض الموردين.", ["REPORT_PERMISSION_REQUIRED"]);
        if (request.Category is not null and not ("automatic" or "manual" or "zero-without-minimum" or "unknown"))
            throw InvalidField("category", "فئة النواقص غير معروفة.");
        var search = NormalizeSearch(request.Search);
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var now = clock.UtcNow;

        var settingsQuery = db.ProductStoreMinimumStocks.AsNoTracking().AsQueryable();
        var manualQuery = db.InventoryShortages.AsNoTracking()
            .Where(x => x.Status == InventoryShortageStatus.Pending || x.Status == InventoryShortageStatus.PartiallyFulfilled);
        if (request.ProductId.HasValue)
        {
            settingsQuery = settingsQuery.Where(x => x.ProductId == request.ProductId.Value);
            manualQuery = manualQuery.Where(x => x.ProductId == request.ProductId.Value);
        }
        if (request.StoreId.HasValue)
        {
            settingsQuery = settingsQuery.Where(x => x.StoreId == request.StoreId.Value);
            manualQuery = manualQuery.Where(x => x.StoreId == request.StoreId.Value);
        }
        var settings = await settingsQuery.Take(10_001).ToListAsync(ct);
        var manual = await manualQuery.Take(10_001).ToListAsync(ct);
        if (settings.Count > 10_000 || manual.Count > 10_000)
            throw ExportLimit("النواقص أكبر من الحد الآمن (10,000). ضيّق الفلاتر.");

        // Zero-without-minimum exception: active products whose sellable
        // quantity is known zero in a store and that have no minimum row.
        var zeroCandidates = new List<(Guid ProductId, Guid StoreId)>();
        if (request.Category is null or "zero-without-minimum")
        {
            var minimumKeys = settings.Select(x => (x.ProductId, x.StoreId)).ToHashSet();
            var positionsQuery = from identity in db.StockIdentities.AsNoTracking()
                                 join balance in db.StockBalances.AsNoTracking()
                                     on identity.Id equals balance.StockIdentityId
                                 join product in db.CatalogProducts.AsNoTracking()
                                     on identity.CatalogProductId equals product.Id
                                 where balance.Status == InventoryStockStatus.EstablishedZero
                                    && product.Lifecycle == PharmaCore.Api.Modules.ProductsCatalog.Entities.ProductLifecycle.Active
                                 select new { identity.CatalogProductId, identity.StoreLocationId };
            if (request.ProductId.HasValue) positionsQuery = positionsQuery.Where(x => x.CatalogProductId == request.ProductId.Value);
            if (request.StoreId.HasValue) positionsQuery = positionsQuery.Where(x => x.StoreLocationId == request.StoreId.Value);
            var zeroPositions = await positionsQuery.Distinct().Take(10_001).ToListAsync(ct);
            zeroCandidates = zeroPositions
                .Select(x => (x.CatalogProductId, x.StoreLocationId))
                .Where(x => !minimumKeys.Contains(x)).Distinct().ToList();
        }

        var productIds = settings.Select(x => x.ProductId)
            .Concat(manual.Select(x => x.ProductId))
            .Concat(zeroCandidates.Select(x => x.ProductId)).Distinct().ToArray();
        var products = await db.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        if (search is not null)
        {
            var matching = products.Values
                .Where(p => p.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (p.NameEn?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(p => p.Id).ToHashSet();
            var identifierMatches = await db.ProductIdentifiers.AsNoTracking()
                .Where(x => productIds.Contains(x.CatalogProductId)
                    && EF.Functions.ILike(x.NormalizedValue, $"%{EscapeLike(search)}%", "\\"))
                .Select(x => x.CatalogProductId).Distinct().ToListAsync(ct);
            matching.UnionWith(identifierMatches);
            settings = settings.Where(x => matching.Contains(x.ProductId)).ToList();
            manual = manual.Where(x => matching.Contains(x.ProductId)).ToList();
            zeroCandidates = zeroCandidates.Where(x => matching.Contains(x.ProductId)).ToList();
            productIds = settings.Select(x => x.ProductId).Concat(manual.Select(x => x.ProductId))
                .Concat(zeroCandidates.Select(x => x.ProductId)).Distinct().ToArray();
        }

        var levels = await ApprovedLevelsAsync(productIds, ct);
        var positions = await LoadPositionsAsync(productIds, request.StoreId, ct);
        var positionsByKey = positions.GroupBy(x => (x.Identity.CatalogProductId, x.Identity.StoreLocationId))
            .ToDictionary(g => g.Key, g => g.ToArray());
        var storeIds = settings.Select(x => x.StoreId).Concat(manual.Select(x => x.StoreId))
            .Concat(zeroCandidates.Select(x => x.StoreId)).Distinct().ToArray();
        var stores = await db.StoreLocations.AsNoTracking()
            .Where(x => storeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var itemCodes = await ItemCodesAsync(productIds, ct);

        // On-order (R11 definition) per product/store/unit.
        var orderLines = productIds.Length == 0
            ? []
            : await (from line in db.PurchaseOrderLines.AsNoTracking()
                     join order in db.PurchaseOrders.AsNoTracking() on line.PurchaseOrderId equals order.Id
                     where productIds.Contains(line.CatalogProductId)
                        && (order.Status == PurchaseOrderStatus.Open
                            || order.Status == PurchaseOrderStatus.PartiallyReceived)
                     select new { Line = line, Order = order }).ToListAsync(ct);
        if (request.StoreId.HasValue)
            orderLines = orderLines.Where(x => x.Order.StoreLocationId == request.StoreId.Value).ToList();
        var orderLineIds = orderLines.Select(x => x.Line.Id).ToArray();
        var allocations = orderLineIds.Length == 0
            ? []
            : await db.PurchaseOrderAllocations.AsNoTracking()
                .Where(x => orderLineIds.Contains(x.PurchaseOrderLineId)).ToListAsync(ct);
        var allocationsByLine = allocations.GroupBy(x => x.PurchaseOrderLineId)
            .ToDictionary(g => g.Key, g => g.ToArray());

        (ExactRational Ordered, ExactRational Reserved, ExactRational Received, ExactRational Remaining, int Orders)
            OnOrder(Guid productId, Guid storeId, Guid unitId)
        {
            var ordered = ExactRational.Zero; var reserved = ExactRational.Zero; var received = ExactRational.Zero;
            var orderIds = new HashSet<Guid>();
            foreach (var row in orderLines.Where(x => x.Line.CatalogProductId == productId
                         && x.Order.StoreLocationId == storeId))
            {
                var lineOrdered = R13Exact(row.Line.OrderedNumerator, row.Line.OrderedDenominator);
                var convertedOrdered = ConvertApproved(levels.GetValueOrDefault(productId),
                    row.Line.UnitDefinitionId, unitId, lineOrdered);
                if (convertedOrdered is null) continue;
                ordered = ordered.Add(convertedOrdered.Value);
                orderIds.Add(row.Order.Id);
                foreach (var allocation in allocationsByLine.GetValueOrDefault(row.Line.Id, []))
                {
                    var quantity = R13Exact(allocation.QuantityNumerator, allocation.QuantityDenominator)
                        .Add(R13Exact(allocation.BonusNumerator, allocation.BonusDenominator));
                    var converted = ConvertApproved(levels.GetValueOrDefault(productId),
                        row.Line.UnitDefinitionId, unitId, quantity);
                    if (converted is null) continue;
                    if (allocation.Status == PurchaseOrderAllocationStatus.Reserved)
                        reserved = reserved.Add(converted.Value);
                    else received = received.Add(converted.Value);
                }
            }
            var remaining = R13MaxZero(ordered.Subtract(reserved).Subtract(received));
            return (ordered, reserved, received, remaining, orderIds.Count);
        }

        // Last sale / last purchase / 90-day posted demand per product.
        var demandFromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(businessDate.AddDays(-89));
        var saleLines = productIds.Length == 0
            ? []
            : await (from line in db.SaleLines.AsNoTracking()
                     join sale in db.SaleDocuments.AsNoTracking() on line.SaleDocumentId equals sale.Id
                     where productIds.Contains(line.CatalogProductId)
                        && sale.Status == SaleDocumentStatus.Posted && sale.PostedAtUtc != null
                     select new { line.CatalogProductId, line.UnitDefinitionId, line.ExactQuantityNumerator, line.ExactQuantityDenominator, sale.PostedAtUtc, sale.StoreLocationId })
                .ToListAsync(ct);
        var purchaseDocs = productIds.Length == 0
            ? []
            : await (from line in db.PurchaseLines.AsNoTracking()
                     join doc in db.PurchaseDocuments.AsNoTracking() on line.PurchaseDocumentId equals doc.Id
                     where productIds.Contains(line.CatalogProductId)
                        && doc.Status == PurchaseDocumentStatus.Posted
                     select new { line.CatalogProductId, doc.SupplierId, doc.InvoiceDate, doc.PostedAtUtc, doc.StoreLocationId })
                .ToListAsync(ct);

        // Supplier: manual preference first, else active association with the
        // latest terms; identity masked without suppliers.view.
        var associations = productIds.Length == 0
            ? []
            : await db.SupplierProductAssociations.AsNoTracking()
                .Where(x => productIds.Contains(x.CatalogProductId) && x.IsActive).ToListAsync(ct);
        var supplierIds = associations.Select(x => x.SupplierId)
            .Concat(manual.Where(x => x.PreferredSupplierId.HasValue).Select(x => x.PreferredSupplierId!.Value))
            .Distinct().ToArray();
        var suppliers = supplierIds.Length == 0
            ? new Dictionary<Guid, PharmaCore.Api.Modules.SuppliersPurchases.Entities.Supplier>()
            : await db.Suppliers.AsNoTracking().Where(x => supplierIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
        var unitIds = settings.Select(x => x.UnitDefinitionId).Concat(manual.Select(x => x.UnitDefinitionId))
            .Concat(levels.Values.SelectMany(x => x.Select(l => l.UnitDefinitionId))).Distinct().ToArray();
        var units = await db.UnitDefinitions.AsNoTracking()
            .Where(x => unitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);

        ShortageReportRowDto BuildRow(
            string category, Guid productId, Guid storeId, Guid unitId,
            ExactRational? minimum, ExactRational? target,
            ExactRational? manualRequested, string? manualSource, Guid? preferredSupplierId,
            DateTimeOffset? oldestAt)
        {
            var product = products[productId];
            var productLevels = levels.GetValueOrDefault(productId);
            var (known, sellable, sellableStatus) = SellableQuantity(
                positionsByKey.GetValueOrDefault((productId, storeId), []), productLevels, unitId, businessDate);
            var onOrder = OnOrder(productId, storeId, unitId);

            ExactRational? suggested = null;
            string? suggestedBasis = null;
            ExactRational? manualRemaining = null;
            if (category == "automatic" && known && minimum.HasValue
                && R13Compare(sellable, minimum.Value) < 0)
            {
                var goal = target.HasValue && R13Compare(target.Value, sellable) > 0 ? target.Value : minimum.Value;
                suggested = goal.Subtract(sellable);
                suggestedBasis = target.HasValue && R13Compare(target.Value, sellable) > 0
                    ? "للوصول لكمية الوصول المحددة" : "للوصول للحد الأدنى المحدد";
            }
            if (category == "manual" && manualRequested.HasValue)
            {
                manualRemaining = known ? R13MaxZero(manualRequested.Value.Subtract(sellable)) : null;
                suggested = manualRemaining;
                suggestedBasis = manualRemaining.HasValue ? "المتبقي من الطلب اليدوي بعد الرصيد القابل للبيع" : null;
            }
            var suggestedAfter = suggested.HasValue
                ? R13MaxZero(suggested.Value.Subtract(onOrder.Remaining)) : (ExactRational?)null;

            var productSales = saleLines.Where(x => x.CatalogProductId == productId).ToArray();
            var lastSale = productSales.Length == 0 ? (DateTimeOffset?)null
                : productSales.Max(x => x.PostedAtUtc);
            var productPurchases = purchaseDocs.Where(x => x.CatalogProductId == productId).ToArray();
            var lastPurchase = productPurchases.Length == 0 ? (DateTimeOffset?)null
                : productPurchases.Max(x => x.PostedAtUtc
                    ?? pharmacyCalendar.GetStartOfBusinessDateUtc(x.InvoiceDate));
            // Demand: posted sale quantity in this unit over the last 90
            // business days, only when every line converts through approved
            // packaging; otherwise unknown, never guessed.
            string? demandPerDay = null, coverageDays = null, demandBasis = null;
            var demandLines = productSales.Where(x => x.PostedAtUtc >= demandFromUtc).ToArray();
            if (demandLines.Length > 0)
            {
                var demand = ExactRational.Zero;
                var convertible = true;
                foreach (var line in demandLines)
                {
                    var quantity = R13Exact(line.ExactQuantityNumerator, line.ExactQuantityDenominator);
                    var converted = ConvertApproved(productLevels, line.UnitDefinitionId, unitId, quantity);
                    if (converted is null) { convertible = false; break; }
                    demand = demand.Add(converted.Value);
                }
                if (convertible && !demand.IsZero)
                {
                    var perDay = demand.Divide(ExactRational.FromDecimal(90m));
                    demandPerDay = QtyText(perDay);
                    demandBasis = "متوسط بيع مرحل آخر 90 يوم (مش توقع)";
                    if (known)
                    {
                        var cover = sellable.Add(onOrder.Remaining).Divide(perDay);
                        coverageDays = cover.TryToDecimal(out var coverDecimal)
                            ? Fmt(decimal.Round(coverDecimal, 1)) : QtyText(cover);
                    }
                }
            }

            var association = associations.Where(x => x.CatalogProductId == productId)
                .OrderByDescending(x => preferredSupplierId.HasValue && x.SupplierId == preferredSupplierId.Value)
                .ThenByDescending(x => x.LastTermsAtUtc).FirstOrDefault();
            var supplierId = preferredSupplierId ?? association?.SupplierId;
            var supplier = supplierId.HasValue ? suppliers.GetValueOrDefault(supplierId.Value) : null;

            // Expected order value at last recorded supplier terms for this
            // unit when the association price is for the same product; the
            // terms unit is not stored, so only use it when the suggested
            // unit is the reference unit, otherwise unknown.
            string? expectedValue = null, expectedStatus = null;
            if (includeCost)
            {
                var referenceUnitId = productLevels?.OrderBy(x => x.LevelOrder).FirstOrDefault()?.UnitDefinitionId;
                if (suggestedAfter.HasValue && !suggestedAfter.Value.IsZero
                    && association?.LastBuyPrice is { } lastBuy && referenceUnitId == unitId)
                {
                    var value = suggestedAfter.Value.Multiply(ExactRational.FromDecimal(lastBuy));
                    expectedValue = QtyText(value);
                    expectedStatus = "بآخر سعر شراء مسجل عند المورد (قبل الخصم/البونص)";
                }
                else if (suggestedAfter.HasValue && suggestedAfter.Value.IsZero)
                {
                    expectedValue = "0";
                    expectedStatus = "المقترح مغطى بالطلبيات المفتوحة";
                }
                else expectedStatus = "غير محسومة — مفيش شروط مورد موثقة لنفس الوحدة";
            }

            var actions = new List<R13ActionDto>
            {
                new("order", "اعمل طلبية مجمعة", $"/purchase-orders/new?storeId={storeId}"),
                new("shortages", "شاشة النواقص", "/inventory/shortages"),
                new("product360", "ملف الصنف 360", $"/reports/product-360?productId={productId}"),
                new("movements", "كارت الحركة", $"/reports/stock-movements?productId={productId}&storeId={storeId}"),
            };
            return new ShortageReportRowDto(
                $"{category}|{productId}|{storeId}|{unitId}",
                category,
                category switch
                {
                    "automatic" => "أقل من الحد الأدنى",
                    "unknown" => "حد أدنى متظبط والقابل للبيع غير محسوم",
                    "manual" => "طلب يدوي / نقطة بيع",
                    "zero-without-minimum" => "رصيد صفر بدون حد أدنى محدد",
                    _ => "رصيد غير محسوم",
                },
                productId, product.NameAr, itemCodes.GetValueOrDefault(productId),
                storeId, stores.GetValueOrDefault(storeId, "مخزن غير معروف"),
                unitId, units.GetValueOrDefault(unitId, "وحدة غير معروفة"),
                known ? QtyText(sellable) : null,
                known ? sellableStatus : "Unknown",
                !known ? "رصيد قابل للبيع غير محسوم"
                    : sellable.IsZero ? "نفد" : "متوفر جزئيًا",
                minimum.HasValue ? QtyText(minimum.Value) : null,
                target.HasValue ? QtyText(target.Value) : null,
                manualRequested.HasValue ? QtyText(manualRequested.Value) : null,
                manualRemaining.HasValue ? QtyText(manualRemaining.Value) : null,
                manualSource,
                suggested.HasValue ? QtyText(suggested.Value) : null, suggestedBasis,
                QtyText(onOrder.Ordered), QtyText(onOrder.Reserved), QtyText(onOrder.Received),
                QtyText(onOrder.Remaining), onOrder.Orders,
                suggestedAfter.HasValue ? QtyText(suggestedAfter.Value) : null,
                lastSale, lastPurchase, demandPerDay, coverageDays, demandBasis,
                includeSupplier ? supplierId : null,
                includeSupplier ? supplier?.NameAr : null,
                includeSupplier ? supplier?.LegacyOriginalCodeRaw ?? supplier?.Code : null,
                expectedValue, expectedStatus,
                oldestAt,
                oldestAt.HasValue
                    ? Math.Max(0, businessDate.DayNumber - pharmacyCalendar.GetBusinessDate(oldestAt.Value).DayNumber)
                    : 0,
                actions);
        }

        var rows = new List<ShortageReportRowDto>();
        foreach (var setting in settings)
        {
            var minimum = R13Exact(setting.MinimumNumerator, setting.MinimumDenominator);
            var target = setting.TargetNumerator is null
                ? (ExactRational?)null : R13Exact(setting.TargetNumerator, setting.TargetDenominator);
            var (known, sellable, _) = SellableQuantity(
                positionsByKey.GetValueOrDefault((setting.ProductId, setting.StoreId), []),
                levels.GetValueOrDefault(setting.ProductId), setting.UnitDefinitionId, businessDate);
            var isShort = known && R13Compare(sellable, minimum) < 0;
            if (!isShort && known) continue; // healthy automatic rows are not shortages
            // Unknown sellable is its own labelled category so the dashboard
            // automatic+manual count equals this report's automatic+manual.
            rows.Add(BuildRow(known ? "automatic" : "unknown", setting.ProductId, setting.StoreId,
                setting.UnitDefinitionId, minimum, target, null, null, null, setting.UpdatedAtUtc));
        }
        foreach (var shortage in manual.GroupBy(x => (x.ProductId, x.StoreId, x.UnitDefinitionId)))
        {
            var requested = shortage.Aggregate(ExactRational.Zero,
                (s, x) => s.Add(R13Exact(x.RequestedNumerator, x.RequestedDenominator)));
            var first = shortage.OrderBy(x => x.CreatedAtUtc).First();
            rows.Add(BuildRow("manual", shortage.Key.ProductId, shortage.Key.StoreId, shortage.Key.UnitDefinitionId,
                null, null, requested,
                shortage.Any(x => x.Source == InventoryShortageSource.Pos) ? "من نقطة البيع" : "يدوي",
                first.PreferredSupplierId, first.CreatedAtUtc));
        }
        foreach (var (productId, storeId) in zeroCandidates)
        {
            var referenceUnitId = levels.GetValueOrDefault(productId)
                ?.OrderBy(x => x.LevelOrder).FirstOrDefault()?.UnitDefinitionId
                ?? positionsByKey.GetValueOrDefault((productId, storeId), [])
                    .Select(x => x.Identity.UnitDefinitionId).FirstOrDefault();
            if (referenceUnitId == Guid.Empty) continue;
            var (known, sellable, _) = SellableQuantity(
                positionsByKey.GetValueOrDefault((productId, storeId), []),
                levels.GetValueOrDefault(productId), referenceUnitId, businessDate);
            if (!known || !sellable.IsZero) continue;
            if (rows.Any(x => x.ProductId == productId && x.StoreId == storeId)) continue;
            rows.Add(BuildRow("zero-without-minimum", productId, storeId, referenceUnitId,
                null, null, null, null, null, null));
        }
        if (request.Category == "unknown")
            rows = rows.Where(x => x.SellableText is null).ToList();
        else if (request.Category is not null)
            rows = rows.Where(x => x.Category == request.Category).ToList();
        if (request.SupplierId.HasValue)
            rows = rows.Where(x => x.SupplierId == request.SupplierId.Value).ToList();

        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var sorted = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "product" => descending
                ? rows.OrderByDescending(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList()
                : rows.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList(),
            "suggested" => descending
                ? rows.OrderByDescending(x => x.SuggestedAfterOnOrderText is null ? -1m : decimal.TryParse(x.SuggestedAfterOnOrderText, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList()
                : rows.OrderBy(x => x.SuggestedAfterOnOrderText is null ? decimal.MaxValue : decimal.TryParse(x.SuggestedAfterOnOrderText, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList(),
            "age" => descending
                ? rows.OrderByDescending(x => x.AgeDays).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList()
                : rows.OrderBy(x => x.AgeDays).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList(),
            "newest" or null or "" => rows
                .OrderBy(x => x.Category == "unknown" ? 0 : x.SellableText == "0" ? 1 : 2)
                .ThenByDescending(x => x.OldestShortageAtUtc ?? DateTimeOffset.MinValue)
                .ThenBy(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.RowKey, StringComparer.Ordinal).ToList(),
            _ => throw InvalidField("sortBy", "ترتيب تقرير النواقص غير معروف."),
        };

        var totals = new ShortagesReportTotalsDto(
            rows.Count,
            rows.Count(x => x.Category == "automatic"),
            rows.Count(x => x.Category == "manual"),
            rows.Count(x => x.Category == "zero-without-minimum"),
            rows.Count(x => x.SellableText is null),
            rows.Count(x => x.SellableText == "0"),
            includeCost && rows.Any(x => x.ExpectedOrderValueText is not null)
                ? Fmt(rows.Where(x => x.ExpectedOrderValueText is not null)
                    .Sum(x => decimal.TryParse(x.ExpectedOrderValueText, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m))
                : null,
            rows.Count(x => x.ExpectedOrderValueText is not null),
            rows.Count(x => x.ExpectedOrderValueText is null));

        return new ShortagesReportResponse(pharmacyCalendar.TimeZoneId, businessDate,
            R13PageItems(sorted, request.Page, request.PageSize),
            request.Page, request.PageSize, sorted.Count, totals,
            includeCost, includeSupplier, now);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        ShortagesExportRowsAsync(ShortagesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var report = await ShortagesReportAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        if (report.TotalCount > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفلاتر.");
        var rows = new List<ShortageReportRowDto>(report.Items);
        for (var page = 2; rows.Count < report.TotalCount; page++)
            rows.AddRange((await ShortagesReportAsync(request with { Page = page, PageSize = 100 }, permissions, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var headers = new[] { "الصنف", "كود الصنف", "المخزن", "الوحدة", "الفئة", "القابل للبيع", "الحد الأدنى", "كمية الوصول", "طلب يدوي متبقي", "المقترح", "متبقي في طلبيات مفتوحة", "المقترح بعد الطلبيات", "آخر بيع", "آخر شراء", "متوسط بيع يومي (90 يوم)", "تغطية بالأيام", "المورد", "قيمة طلب متوقعة معروفة (ج.م)", "عمر النقص (يوم)" };
        string[] Cells(ShortageReportRowDto row) =>
        [
            row.ProductNameAr, row.ItemCode ?? "غير مسجل", row.StoreNameAr, row.UnitNameAr,
            row.CategoryLabelAr, row.SellableText ?? "غير محسوم",
            row.MinimumText ?? "بدون حد محدد", row.TargetText ?? "—",
            row.ManualRemainingText ?? "—",
            row.SuggestedText is null ? "غير محسوم" : $"{row.SuggestedText} ({row.SuggestedBasisLabelAr})",
            row.OnOrderRemainingText, row.SuggestedAfterOnOrderText ?? "غير محسوم",
            row.LastSaleAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "مفيش بيع موثق",
            row.LastPurchaseAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "مفيش شراء مرحل",
            row.DemandPerDayText ?? "غير محسوم", row.CoverageDaysText ?? "غير محسومة",
            report.IncludeSupplier ? row.SupplierNameAr ?? "غير محدد" : "محجوب بالصلاحية",
            report.IncludeCost ? row.ExpectedOrderValueText ?? "غير محسومة" : "محجوب بالصلاحية",
            row.AgeDays.ToString(CultureInfo.InvariantCulture),
        ];
        var totalsRow = new[]
        {
            "الإجمالي (كامل الفلتر)", "", "", "",
            $"تلقائي {report.Totals.AutomaticCount} · يدوي {report.Totals.ManualCount} · صفر بدون حد {report.Totals.ZeroWithoutMinimumCount} · غير محسوم {report.Totals.UnknownStockCount}",
            "", "", "", "", "", "", "", "", "", "", "", "",
            report.IncludeCost ? report.Totals.KnownExpectedOrderValueText ?? "غير محسومة" : "محجوب بالصلاحية",
            "",
        };
        var filters = FilterSummary(("صنف محدد", request.ProductId), ("مخزن محدد", request.StoreId),
            ("مورد محدد", request.SupplierId), ("الفئة", request.Category), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "newest"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totalsRow,
            $"كما في {report.BusinessDate:yyyy-MM-dd} ({report.TimeZoneId})", filters, report.TotalCount);
    }

    public async Task<string> ExportShortagesCsvAsync(
        ShortagesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ShortagesExportRowsAsync(request, permissions, ct);
        return R9Csv("النواقص واقتراح الطلب", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportShortagesPdfAsync(
        ShortagesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ShortagesExportRowsAsync(request, permissions, ct);
        return R9Pdf("النواقص واقتراح الطلب", period, filters, total, headers, rows, totals,
            "المقترح بعد خصم متبقي الطلبيات المفتوحة؛ الصفر بدون حد استثناء ظاهر مش حد مخترع");
    }
}
