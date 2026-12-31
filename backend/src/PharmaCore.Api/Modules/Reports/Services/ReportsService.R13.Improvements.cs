using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R13 improvements to the existing expiry / slow-moving / valuation /
/// losses reports: same definitions and horizons as the dashboard (expiry
/// 180 days), action links to existing flows, known/unknown value separated,
/// full filtered+sorted exports with metadata and the 10,000 cap.</summary>
public sealed partial class ReportsService
{
    private static IReadOnlyList<R13ActionDto> ExpiryActions(ExpiryReportRow row) =>
        row.Bucket switch
        {
            "Expired" =>
            [
                new("adjustment", "تسوية / هالك", "/inventory/adjustments"),
                new("supplier-return", "مرتجع مشتريات", "/purchases"),
                new("movements", "كارت الحركة", $"/reports/stock-movements?productId={row.ProductId}&storeId={row.StoreId}"),
            ],
            "NearExpiry" =>
            [
                new("discount", "سعر / خصم الصنف", $"/products/{row.ProductId}"),
                new("label", "ليبل الصنف", $"/products/{row.ProductId}"),
                new("supplier-return", "مرتجع مشتريات", "/purchases"),
                new("movements", "كارت الحركة", $"/reports/stock-movements?productId={row.ProductId}&storeId={row.StoreId}"),
            ],
            "UnknownExpiry" =>
            [
                new("count", "جرد وتثبيت الصلاحية", "/inventory/counts"),
                new("movements", "كارت الحركة", $"/reports/stock-movements?productId={row.ProductId}&storeId={row.StoreId}"),
            ],
            _ =>
            [
                new("order", "طلبية مجمعة", $"/purchase-orders/new?storeId={row.StoreId}"),
                new("label", "ليبل الصنف", $"/products/{row.ProductId}"),
                new("movements", "كارت الحركة", $"/reports/stock-movements?productId={row.ProductId}&storeId={row.StoreId}"),
            ],
        };

    // ---------- Slow moving ----------

    public async Task<SlowMovingResponse> SlowMovingAsync(
        SlowMovingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        if (request.PeriodDays is not (30 or 60 or 90 or 180 or 365))
            throw InvalidField("periodDays", "اختار فترة مراجعة 30 أو 60 أو 90 أو 180 أو 365 يوم.");
        R13Page(request.Page, request.PageSize);
        if (request.Status is not null and not ("SlowMoving" or "NoVerifiedSalesHistory"))
            throw InvalidField("status", "حالة بطء الحركة غير معروفة.");
        var includeCost = CanR13Cost(permissions);
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var from = pharmacyCalendar.GetStartOfBusinessDateUtc(businessDate.AddDays(-request.PeriodDays));
        var until = pharmacyCalendar.GetStartOfBusinessDateUtc(businessDate.AddDays(1));
        var search = NormalizeSearch(request.Search);

        var first = await inventoryReportingReader.ReadAvailabilityAsync(
            new(search, request.StoreId, null, null, null, "product", "asc", 1, 100), ct);
        if (first.TotalCount > 10_000)
            throw ExportLimit("عدد مواضع المخزون أكبر من الحد الآمن للتقرير (10,000). استخدم مخزنًا محددًا أو بحثًا.");
        var positions = new List<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportingPosition>(first.Items);
        for (var current = 2; positions.Count < first.TotalCount; current++)
        {
            var part = await inventoryReportingReader.ReadAvailabilityAsync(
                new(search, request.StoreId, null, null, null, "product", "asc", current, 100), ct);
            positions.AddRange(part.Items);
        }
        var sellable = positions.Where(x => x.Sellable
            && (!request.ProductId.HasValue || x.ProductId == request.ProductId.Value)).ToArray();
        var sales = await salesReportingReader.ReadProductActivityAsync(from, until, request.StoreId, ct);
        var activity = sales.ToDictionary(row => row.ProductId);

        var productIds = sellable.Select(x => x.ProductId).Distinct().ToArray();
        var itemCodes = await ItemCodesAsync(productIds, ct);
        var prices = await ActivePricesAsync(productIds, ct);
        // Cost value per position identity: availability rows do not carry the
        // identity id, so match sellable identities of the same products.
        var identityRows = productIds.Length == 0
            ? []
            : await db.StockIdentities.AsNoTracking()
                .Where(x => productIds.Contains(x.CatalogProductId)
                    && (!request.StoreId.HasValue || x.StoreLocationId == request.StoreId.Value))
                .Select(x => new { x.Id, x.CatalogProductId, x.StoreLocationId, x.UnitDefinitionId, x.ExpiryDate })
                .ToListAsync(ct);
        var costByIdentity = includeCost
            ? await CostByIdentityAsync(identityRows.Select(x => x.Id).ToArray(), ct)
            : [];

        var rows = sellable.Select(position =>
        {
            var evidence = activity.GetValueOrDefault(position.ProductId);
            var lifetime = evidence?.VerifiedLifetimeLineCount ?? 0;
            var period = evidence?.SelectedPeriodLineCount ?? 0;
            var status = lifetime == 0 ? "NoVerifiedSalesHistory" : period == 0 ? "SlowMoving" : "Moving";
            var quantity = ExactQty(position.ExactNumerator, position.ExactDenominator,
                decimal.TryParse(position.QuantityText, NumberStyles.Any, CultureInfo.InvariantCulture, out var q) ? q : null);
            var matchingIdentities = identityRows.Where(x => x.CatalogProductId == position.ProductId
                && x.StoreLocationId == position.StoreId && x.UnitDefinitionId == position.UnitId
                && x.ExpiryDate == position.ExpiryDate).ToArray();
            decimal? knownCost = null;
            string? costLabel = null;
            if (includeCost)
            {
                var knownLayers = matchingIdentities.Sum(x => costByIdentity.GetValueOrDefault(x.Id).KnownLayers);
                var unknownLayers = matchingIdentities.Sum(x => costByIdentity.GetValueOrDefault(x.Id).UnknownLayers);
                if (knownLayers > 0)
                    knownCost = matchingIdentities.Sum(x => costByIdentity.GetValueOrDefault(x.Id).KnownValue);
                costLabel = CostStatusLabelAr(knownLayers == 0 ? "Unknown" : unknownLayers > 0 ? "Partial" : "Verified");
            }
            string? publicValue = null;
            if (quantity.HasValue && prices.TryGetValue((position.ProductId, position.UnitId), out var price))
                publicValue = QtyText(quantity.Value.Multiply(ExactRational.FromDecimal(price)));
            return new SlowMovingItem(position.ProductId, position.ProductNameAr, position.StoreId,
                position.StoreNameAr, position.UnitId, position.UnitNameAr,
                position.ExactNumerator, position.ExactDenominator, position.QuantityText,
                period, lifetime, evidence?.LastPostedSaleAtUtc, status,
                itemCodes.GetValueOrDefault(position.ProductId), position.ExpiryDate,
                evidence?.LastPostedSaleAtUtc is { } lastSale
                    ? Math.Max(0, businessDate.DayNumber - pharmacyCalendar.GetBusinessDate(lastSale).DayNumber)
                    : null,
                knownCost.HasValue ? Fmt(knownCost.Value) : null, costLabel, publicValue,
                [
                    new R13ActionDto("discount", "سعر / خصم الصنف", $"/products/{position.ProductId}"),
                    new R13ActionDto("label", "ليبل الصنف", $"/products/{position.ProductId}"),
                    new R13ActionDto("supplier-return", "مرتجع مشتريات", "/purchases"),
                    new R13ActionDto("movements", "كارت الحركة",
                        $"/reports/stock-movements?productId={position.ProductId}&storeId={position.StoreId}"),
                ]);
        }).Where(item => item.ActivityStatus != "Moving"
            && (request.Status is null || item.ActivityStatus == request.Status)).ToList();

        var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var sorted = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "product" => descending
                ? rows.OrderByDescending(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.ProductId).ToList()
                : rows.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.ProductId).ToList(),
            "value" => descending
                ? rows.OrderByDescending(x => x.KnownCostValueText is null ? -1m : decimal.Parse(x.KnownCostValueText, CultureInfo.InvariantCulture)).ThenBy(x => x.ProductId).ToList()
                : rows.OrderBy(x => x.KnownCostValueText is null ? decimal.MaxValue : decimal.Parse(x.KnownCostValueText, CultureInfo.InvariantCulture)).ThenBy(x => x.ProductId).ToList(),
            "quantity" => descending
                ? rows.OrderByDescending(x => decimal.TryParse(x.QuantityText, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m).ThenBy(x => x.ProductId).ToList()
                : rows.OrderBy(x => decimal.TryParse(x.QuantityText, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m).ThenBy(x => x.ProductId).ToList(),
            // Default management order: no verified history / oldest last sale first.
            "lastsale" or null or "" => descending
                ? rows.OrderByDescending(x => x.LastPostedSaleAtUtc ?? DateTimeOffset.MinValue).ThenBy(x => x.ProductNameAr, StringComparer.Ordinal).ToList()
                : rows.OrderBy(x => x.LastPostedSaleAtUtc ?? DateTimeOffset.MinValue).ThenBy(x => x.ProductNameAr, StringComparer.Ordinal).ToList(),
            _ => throw InvalidField("sortBy", "ترتيب الرواكد غير معروف."),
        };

        return new SlowMovingResponse(request.PeriodDays, sorted.Count,
            R13PageItems(sorted, request.Page, request.PageSize),
            request.Page, request.PageSize, clock.UtcNow,
            sorted.Count(x => x.ActivityStatus == "SlowMoving"),
            sorted.Count(x => x.ActivityStatus == "NoVerifiedSalesHistory"),
            includeCost && sorted.Any(x => x.KnownCostValueText is not null)
                ? Fmt(sorted.Where(x => x.KnownCostValueText is not null)
                    .Sum(x => decimal.Parse(x.KnownCostValueText!, CultureInfo.InvariantCulture))) : null,
            includeCost ? sorted.Count(x => x.KnownCostValueText is null) : null,
            sorted.Any(x => x.PublicPriceValueText is not null)
                ? Fmt(sorted.Where(x => x.PublicPriceValueText is not null)
                    .Sum(x => decimal.TryParse(x.PublicPriceValueText, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m)) : null,
            sorted.Count(x => x.PublicPriceValueText is null),
            includeCost, businessDate, pharmacyCalendar.TimeZoneId);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SlowMovingExportRowsAsync(SlowMovingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var report = await SlowMovingAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        if (report.TotalCount > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفلاتر.");
        var rows = new List<SlowMovingItem>(report.Items);
        for (var page = 2; rows.Count < report.TotalCount; page++)
            rows.AddRange((await SlowMovingAsync(request with { Page = page, PageSize = 100 }, permissions, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var headers = new[] { "الصنف", "كود الصنف", "المخزن", "الرصيد القابل للبيع", "الوحدة", "أقرب صلاحية", "الحالة", "آخر بيع مرحل", "منذ آخر بيع (يوم)", "سطور بيع موثقة", "قيمة تكلفة معروفة (ج.م)", "قيمة بسعر الجمهور الحالي (ج.م)" };
        string[] Cells(SlowMovingItem row) =>
        [
            row.ProductNameAr, row.ItemCode ?? "غير مسجل", row.StoreNameAr,
            row.QuantityText ?? "غير محسوم", row.UnitNameAr,
            row.NearestExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "غير مثبتة",
            row.ActivityStatus == "NoVerifiedSalesHistory" ? "مفيش بيع تشغيلي موثق" : "مفيش بيع في الفترة",
            row.LastPostedSaleAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "مفيش بيع موثق",
            row.DaysSinceLastSale?.ToString(CultureInfo.InvariantCulture) ?? "—",
            row.VerifiedLifetimeSaleLines.ToString(CultureInfo.InvariantCulture),
            report.IncludeCost ? row.KnownCostValueText ?? "غير محسومة" : "محجوب بالصلاحية",
            row.PublicPriceValueText ?? "غير محسومة",
        ];
        var totalsRow = new[]
        {
            "الإجمالي (كامل الفلتر)", "", "",
            $"{report.TotalCount} موضع قابل للبيع", "", "",
            $"راكد {report.SlowMovingCount} · بدون تاريخ بيع موثق {report.NoVerifiedHistoryCount}",
            "", "", "",
            report.IncludeCost ? report.KnownCostValueText ?? "غير محسومة" : "محجوب بالصلاحية",
            report.KnownPublicPriceValueText ?? "غير محسومة",
        };
        var filters = FilterSummary(("مخزن محدد", request.StoreId), ("صنف محدد", request.ProductId),
            ("الحالة", request.Status), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "lastSale"} {request.SortDirection ?? "asc"}"));
        return (headers, rows.Select(Cells).ToList(), totalsRow,
            $"آخر {request.PeriodDays} يوم حتى {report.BusinessDate:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportSlowMovingCsvAsync(
        SlowMovingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await SlowMovingExportRowsAsync(request, permissions, ct);
        return R9Csv("الأصناف بطيئة الحركة (الرواكد)", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSlowMovingPdfAsync(
        SlowMovingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await SlowMovingExportRowsAsync(request, permissions, ct);
        return R9Pdf("الأصناف بطيئة الحركة (الرواكد)", period, filters, total, headers, rows, totals,
            "رصيد قابل للبيع بدون بيع مرحل في الفترة؛ بدون تاريخ بيع موثق منفصل؛ قيمة التكلفة منفصلة عن قيمة سعر الجمهور");
    }

    // ---------- Losses ----------

    public async Task<InventoryLossesResponse> InventoryLossesAsync(
        InventoryLossesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (from, to) = R9Period(request.From, request.To);
        R13Page(request.Page, request.PageSize);
        var includeEmployee = CanEmployee(permissions);
        var reason = ParseLossReason(request.Reason);
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var result = await inventoryReportingReader.ReadLossesAsync(new(
            fromUtc, untilUtc, request.StoreId, reason, request.Page, request.PageSize,
            NormalizeSearch(request.Search), request.ProductId, request.SortBy, request.SortDirection), ct);
        var actorNames = await UserNamesAsync(result.Items.Select(x => x.ActorUserId), includeEmployee, ct);

        // By-reason totals and the separate count-correction population use
        // the same posted-adjustment definition as the reader; count
        // corrections are never folded into losses.
        var movements = await db.StockMovements.AsNoTracking()
            .Where(x => x.State == StockMovementState.Posted
                && x.MovementType == StockMovementType.Adjustment
                && x.LossReason != null && x.Quantity != null && x.Quantity < 0
                && x.EffectiveAtUtc >= fromUtc && x.EffectiveAtUtc < untilUtc
                && (!request.StoreId.HasValue || x.StoreLocationId == request.StoreId.Value)
                && (!request.ProductId.HasValue || x.CatalogProductId == request.ProductId.Value))
            .Take(50_001).ToListAsync(ct);
        if (movements.Count > 50_000)
            throw ExportLimit("حركات الهالك في الفترة أكبر من الحد الآمن. ضيّق الفترة.");
        if (searchFilterActive(request.Search))
        {
            var ids = result.Items.Select(x => x.MovementId).ToHashSet();
            // Search narrows rows/totals in the reader; reason totals follow
            // the same search through product/source matching in memory.
            var search = request.Search!.Trim();
            var productIds = movements.Select(x => x.CatalogProductId).Distinct().ToArray();
            var matchingProducts = await db.CatalogProducts.AsNoTracking()
                .Where(x => productIds.Contains(x.Id)
                    && (x.NameAr.Contains(search) || (x.NameEn != null && x.NameEn.Contains(search))))
                .Select(x => x.Id).ToListAsync(ct);
            var identifierProducts = await db.ProductIdentifiers.AsNoTracking()
                .Where(x => productIds.Contains(x.CatalogProductId)
                    && EF.Functions.ILike(x.NormalizedValue, $"%{EscapeLike(search)}%", "\\"))
                .Select(x => x.CatalogProductId).Distinct().ToListAsync(ct);
            var matching = matchingProducts.Concat(identifierProducts).ToHashSet();
            movements = movements.Where(x => matching.Contains(x.CatalogProductId)
                || x.SourceDocumentId.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
            _ = ids;
        }
        var movementIds = movements.Select(x => x.Id).ToArray();
        var costMovements = movementIds.Length == 0
            ? []
            : await db.InventoryCostMovements.AsNoTracking()
                .Where(x => x.StockMovementId.HasValue && movementIds.Contains(x.StockMovementId.Value)
                    && x.Kind == InventoryCostMovementKind.Adjustment)
                .ToListAsync(ct);
        var costByMovement = costMovements.GroupBy(x => x.StockMovementId!.Value)
            .ToDictionary(g => g.Key, g => (
                Known: g.Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                    .Sum(x => -(x.Amount ?? 0m)),
                HasUnknown: g.Any(x => x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero))));
        bool KnownCost(StockMovement movement) =>
            costByMovement.TryGetValue(movement.Id, out var cost) && !cost.HasUnknown;
        var lossMovements = movements.Where(x => x.LossReason != InventoryLossReason.CountCorrection
            && (!reason.HasValue || x.LossReason == reason.Value)).ToArray();
        var byReason = lossMovements.GroupBy(x => x.LossReason!.Value.ToString())
            .Select(g => new InventoryLossReasonTotal(g.Key, LossReasonLabelAr(g.Key), g.Count(),
                Fmt(g.Sum(x => costByMovement.GetValueOrDefault(x.Id).Known)),
                g.Count(x => !KnownCost(x))))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Reason, StringComparer.Ordinal).ToArray();
        var countCorrections = movements
            .Where(x => x.LossReason == InventoryLossReason.CountCorrection).ToArray();

        return new InventoryLossesResponse(from, to, request.StoreId, reason?.ToString(),
            result.Items.Select(item => new InventoryLossItem(
                item.MovementId.ToString(), item.EffectiveAtUtc, item.ProductId, item.ProductNameAr,
                item.StoreId, item.StoreNameAr, item.UnitId, item.UnitNameAr,
                item.QuantityNumerator, item.QuantityDenominator, item.Reason.ToString(),
                item.SourceModule, item.SourceDocumentId, item.SourceLineId, item.CostStatus,
                item.KnownLossValue.HasValue ? Fmt(item.KnownLossValue.Value) : null,
                LossReasonLabelAr(item.Reason.ToString()), item.ExpiryDate, item.BatchReference,
                includeEmployee ? item.ActorUserId : null,
                UserName(actorNames, item.ActorUserId, includeEmployee),
                [
                    new R13ActionDto("movements", "كارت الحركة",
                        $"/reports/stock-movements?productId={item.ProductId}&storeId={item.StoreId}"),
                    new R13ActionDto("adjustment", "تسويات المخزون", "/inventory/adjustments"),
                ])).ToArray(),
            result.Page, result.PageSize, result.TotalCount, Fmt(result.KnownLossValue),
            result.KnownCostCount, result.UnknownCostCount, byReason,
            countCorrections.Length,
            Fmt(countCorrections.Sum(x => costByMovement.GetValueOrDefault(x.Id).Known)),
            countCorrections.Count(x => !KnownCost(x)),
            includeEmployee, pharmacyCalendar.TimeZoneId);

        static bool searchFilterActive(string? value) => !string.IsNullOrWhiteSpace(value);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        LossesExportRowsAsync(InventoryLossesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var report = await InventoryLossesAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        if (report.TotalCount > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفترة أو الفلاتر.");
        var rows = new List<InventoryLossItem>(report.Items);
        for (var page = 2; rows.Count < report.TotalCount; page++)
            rows.AddRange((await InventoryLossesAsync(request with { Page = page, PageSize = 100 }, permissions, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var headers = new[] { "وقت الحركة", "الصنف", "المخزن", "الكمية المسحوبة", "الوحدة", "الصلاحية", "التشغيلة", "سبب الهالك", "قيمة تكلفة معروفة (ج.م)", "حالة التكلفة", "الموظف", "مرجع الحركة" };
        string[] Cells(InventoryLossItem row) =>
        [
            row.EffectiveAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            row.ProductNameAr, row.StoreNameAr,
            QtyText(R13Exact(row.QuantityNumerator, row.QuantityDenominator)), row.UnitNameAr,
            row.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "غير مثبتة",
            row.BatchReference ?? "—", row.ReasonLabelAr ?? LossReasonLabelAr(row.Reason),
            row.KnownLossValueText ?? "غير محسومة", CostStatusLabelAr(row.CostStatus),
            IdentityCell(row.ActorName, report.IncludeEmployee, "غير مسجل"), row.SourceDocumentId,
        ];
        var totalsRow = new[]
        {
            "الإجمالي (كامل الفلتر)", $"{report.TotalCount} حركة هالك", "", "", "", "", "",
            string.Join(" · ", (report.ByReason ?? []).Select(x => $"{x.ReasonLabelAr}: {x.Count}")),
            report.KnownLossValueText,
            $"معروفة {report.KnownCostCount} · غير محسومة {report.UnknownCostCount} · تصحيحات جرد منفصلة {report.CountCorrectionCount} (مش هالك)",
            "", "",
        };
        var filters = FilterSummary(("مخزن محدد", request.StoreId), ("صنف محدد", request.ProductId),
            ("سبب الهالك", request.Reason), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "occurred"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totalsRow,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})", filters, report.TotalCount);
    }

    public async Task<string> ExportInventoryLossesCsvAsync(
        InventoryLossesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await LossesExportRowsAsync(request, permissions, ct);
        return R9Csv("هالك المخزون", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportInventoryLossesPdfAsync(
        InventoryLossesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await LossesExportRowsAsync(request, permissions, ct);
        return R9Pdf("هالك المخزون", period, filters, total, headers, rows, totals,
            "هالك معتمد فقط؛ تصحيحات الجرد منفصلة ومش هالك؛ التكلفة غير المحسومة لا تُحسب بصفر");
    }

    // ---------- Valuation ----------

    public async Task<InventoryValuationResponse> InventoryValuationAsync(
        InventoryValuationRequest request, CancellationToken ct)
    {
        var status = ParseCostStatus(request.CostStatus);
        R13Page(request.Page, request.PageSize);
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        if (request.AsOfBusinessDate.HasValue && request.AsOfBusinessDate.Value > businessDate)
            throw InvalidField("asOfBusinessDate", "تاريخ التقييم ماينفعش يكون بعد تاريخ الصيدلية الحالي.");
        var result = await inventoryReportingReader.ReadCostLayersAsync(new(
            NormalizeSearch(request.Search), request.StoreId, status, request.Page, request.PageSize,
            request.AsOfBusinessDate, request.SortBy, request.SortDirection, request.ProductId), ct);
        var asOf = request.AsOfBusinessDate ?? businessDate;
        var historicalStatus = request.AsOfBusinessDate.HasValue
            ? result.HistoricalAvailable
                ? "تقييم نهاية اليوم حسب لقطات التكلفة المسجلة؛ التصحيحات اللاحقة تظهر من تاريخ تسجيلها فقط. قيمة سعر الجمهور الحالي لا تُنسب لتاريخ سابق."
                : $"التقييم التاريخي غير متاح قبل {pharmacyCalendar.GetBusinessDate(result.TrackingStartedAtUtc ?? clock.UtcNow).AddDays(1):yyyy-MM-dd}؛ بدأ حفظ لقطات التكلفة في {pharmacyCalendar.GetBusinessDate(result.TrackingStartedAtUtc ?? clock.UtcNow):yyyy-MM-dd}."
            : $"التقييم بتاريخ سابق متاح من {pharmacyCalendar.GetBusinessDate(result.TrackingStartedAtUtc ?? clock.UtcNow).AddDays(1):yyyy-MM-dd}؛ اختر تاريخًا لعرض لقطات نهاية اليوم. بدون تاريخ، يعرض التقرير آخر حالة مسجلة.";

        // Public-price value (current price, separate basis from cost) and
        // sellable known cost over the same filtered layer population.
        string? knownSellableValue = null, knownPublicValue = null;
        var unknownPublicLayers = 0;
        var publicByLayer = new Dictionary<Guid, string?>();
        var batchByLayer = new Dictionary<Guid, string?>();
        if (!request.AsOfBusinessDate.HasValue)
        {
            var layersQuery = from layer in db.InventoryCostLayers.AsNoTracking()
                              join identity in db.StockIdentities.AsNoTracking()
                                  on layer.StockIdentityId equals identity.Id
                              join product in db.CatalogProducts.AsNoTracking()
                                  on identity.CatalogProductId equals product.Id
                              join balance in db.StockBalances.AsNoTracking()
                                  on identity.Id equals balance.StockIdentityId
                              join store in db.StoreLocations.AsNoTracking()
                                  on identity.StoreLocationId equals store.Id
                              where layer.RemainingQuantityNumerator != "0"
                              select new { Layer = layer, Identity = identity, Product = product, Balance = balance, Store = store };
            if (request.StoreId.HasValue) layersQuery = layersQuery.Where(x => x.Store.Id == request.StoreId.Value);
            if (request.ProductId.HasValue) layersQuery = layersQuery.Where(x => x.Product.Id == request.ProductId.Value);
            if (status.HasValue) layersQuery = layersQuery.Where(x => x.Layer.Status == status.Value);
            var search = NormalizeSearch(request.Search);
            if (search is not null)
                layersQuery = layersQuery.Where(x => x.Product.NameAr.Contains(search)
                    || x.Layer.SourceDocumentId.Contains(search)
                    || (x.Layer.SourceLineId != null && x.Layer.SourceLineId.Contains(search)));
            var layers = await layersQuery.Take(50_001).ToListAsync(ct);
            if (layers.Count > 50_000)
                throw ExportLimit("طبقات التكلفة أكبر من الحد الآمن لحساب قيمة سعر الجمهور. ضيّق البحث أو اختر مخزنًا.");
            var prices = await ActivePricesAsync(
                layers.Select(x => x.Product.Id).Distinct().ToArray(), ct);
            var publicTotal = ExactRational.Zero;
            var sellableKnown = 0m;
            foreach (var row in layers)
            {
                batchByLayer[row.Layer.Id] = row.Identity.BatchReference;
                var quantity = R13Exact(row.Layer.RemainingQuantityNumerator, row.Layer.RemainingQuantityDenominator);
                if (prices.TryGetValue((row.Product.Id, row.Identity.UnitDefinitionId), out var price))
                {
                    var value = quantity.Multiply(ExactRational.FromDecimal(price));
                    publicTotal = publicTotal.Add(value);
                    publicByLayer[row.Layer.Id] = QtyText(value);
                }
                else unknownPublicLayers++;
                var sellable = row.Balance.Status == InventoryStockStatus.Available
                    && row.Store.Lifecycle == StoreLocationLifecycle.Active
                    && row.Identity.Provenance == "MODERN"
                    && ((row.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && row.Identity.ExpiryDate is null)
                        || (row.Identity.BatchIdentityStatus is BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly
                            && row.Identity.ExpiryDate is { } expiry && expiry >= businessDate));
                if (sellable && row.Layer.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                    sellableKnown += row.Layer.RemainingValue ?? 0m;
            }
            knownSellableValue = Fmt(sellableKnown);
            knownPublicValue = layers.Count - unknownPublicLayers > 0 ? QtyText(publicTotal) : null;
        }

        return new InventoryValuationResponse(asOf, request.AsOfBusinessDate.HasValue,
            !request.AsOfBusinessDate.HasValue || result.HistoricalAvailable,
            result.Items.Select(item => new InventoryValuationLayer(
                item.CostLayerId.ToString(), item.ProductId, item.ProductNameAr, item.StoreId,
                item.StoreNameAr, item.UnitId, item.UnitNameAr,
                item.RemainingQuantityNumerator, item.RemainingQuantityDenominator, item.ExpiryDate,
                item.CostStatus,
                item.RemainingValue?.ToString("0.0000", CultureInfo.InvariantCulture),
                item.EffectiveAtUtc, item.SourceDocumentId, item.SourceLineId,
                item.Sellable, item.NonSellableReason,
                publicByLayer.GetValueOrDefault(item.CostLayerId),
                batchByLayer.GetValueOrDefault(item.CostLayerId),
                [
                    new R13ActionDto("movements", "كارت الحركة",
                        $"/reports/stock-movements?productId={item.ProductId}&storeId={item.StoreId}"),
                    new R13ActionDto("expiry", "تقرير الصلاحية", "/reports/expiry"),
                ])).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            Fmt(result.KnownValue), result.KnownLayerCount, result.UnknownLayerCount,
            historicalStatus, knownSellableValue, knownPublicValue, unknownPublicLayers,
            pharmacyCalendar.TimeZoneId);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        ValuationExportRowsAsync(InventoryValuationRequest request, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var report = await InventoryValuationAsync(
            new InventoryValuationRequest
            {
                StoreId = request.StoreId, Search = request.Search, CostStatus = request.CostStatus,
                AsOfBusinessDate = request.AsOfBusinessDate, SortBy = request.SortBy,
                SortDirection = request.SortDirection, ProductId = request.ProductId,
                Page = 1, PageSize = 100,
            }, ct);
        if (report.TotalCount > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق البحث أو اختر مخزنًا.");
        var rows = new List<InventoryValuationLayer>(report.Items);
        for (var page = 2; rows.Count < report.TotalCount; page++)
            rows.AddRange((await InventoryValuationAsync(
                new InventoryValuationRequest
                {
                    StoreId = request.StoreId, Search = request.Search, CostStatus = request.CostStatus,
                    AsOfBusinessDate = request.AsOfBusinessDate, SortBy = request.SortBy,
                    SortDirection = request.SortDirection, ProductId = request.ProductId,
                    Page = page, PageSize = 100,
                }, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var headers = new[] { "الصنف", "المخزن", "الوحدة", "الرصيد المتبقي", "الصلاحية", "التشغيلة", "حالة التكلفة", "قيمة تكلفة معروفة (ج.م)", "قيمة بسعر الجمهور الحالي (ج.م)", "قابل للبيع", "مرجع الطبقة" };
        string[] Cells(InventoryValuationLayer row) =>
        [
            row.ProductNameAr, row.StoreNameAr, row.UnitNameAr,
            QtyText(R13Exact(row.RemainingQuantityNumerator, row.RemainingQuantityDenominator)),
            row.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "غير محددة",
            row.BatchReference ?? "—", CostStatusLabelAr(row.CostStatus),
            row.RemainingValueText ?? "غير محسومة",
            report.IsHistorical ? "غير منسوبة لتاريخ سابق" : row.PublicPriceValueText ?? "غير محسومة",
            row.Sellable switch { true => "قابل للبيع حاليًا", false => "غير قابل للبيع حاليًا", null => "أهلية البيع غير متاحة تاريخيًا" },
            row.SourceDocumentId,
        ];
        var totalsRow = new[]
        {
            "الإجمالي (كامل الفلتر)", $"{report.TotalCount} طبقة", "", "", "", "",
            $"معروفة {report.KnownLayerCount} · جزئية/غير محسومة {report.UnknownLayerCount}",
            report.KnownValueText,
            report.IsHistorical ? "غير منسوبة لتاريخ سابق" : report.KnownPublicPriceValueText ?? "غير محسومة",
            report.KnownSellableValueText is null ? "" : $"قيمة تكلفة قابلة للبيع معروفة {report.KnownSellableValueText}",
            "",
        };
        var filters = FilterSummary(("مخزن محدد", request.StoreId), ("صنف محدد", request.ProductId),
            ("حالة التكلفة", request.CostStatus), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "effective"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totalsRow,
            $"حتى {report.AsOfBusinessDate:yyyy-MM-dd} ({report.TimeZoneId})", filters, report.TotalCount);
    }

    public async Task<string> ExportInventoryValuationCsvAsync(
        InventoryValuationRequest request, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await ValuationExportRowsAsync(request, ct);
        return R9Csv("تقييم المخزون", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportInventoryValuationPdfAsync(
        InventoryValuationRequest request, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await ValuationExportRowsAsync(request, ct);
        return R9Pdf("تقييم المخزون", period, filters, total, headers, rows, totals,
            "قيمة التكلفة المعروفة منفصلة عن قيمة سعر الجمهور الحالي؛ المجهول لا يُحسب بصفر");
    }
}
