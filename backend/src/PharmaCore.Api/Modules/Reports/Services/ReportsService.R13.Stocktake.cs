using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R13 stocktake variances. Expected = system quantity at the moment
/// the count item posted (sales during the session already deducted, so they
/// are reported separately and never inside the variance). Quantities are in
/// the product reference unit exactly as counted, per expiry/batch line;
/// natural mixed-unit components are shown as entered. Variance value comes
/// only from cost-movement evidence of the count movements.</summary>
public sealed partial class ReportsService
{
    private static string SessionStatusLabelAr(string status) => status switch
    {
        "Draft" => "مسودة",
        "InProgress" => "جاري الجرد",
        "Review" => "مراجعة",
        "Approved" => "معتمدة",
        "Posted" => "مرحلة / مقفلة",
        "Cancelled" => "ملغية",
        "Blocked" => "محجوبة",
        _ => status,
    };

    private static string ComponentsText(string componentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(componentsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return "—";
            var parts = document.RootElement.EnumerateArray().Select(component =>
            {
                var name = component.TryGetProperty("unitNameAr", out var n) ? n.GetString() : null;
                var quantity = component.TryGetProperty("quantityText", out var q) ? q.GetString() : null;
                return quantity is null ? null : $"{quantity} {name ?? "وحدة"}";
            }).Where(x => x is not null).ToArray();
            return parts.Length == 0 ? "صفر (اتكتب صفر)" : string.Join(" + ", parts);
        }
        catch (JsonException) { return "مكونات غير مقروءة"; }
    }

    private static string ReferenceUnitName(string packagingSnapshotJson)
    {
        try
        {
            using var document = JsonDocument.Parse(packagingSnapshotJson);
            if (document.RootElement.TryGetProperty("levels", out var levels)
                && levels.ValueKind == JsonValueKind.Array)
            {
                var first = levels.EnumerateArray()
                    .OrderBy(x => x.TryGetProperty("levelOrder", out var o) ? o.GetInt32() : 99)
                    .FirstOrDefault();
                if (first.ValueKind == JsonValueKind.Object
                    && first.TryGetProperty("unitNameAr", out var name))
                    return name.GetString() ?? "الوحدة المرجعية";
            }
        }
        catch (JsonException) { /* fall through */ }
        return "الوحدة المرجعية";
    }

    public async Task<StocktakeVariancesResponse> StocktakeVariancesAsync(
        StocktakeVariancesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R13Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var includeCost = CanR13Cost(permissions);
        var includeEmployee = CanEmployee(permissions);
        if (request.EmployeeUserId.HasValue && !includeEmployee)
            throw new PharmaCore.Api.Common.Exceptions.ApplicationBlockedException(
                "فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        if (request.Variance is not null and not ("shortage" or "overage" or "zero"))
            throw InvalidField("variance", "اتجاه فرق الجرد غير معروف.");
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var search = NormalizeSearch(request.Search);
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);

        var itemsQuery = from item in db.StockCountItems.AsNoTracking()
                         join session in db.StockCountSessions.AsNoTracking()
                             on item.StockCountSessionId equals session.Id
                         join product in db.CatalogProducts.AsNoTracking()
                             on item.CatalogProductId equals product.Id
                         where item.CountedAtUtc >= fromUtc && item.CountedAtUtc < untilUtc
                         select new { Item = item, Session = session, Product = product };
        if (request.ProductId.HasValue) itemsQuery = itemsQuery.Where(x => x.Item.CatalogProductId == request.ProductId.Value);
        if (request.StoreId.HasValue) itemsQuery = itemsQuery.Where(x => x.Session.StoreLocationId == request.StoreId.Value);
        if (request.SessionId.HasValue) itemsQuery = itemsQuery.Where(x => x.Session.Id == request.SessionId.Value);
        if (request.EmployeeUserId.HasValue) itemsQuery = itemsQuery.Where(x => x.Item.CountedByUserId == request.EmployeeUserId.Value);
        if (!string.IsNullOrWhiteSpace(request.Status)
            && !string.Equals(request.Status, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<StockCountItemStatus>(request.Status, true, out var status) || !Enum.IsDefined(status))
                throw InvalidField("status", "حالة بند الجرد غير معروفة.");
            itemsQuery = itemsQuery.Where(x => x.Item.Status == status);
        }
        else
        {
            // Default population: posted count items; superseded recounts are
            // history and only appear when explicitly requested.
            itemsQuery = itemsQuery.Where(x => x.Item.Status == StockCountItemStatus.Posted);
        }
        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            itemsQuery = itemsQuery.Where(x => EF.Functions.ILike(x.Product.NameAr, pattern, "\\")
                || db.ProductIdentifiers.Any(i => i.CatalogProductId == x.Product.Id
                    && EF.Functions.ILike(i.NormalizedValue, pattern, "\\")));
        }
        var counted = await itemsQuery.OrderBy(x => x.Item.CountedAtUtc).ThenBy(x => x.Item.Id)
            .Take(10_001).ToListAsync(ct);
        if (counted.Count > 10_000)
            throw ExportLimit("بنود الجرد في الفترة أكبر من الحد الآمن (10,000). ضيّق الفترة أو الفلاتر.");

        var itemIds = counted.Select(x => x.Item.Id).ToArray();
        var lines = itemIds.Length == 0
            ? new List<StockCountItemLine>()
            : await db.StockCountItemLines.AsNoTracking()
                .Where(x => itemIds.Contains(x.StockCountItemId)).ToListAsync(ct);
        var linesByItem = lines.GroupBy(x => x.StockCountItemId)
            .ToDictionary(g => g.Key, g => g.ToArray());

        // Variance value from the count movements' cost evidence only.
        var valueByItem = new Dictionary<Guid, (decimal Known, bool HasUnknown, bool HasEvidence)>();
        var valueByLine = new Dictionary<Guid, (decimal Known, bool HasUnknown, bool HasEvidence)>();
        if (includeCost && itemIds.Length > 0)
        {
            var countMovements = await db.StockMovements.AsNoTracking()
                .Where(x => x.StockCountItemId.HasValue && itemIds.Contains(x.StockCountItemId.Value)
                    && x.State == StockMovementState.Posted)
                .Select(x => new { x.Id, ItemId = x.StockCountItemId!.Value, x.SourceLineId })
                .ToListAsync(ct);
            var movementIds = countMovements.Select(x => x.Id).ToArray();
            var costMovements = movementIds.Length == 0
                ? []
                : await db.InventoryCostMovements.AsNoTracking()
                    .Where(x => x.StockMovementId.HasValue && movementIds.Contains(x.StockMovementId.Value))
                    .ToListAsync(ct);
            var costByMovement = costMovements.GroupBy(x => x.StockMovementId!.Value)
                .ToDictionary(g => g.Key, g => (
                    Known: g.Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                        .Sum(x => x.Amount ?? 0m),
                    HasUnknown: g.Any(x => x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero))));
            foreach (var movement in countMovements)
            {
                var cost = costByMovement.GetValueOrDefault(movement.Id);
                var hasEvidence = costByMovement.ContainsKey(movement.Id);
                var itemValue = valueByItem.GetValueOrDefault(movement.ItemId);
                valueByItem[movement.ItemId] = (itemValue.Known + cost.Known,
                    itemValue.HasUnknown || cost.HasUnknown || !hasEvidence, true);
                if (Guid.TryParse(movement.SourceLineId, out var lineId))
                {
                    var lineValue = valueByLine.GetValueOrDefault(lineId);
                    valueByLine[lineId] = (lineValue.Known + cost.Known,
                        lineValue.HasUnknown || cost.HasUnknown || !hasEvidence, true);
                }
            }
        }

        // Sales during the count: posted Sale movements of the same
        // product/store between session creation and the item posting.
        // They already reduced the expected quantity, so they are disclosed
        // separately and never added into the variance.
        var salesDuring = new Dictionary<Guid, (ExactRational Quantity, int Count, Guid UnitId)>();
        if (counted.Count > 0)
        {
            var productIds = counted.Select(x => x.Item.CatalogProductId).Distinct().ToArray();
            var earliest = counted.Min(x => x.Session.CreatedAtUtc);
            var latest = counted.Max(x => x.Item.CountedAtUtc);
            var saleMovements = await db.StockMovements.AsNoTracking()
                .Where(x => x.State == StockMovementState.Posted
                    && x.MovementType == StockMovementType.Sale
                    && productIds.Contains(x.CatalogProductId)
                    && x.EffectiveAtUtc >= earliest && x.EffectiveAtUtc <= latest)
                .Take(50_001).ToListAsync(ct);
            if (saleMovements.Count > 50_000)
                throw ExportLimit("حركات البيع أثناء الجرد أكبر من الحد الآمن. ضيّق الفترة.");
            var identityUnits = await db.StockIdentities.AsNoTracking()
                .Where(x => saleMovements.Select(m => m.StockIdentityId).Contains(x.Id))
                .Select(x => new { x.Id, x.UnitDefinitionId }).ToListAsync(ct);
            var unitByIdentity = identityUnits.ToDictionary(x => x.Id, x => x.UnitDefinitionId);
            foreach (var row in counted)
            {
                var during = saleMovements.Where(m => m.CatalogProductId == row.Item.CatalogProductId
                    && m.StoreLocationId == row.Session.StoreLocationId
                    && m.EffectiveAtUtc >= row.Session.CreatedAtUtc
                    && m.EffectiveAtUtc <= row.Item.CountedAtUtc).ToArray();
                if (during.Length == 0) continue;
                // Reference-unit conversion needs the approved packaging; the
                // count snapshot records it, but sale identity units may vary.
                // Sum only same-unit magnitudes and label the unit; mixed
                // units stay a count with per-unit detail in the text.
                var byUnit = during.GroupBy(m => unitByIdentity.GetValueOrDefault(m.StockIdentityId))
                    .Select(g => (UnitId: g.Key, Quantity: g.Aggregate(ExactRational.Zero,
                        (s, m) => s.Add(R13Abs(R13Exact(m.ExactQuantityNumerator, m.ExactQuantityDenominator, m.Quantity))))))
                    .ToArray();
                salesDuring[row.Item.Id] = (byUnit[0].Quantity, during.Length, byUnit[0].UnitId);
                if (byUnit.Length > 1)
                    salesDuring[row.Item.Id] = (byUnit.Aggregate(ExactRational.Zero, (s, x) => s.Add(x.Quantity)),
                        during.Length, Guid.Empty);
            }
        }

        var storeIds = counted.Select(x => x.Session.StoreLocationId).Distinct().ToArray();
        var stores = await db.StoreLocations.AsNoTracking()
            .Where(x => storeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var unitNames = await db.UnitDefinitions.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var itemCodes = await ItemCodesAsync(
            counted.Select(x => x.Item.CatalogProductId).Distinct().ToArray(), ct);
        var actorNames = await UserNamesAsync(counted.Select(x => (Guid?)x.Item.CountedByUserId), includeEmployee, ct);

        var rows = counted.Select(row =>
        {
            var expected = R13Exact(row.Item.BeforeExactNumerator, row.Item.BeforeExactDenominator);
            var countedQty = R13Exact(row.Item.AfterExactNumerator, row.Item.AfterExactDenominator);
            var variance = countedQty.Subtract(expected);
            var value = valueByItem.GetValueOrDefault(row.Item.Id);
            var valueStatus = !includeCost ? null
                : variance.IsZero ? "VerifiedZero"
                : !value.HasEvidence ? "Unavailable"
                : value.HasUnknown && value.Known == 0m ? "Unknown"
                : value.HasUnknown ? "Partial" : "Verified";
            var during = salesDuring.GetValueOrDefault(row.Item.Id);
            var duringText = during.Count == 0 ? "0"
                : during.UnitId == Guid.Empty
                    ? $"{QtyText(during.Quantity)} (وحدات مختلفة — راجع كارت الحركة)"
                    : $"{QtyText(during.Quantity)} {unitNames.GetValueOrDefault(during.UnitId, "وحدة")}";
            return new StocktakeVarianceRowDto(
                row.Item.Id, row.Session.Id, row.Session.Kind.ToString(),
                row.Session.Kind == StockCountKind.Full ? "جرد شامل" : "جرد عشوائي / جزئي",
                row.Session.Status.ToString(), SessionStatusLabelAr(row.Session.Status.ToString()),
                row.Item.CatalogProductId, row.Product.NameAr,
                itemCodes.GetValueOrDefault(row.Item.CatalogProductId),
                row.Session.StoreLocationId,
                stores.GetValueOrDefault(row.Session.StoreLocationId, "مخزن غير معروف"),
                ReferenceUnitName(row.Item.PackagingSnapshotJson),
                row.Item.CountedAtUtc,
                pharmacyCalendar.GetBusinessDate(row.Item.CountedAtUtc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                QtyText(expected), QtyText(countedQty), QtyText(variance),
                variance.IsNegative ? "shortage" : variance.IsZero ? "zero" : "overage",
                includeCost && (variance.IsZero || value.HasEvidence && (value.Known != 0m || !value.HasUnknown))
                    ? Fmt(variance.IsZero ? 0m : value.Known) : null,
                valueStatus, includeCost ? CostStatusLabelAr(valueStatus) : null,
                duringText, during.Count,
                linesByItem.GetValueOrDefault(row.Item.Id, []).Select(line =>
                {
                    var lineExpected = R13Exact(line.BeforeExactNumerator, line.BeforeExactDenominator);
                    var lineCounted = R13Exact(line.AfterExactNumerator, line.AfterExactDenominator);
                    var lineVariance = lineCounted.Subtract(lineExpected);
                    var lineValue = valueByLine.GetValueOrDefault(line.Id);
                    return new StocktakeVarianceLineDto(line.Id, line.BeforeExpiryDate, line.AfterExpiryDate,
                        line.BatchReference, QtyText(lineExpected), QtyText(lineCounted), QtyText(lineVariance),
                        ComponentsText(line.ComponentsJson),
                        includeCost && lineValue.HasEvidence && (lineValue.Known != 0m || !lineValue.HasUnknown)
                            ? Fmt(lineValue.Known) : null,
                        includeCost
                            ? CostStatusLabelAr(!lineValue.HasEvidence ? "Unavailable"
                                : lineValue.HasUnknown && lineValue.Known == 0m ? "Unknown"
                                : lineValue.HasUnknown ? "Partial" : "Verified")
                            : null);
                }).OrderBy(x => x.AfterExpiryDate ?? x.BeforeExpiryDate).ThenBy(x => x.LineId).ToArray(),
                includeEmployee ? row.Item.CountedByUserId : null,
                UserName(actorNames, row.Item.CountedByUserId, includeEmployee),
                $"/inventory/counts/{row.Session.Id}",
                $"/reports/stock-movements?productId={row.Item.CatalogProductId}&storeId={row.Session.StoreLocationId}");
        }).Where(row => request.Variance is null || row.VarianceKind == request.Variance).ToList();

        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var sorted = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "product" => descending
                ? rows.OrderByDescending(x => x.ProductNameAr, StringComparer.Ordinal).ThenByDescending(x => x.CountedAtUtc).ThenByDescending(x => x.ItemId).ToList()
                : rows.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.CountedAtUtc).ThenBy(x => x.ItemId).ToList(),
            "variance" => descending
                ? rows.OrderByDescending(x => R13Abs(R13ExactText(x.VarianceText))).ThenByDescending(x => x.ItemId).ToList()
                : rows.OrderBy(x => R13Abs(R13ExactText(x.VarianceText))).ThenBy(x => x.ItemId).ToList(),
            "counted" or null or "" => descending
                ? rows.OrderByDescending(x => x.CountedAtUtc).ThenByDescending(x => x.ItemId).ToList()
                : rows.OrderBy(x => x.CountedAtUtc).ThenBy(x => x.ItemId).ToList(),
            _ => throw InvalidField("sortBy", "ترتيب فروق الجرد غير معروف."),
        };

        // Sessions in scope: open-session age/completion and uncounted scope.
        var sessionIds = counted.Select(x => x.Session.Id).Distinct().ToArray();
        var sessionsQuery = db.StockCountSessions.AsNoTracking().AsQueryable();
        if (request.SessionId.HasValue) sessionsQuery = sessionsQuery.Where(x => x.Id == request.SessionId.Value);
        else if (request.StoreId.HasValue) sessionsQuery = sessionsQuery.Where(x => x.StoreLocationId == request.StoreId.Value);
        var sessions = await sessionsQuery
            .Where(x => sessionIds.Contains(x.Id)
                || (x.Status != StockCountSessionStatus.Posted && x.Status != StockCountSessionStatus.Cancelled
                    && x.CreatedAtUtc < untilUtc))
            .OrderByDescending(x => x.CreatedAtUtc).Take(200).ToListAsync(ct);
        var allSessionIds = sessions.Select(x => x.Id).ToArray();
        var scopeProducts = allSessionIds.Length == 0
            ? []
            : await db.StockCountScopeProducts.AsNoTracking()
                .Where(x => allSessionIds.Contains(x.StockCountSessionId)).ToListAsync(ct);
        var countedProducts = allSessionIds.Length == 0
            ? []
            : await db.StockCountItems.AsNoTracking()
                .Where(x => allSessionIds.Contains(x.StockCountSessionId)
                    && x.Status == StockCountItemStatus.Posted)
                .Select(x => new { x.StockCountSessionId, x.CatalogProductId }).Distinct().ToListAsync(ct);
        var sessionStores = await db.StoreLocations.AsNoTracking()
            .Where(x => sessions.Select(s => s.StoreLocationId).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var sessionSummaries = sessions.Select(session =>
        {
            var scope = scopeProducts.Where(x => x.StockCountSessionId == session.Id)
                .Select(x => x.CatalogProductId).Distinct().ToHashSet();
            var done = countedProducts.Where(x => x.StockCountSessionId == session.Id)
                .Select(x => x.CatalogProductId).Distinct().ToHashSet();
            var uncounted = scope.Count(x => !done.Contains(x));
            var isOpen = session.Status is not (StockCountSessionStatus.Posted or StockCountSessionStatus.Cancelled);
            return new StocktakeSessionSummaryDto(session.Id,
                session.Kind == StockCountKind.Full ? "جرد شامل" : "جرد عشوائي / جزئي",
                session.Status.ToString(), SessionStatusLabelAr(session.Status.ToString()),
                session.StoreLocationId, sessionStores.GetValueOrDefault(session.StoreLocationId, "مخزن غير معروف"),
                session.CreatedAtUtc,
                Math.Max(0, businessDate.DayNumber - pharmacyCalendar.GetBusinessDate(session.CreatedAtUtc).DayNumber),
                scope.Count, done.Count, uncounted,
                scope.Count == 0 ? null : Fmt(done.Count(x => scope.Contains(x)) * 100m / scope.Count),
                isOpen, $"/inventory/counts/{session.Id}");
        }).ToArray();

        ExactRational SumVariance(string kind) => rows.Where(x => x.VarianceKind == kind)
            .Aggregate(ExactRational.Zero, (s, x) => s.Add(R13ExactText(x.VarianceText)));
        var knownValueRows = rows.Where(x => x.KnownVarianceValueText is not null).ToArray();
        var totals = new StocktakeVariancesTotalsDto(
            rows.Count, rows.Select(x => x.ProductId).Distinct().Count(),
            rows.Select(x => x.SessionId).Distinct().Count(),
            rows.Count(x => x.VarianceKind == "shortage"),
            rows.Count(x => x.VarianceKind == "overage"),
            rows.Count(x => x.VarianceKind == "zero"),
            QtyText(R13Abs(SumVariance("shortage"))), QtyText(SumVariance("overage")),
            QtyText(rows.Aggregate(ExactRational.Zero, (s, x) => s.Add(R13ExactText(x.VarianceText)))),
            includeCost ? Fmt(knownValueRows.Where(x => x.VarianceKind == "shortage")
                .Sum(x => decimal.Parse(x.KnownVarianceValueText!, CultureInfo.InvariantCulture))) : null,
            includeCost ? Fmt(knownValueRows.Where(x => x.VarianceKind == "overage")
                .Sum(x => decimal.Parse(x.KnownVarianceValueText!, CultureInfo.InvariantCulture))) : null,
            includeCost ? Fmt(knownValueRows.Sum(x =>
                decimal.Parse(x.KnownVarianceValueText!, CultureInfo.InvariantCulture))) : null,
            includeCost ? knownValueRows.Length : null,
            includeCost ? rows.Count - knownValueRows.Length : null,
            string.Join(" · ", salesDuring.Values.GroupBy(x => x.UnitId)
                .Select(g => $"{QtyText(g.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(x.Quantity)))} {(g.Key == Guid.Empty ? "وحدات مختلفة" : unitNames.GetValueOrDefault(g.Key, "وحدة"))}")),
            sessionSummaries.Sum(x => x.UncountedProductCount),
            sessionSummaries.Count(x => x.IsOpen));

        return new StocktakeVariancesResponse(from, to, pharmacyCalendar.TimeZoneId, businessDate,
            R13PageItems(sorted, request.Page, request.PageSize),
            request.Page, request.PageSize, sorted.Count, totals, sessionSummaries,
            includeCost, includeEmployee, clock.UtcNow);
    }

    private static ExactRational R13ExactText(string text)
    {
        if (text.Contains('/'))
        {
            var parts = text.Split('/');
            return R13Exact(parts[0], parts[1]);
        }
        return ExactRational.TryParseDecimal(text, out var value) ? value : ExactRational.Zero;
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        StocktakeExportRowsAsync(StocktakeVariancesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var report = await StocktakeVariancesAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        if (report.TotalCount > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفترة أو الفلاتر.");
        var rows = new List<StocktakeVarianceRowDto>(report.Items);
        for (var page = 2; rows.Count < report.TotalCount; page++)
            rows.AddRange((await StocktakeVariancesAsync(request with { Page = page, PageSize = 100 }, permissions, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var headers = new[] { "وقت الجرد", "تاريخ العمل", "الصنف", "كود الصنف", "المخزن", "نوع الجلسة", "حالة الجلسة", "الوحدة المرجعية", "المتوقع (سيستم)", "المعدود فعليًا", "فرق الجرد", "سطور الصلاحية/التشغيلة", "بيع أثناء الجرد (منفصل عن الفرق)", "قيمة فرق معروفة (ج.م)", "حالة قيمة الفرق", "الموظف" };
        string[] Cells(StocktakeVarianceRowDto row) =>
        [
            row.CountedAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), row.BusinessDate,
            row.ProductNameAr, row.ItemCode ?? "غير مسجل", row.StoreNameAr, row.SessionKindLabelAr,
            row.SessionStatusLabelAr, row.ReferenceUnitNameAr, row.ExpectedText, row.CountedText,
            row.VarianceText,
            string.Join(" | ", row.Lines.Select(line =>
                $"{line.AfterExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? line.BeforeExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "بدون تاريخ"}"
                + $"{(line.BatchReference is null ? "" : $" تشغيلة {line.BatchReference}")}: متوقع {line.ExpectedText} ← معدود {line.CountedText} ({line.ComponentsText}) فرق {line.VarianceText}")),
            row.SalesDuringCountText,
            report.IncludeCost ? row.KnownVarianceValueText ?? "غير محسومة" : "محجوب بالصلاحية",
            report.IncludeCost ? row.VarianceValueStatusLabelAr ?? "غير محسومة" : "محجوب بالصلاحية",
            IdentityCell(row.CountedByName, report.IncludeEmployee, "غير مسجل"),
        ];
        var totalsRow = new[]
        {
            "الإجمالي (كامل الفلتر)", "", $"{report.Totals.ItemCount} بند جرد", "", "", "", "", "",
            "", "", $"عجز {report.Totals.ShortageQuantityText} · زيادة {report.Totals.OverageQuantityText} · صافي {report.Totals.NetVarianceText} (وحدة مرجعية لكل صنف)",
            "", report.Totals.SalesDuringCountText,
            report.IncludeCost ? report.Totals.KnownNetVarianceValueText ?? "غير محسومة" : "محجوب بالصلاحية",
            report.IncludeCost ? $"معروفة {report.Totals.KnownValueItemCount} · غير محسومة {report.Totals.UnknownValueItemCount}" : "محجوب بالصلاحية",
            "",
        };
        var filters = FilterSummary(("صنف محدد", request.ProductId), ("مخزن محدد", request.StoreId),
            ("جلسة محددة", request.SessionId), ("موظف محدد", request.EmployeeUserId),
            ("حالة البند", request.Status), ("اتجاه الفرق", request.Variance), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "counted"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totalsRow,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})", filters, report.TotalCount);
    }

    public async Task<string> ExportStocktakeVariancesCsvAsync(
        StocktakeVariancesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await StocktakeExportRowsAsync(request, permissions, ct);
        return R9Csv("فروق الجرد", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportStocktakeVariancesPdfAsync(
        StocktakeVariancesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await StocktakeExportRowsAsync(request, permissions, ct);
        return R9Pdf("فروق الجرد", period, filters, total, headers, rows, totals,
            "المتوقع لحظة ترحيل الجرد؛ البيع أثناء الجرد منفصل عن الفرق؛ تصحيح الجرد مش هالك");
    }
}
