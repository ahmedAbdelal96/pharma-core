using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

/// <summary>
/// R11 purchases analysis / orders / returns / price comparison (§11).
/// Invoice value is each posted GrandTotal once by supplier invoice date;
/// partial receipts never repeat it. Received value is the immutable
/// receipt-line cost snapshot; unknown cost stays unknown. Quantities stay
/// per exact unit; price comparison never mixes units or packaging.
/// </summary>
public sealed partial class PurchasesReportingReader
{
    private sealed record LineEconomics(
        PurchaseLine Line, decimal AllocatedDiscount, decimal AllocatedCharges,
        decimal AllocatedValue, decimal? ListValue, decimal? LineDiscount,
        decimal? EffectiveUnitCost);

    private static Dictionary<Guid, LineEconomics> EconomicsByLine(
        IReadOnlyList<PurchaseDocument> documents, IReadOnlyList<PurchaseLine> lines)
    {
        var result = new Dictionary<Guid, LineEconomics>();
        var linesByDocument = lines.GroupBy(x => x.PurchaseDocumentId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.LineNumber).ThenBy(x => x.Id).ToList());
        foreach (var document in documents)
        {
            var documentLines = linesByDocument.GetValueOrDefault(document.Id) ?? [];
            decimal allocatedDiscountSoFar = 0m, allocatedChargesSoFar = 0m;
            for (var i = 0; i < documentLines.Count; i++)
            {
                var line = documentLines[i];
                var last = i == documentLines.Count - 1;
                var discount = document.DiscountTotal == 0m || document.Subtotal == 0m ? 0m
                    : last ? document.DiscountTotal - allocatedDiscountSoFar
                    : Math.Round(document.DiscountTotal * line.LineTotal / document.Subtotal, 6, MidpointRounding.AwayFromZero);
                var charges = document.ChargesTotal == 0m || document.Subtotal == 0m ? 0m
                    : last ? document.ChargesTotal - allocatedChargesSoFar
                    : Math.Round(document.ChargesTotal * line.LineTotal / document.Subtotal, 6, MidpointRounding.AwayFromZero);
                allocatedDiscountSoFar += discount;
                allocatedChargesSoFar += charges;
                var allocatedValue = line.LineTotal - discount + charges;
                var paidQty = Qty(line.QuantityText);
                var bonusQty = Qty(line.BonusQuantityText);
                decimal? listValue = null, lineDiscount = null;
                if (line.PublicPrice.HasValue && paidQty.TryToDecimal(out var paidDecimal))
                {
                    listValue = Math.Round(line.PublicPrice.Value * paidDecimal, 4, MidpointRounding.AwayFromZero);
                    lineDiscount = listValue.Value - line.LineTotal;
                }
                decimal? effective = null;
                var totalQty = paidQty.Add(bonusQty);
                if (totalQty.TryToDecimal(out var totalDecimal) && totalDecimal > 0m)
                    effective = Math.Round(allocatedValue / totalDecimal, 6, MidpointRounding.AwayFromZero);
                result[line.Id] = new LineEconomics(line, discount, charges, allocatedValue,
                    listValue, lineDiscount, effective);
            }
        }
        return result;
    }

    private sealed record ReceiptLineFact(
        Guid ReceiptId, Guid PurchaseDocumentId, Guid PurchaseLineId, Guid ProductId,
        Guid UnitId, string QuantityText, string? BonusQuantityText, decimal? CostAmount,
        DateTimeOffset? PostedAtUtc);

    private async Task<List<ReceiptLineFact>> ReceiptFactsAsync(
        IReadOnlyCollection<Guid> documentIds, CancellationToken ct)
    {
        if (documentIds.Count == 0) return [];
        var ids = documentIds.ToArray();
        return await (from line in db.GoodsReceiptLines.AsNoTracking()
                      join receipt in db.GoodsReceipts.AsNoTracking() on line.GoodsReceiptId equals receipt.Id
                      join purchaseLine in db.PurchaseLines.AsNoTracking() on line.PurchaseLineId equals purchaseLine.Id
                      where ids.Contains(receipt.PurchaseDocumentId) && receipt.Status == GoodsReceiptStatus.Posted
                      select new ReceiptLineFact(receipt.Id, receipt.PurchaseDocumentId, line.PurchaseLineId,
                          purchaseLine.CatalogProductId, line.UnitDefinitionId, line.QuantityText,
                          line.BonusQuantityText, line.CostAmount, receipt.PostedAtUtc)).ToListAsync(ct);
    }

    private static (decimal BonusValue, int BonusUnknown) BonusValueOf(IEnumerable<ReceiptLineFact> lines)
    {
        var value = 0m;
        var unknown = 0;
        foreach (var line in lines.Where(x => !Qty(x.BonusQuantityText).IsZero))
        {
            var paid = Qty(line.QuantityText);
            var bonus = Qty(line.BonusQuantityText);
            if (line.CostAmount.HasValue && paid.Add(bonus).TryToDecimal(out var totalQty) && totalQty > 0m
                && bonus.TryToDecimal(out var bonusQty))
                value += Math.Round(line.CostAmount.Value * bonusQty / totalQty, 4, MidpointRounding.AwayFromZero);
            else unknown++;
        }
        return (value, unknown);
    }

    // ---------- Purchases analysis ----------

    public async Task<PurchasesAnalysisResult> ReadPurchasesAnalysisAsync(PurchasesAnalysisQuery query, CancellationToken ct = default)
    {
        var groupBy = string.IsNullOrWhiteSpace(query.GroupBy) ? "invoice" : query.GroupBy.Trim().ToLowerInvariant();
        if (groupBy is not ("invoice" or "supplier" or "item" or "employee" or "store" or "status" or "payment"))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["groupBy"] = ["تجميع تحليل المشتريات غير مدعوم."] });
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection,
            groupBy == "invoice" ? "invoicedate" : "value",
            ["invoicedate", "value", "paid", "receivedvalue", "label", "invoicecount"]);
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var statusFilter = string.IsNullOrWhiteSpace(query.Status) ? "Posted" : query.Status.Trim();
            var documentsQuery = db.PurchaseDocuments.AsNoTracking()
                .Where(x => x.InvoiceDate >= query.From && x.InvoiceDate <= query.To);
            if (!statusFilter.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                if (!Enum.TryParse<PurchaseDocumentStatus>(statusFilter, true, out var status))
                    throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة فاتورة الشراء غير صالحة."] });
                documentsQuery = documentsQuery.Where(x => x.Status == status);
            }
            if (query.SupplierId.HasValue) documentsQuery = documentsQuery.Where(x => x.SupplierId == query.SupplierId.Value);
            if (query.StoreId.HasValue) documentsQuery = documentsQuery.Where(x => x.StoreLocationId == query.StoreId.Value);
            if (!string.IsNullOrWhiteSpace(query.PaymentMode))
            {
                var mode = query.PaymentMode.Trim();
                documentsQuery = documentsQuery.Where(x => x.PaymentMode == mode);
            }
            if (query.EmployeeUserId.HasValue)
                documentsQuery = documentsQuery.Where(x =>
                    (x.PostedByUserId ?? x.CreatedByUserId) == query.EmployeeUserId.Value);
            var documents = await documentsQuery.ToListAsync(ct);
            var documentIds = documents.Select(x => x.Id).ToArray();
            var lines = documentIds.Length == 0 ? [] : await db.PurchaseLines.AsNoTracking()
                .Where(x => documentIds.Contains(x.PurchaseDocumentId)).ToListAsync(ct);
            if (query.ProductId.HasValue)
            {
                var matching = lines.Where(x => x.CatalogProductId == query.ProductId.Value)
                    .Select(x => x.PurchaseDocumentId).ToHashSet();
                documents = documents.Where(x => matching.Contains(x.Id)).ToList();
                documentIds = documents.Select(x => x.Id).ToArray();
                // Item grain shows the product's lines; other grains keep the
                // whole matching invoices (dictionary §11).
                lines = groupBy == "item"
                    ? lines.Where(x => x.CatalogProductId == query.ProductId.Value).ToList()
                    : lines.Where(x => documentIds.Contains(x.PurchaseDocumentId)).ToList();
            }
            var suppliers = await db.Suppliers.AsNoTracking()
                .Where(x => documents.Select(d => d.SupplierId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
            var stores = await db.StoreLocations.AsNoTracking()
                .Where(x => documents.Select(d => d.StoreLocationId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var products = await db.CatalogProducts.AsNoTracking()
                .Where(x => lines.Select(l => l.CatalogProductId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var unitNames = await UnitNamesAsync(lines.Select(x => x.UnitDefinitionId), ct);
            var userNames = await UserNamesAsync(documents.Select(x => x.PostedByUserId ?? x.CreatedByUserId), ct);

            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                var productDocIds = lines
                    .Where(x => products.GetValueOrDefault(x.CatalogProductId, "")
                        .Contains(search, StringComparison.OrdinalIgnoreCase))
                    .Select(x => x.PurchaseDocumentId).ToHashSet();
                documents = documents.Where(x =>
                    x.InvoiceNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (x.SupplierInvoiceNumber?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (suppliers.GetValueOrDefault(x.SupplierId)?.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (suppliers.GetValueOrDefault(x.SupplierId)?.Code.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || productDocIds.Contains(x.Id)).ToList();
                documentIds = documents.Select(x => x.Id).ToArray();
                lines = lines.Where(x => documentIds.Contains(x.PurchaseDocumentId)).ToList();
            }

            var economics = EconomicsByLine(documents, lines);
            var receipts = await ReceiptFactsAsync(documentIds, ct);
            var receiptUnitNames = await UnitNamesAsync(receipts.Select(x => x.UnitId), ct);
            foreach (var pair in receiptUnitNames) unitNames[pair.Key] = pair.Value;

            var payables = await db.SupplierPayables.AsNoTracking()
                .Where(x => documentIds.Select(id => id.ToString()).Contains(x.SourceDocumentId)
                    || documentIds.Any(id => x.SourceDocumentId.StartsWith(id.ToString() + ":edit:")))
                .ToListAsync(ct);
            decimal? PayableRemaining(PurchaseDocument document)
            {
                if (document.Status != PurchaseDocumentStatus.Posted) return null;
                var rows = payables.Where(x => x.SourceDocumentId == document.Id.ToString()
                    || x.SourceDocumentId.StartsWith(document.Id.ToString() + ":edit:", StringComparison.Ordinal)).ToArray();
                return rows.Length == 0 ? null : rows.Sum(x => x.OutstandingAmount);
            }

            var today = TodayBusinessDate;
            PurchaseAnalysisRow BuildRow(
                string key, string label, IReadOnlyList<PurchaseDocument> docs,
                IReadOnlyList<PurchaseLine> rowLines, IReadOnlyList<ReceiptLineFact> rowReceipts,
                PurchaseDocument? single, bool itemGrain)
            {
                var rowEconomics = rowLines.Select(x => economics[x.Id]).ToArray();
                var listKnown = rowEconomics.Where(x => x.ListValue.HasValue).ToArray();
                var (bonusValue, bonusUnknown) = BonusValueOf(rowReceipts);
                var employeeId = single is null ? null : single.PostedByUserId ?? single.CreatedByUserId;
                return new PurchaseAnalysisRow(
                    key, single?.Id, label, single?.InvoiceNumber, single?.SupplierInvoiceNumber,
                    single?.SupplierId,
                    single is null ? null : suppliers.GetValueOrDefault(single.SupplierId)?.NameAr,
                    single is null ? null : suppliers.GetValueOrDefault(single.SupplierId)?.Code,
                    single?.StoreLocationId,
                    single is null ? null : stores.GetValueOrDefault(single.StoreLocationId),
                    employeeId,
                    employeeId.HasValue ? userNames.GetValueOrDefault(employeeId.Value) : null,
                    single?.InvoiceDate, single?.PostedAtUtc,
                    single?.Status.ToString() ?? groupBy, single?.PaymentMode,
                    docs.Count, rowLines.Count,
                    listKnown.Length == 0 ? null : listKnown.Sum(x => x.ListValue!.Value),
                    rowEconomics.Count(x => !x.ListValue.HasValue),
                    listKnown.Length == 0 ? null : listKnown.Sum(x => x.LineDiscount!.Value),
                    itemGrain ? rowEconomics.Sum(x => x.AllocatedDiscount) : docs.Sum(x => x.DiscountTotal),
                    itemGrain ? rowEconomics.Sum(x => x.AllocatedCharges) : docs.Sum(x => x.ChargesTotal),
                    itemGrain ? rowEconomics.Sum(x => x.AllocatedValue) : docs.Sum(x => x.GrandTotal),
                    itemGrain ? null : docs.Sum(x => x.PaidAmount),
                    itemGrain ? null : docs.All(x => PayableRemaining(x).HasValue)
                        ? docs.Sum(x => PayableRemaining(x)!.Value) : null,
                    rowReceipts.Select(x => x.ReceiptId).Distinct().Count(),
                    rowReceipts.Where(x => x.CostAmount.HasValue).Sum(x => x.CostAmount!.Value),
                    rowReceipts.Count(x => !x.CostAmount.HasValue),
                    UnitQuantities(rowReceipts.Select(x => (x.UnitId,
                        unitNames.GetValueOrDefault(x.UnitId, "وحدة غير متاحة"), Qty(x.QuantityText)))),
                    UnitQuantities(rowReceipts.Where(x => !Qty(x.BonusQuantityText).IsZero)
                        .Select(x => (x.UnitId, unitNames.GetValueOrDefault(x.UnitId, "وحدة غير متاحة"),
                            Qty(x.BonusQuantityText)))),
                    bonusValue, bonusUnknown,
                    single is null || single.Status == PurchaseDocumentStatus.Posted ? null
                        : Math.Max(0, today.DayNumber - Calendar.GetBusinessDate(single.HeldAtUtc ?? single.UpdatedAtUtc).DayNumber));
            }

            var linesByDocument = lines.GroupBy(x => x.PurchaseDocumentId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var receiptsByDocument = receipts.GroupBy(x => x.PurchaseDocumentId)
                .ToDictionary(g => g.Key, g => g.ToList());
            List<PurchaseAnalysisRow> rows;
            if (groupBy == "invoice")
            {
                rows = documents.Select(document => BuildRow(document.Id.ToString(),
                    $"فاتورة {document.InvoiceNumber}", [document],
                    linesByDocument.GetValueOrDefault(document.Id) ?? [],
                    receiptsByDocument.GetValueOrDefault(document.Id) ?? [],
                    document, itemGrain: false)).ToList();
            }
            else if (groupBy == "item")
            {
                rows = lines.GroupBy(x => (x.CatalogProductId, x.UnitDefinitionId))
                    .Select(group =>
                    {
                        var docs = documents.Where(d => group.Any(l => l.PurchaseDocumentId == d.Id)).ToList();
                        var lineIds = group.Select(l => l.Id).ToHashSet();
                        return BuildRow($"{group.Key.CatalogProductId:N}|{group.Key.UnitDefinitionId:N}",
                            $"{products.GetValueOrDefault(group.Key.CatalogProductId, "صنف غير متاح")} — {unitNames.GetValueOrDefault(group.Key.UnitDefinitionId, "وحدة غير متاحة")}",
                            docs, group.ToList(),
                            receipts.Where(r => lineIds.Contains(r.PurchaseLineId)).ToList(),
                            null, itemGrain: true);
                    }).ToList();
            }
            else
            {
                Func<PurchaseDocument, (string Key, string Label)> groupKey = groupBy switch
                {
                    "supplier" => d => (d.SupplierId.ToString(),
                        suppliers.GetValueOrDefault(d.SupplierId)?.NameAr ?? "مورد غير متاح"),
                    "employee" => d =>
                    {
                        var id = d.PostedByUserId ?? d.CreatedByUserId;
                        return (id?.ToString() ?? "unknown",
                            id.HasValue ? userNames.GetValueOrDefault(id.Value, "موظف غير متاح") : "موظف غير مسجل");
                    },
                    "store" => d => (d.StoreLocationId.ToString(),
                        stores.GetValueOrDefault(d.StoreLocationId, "مخزن غير متاح")),
                    "status" => d => (d.Status.ToString(), d.Status.ToString()),
                    _ => d => (d.PaymentMode, d.PaymentMode),
                };
                rows = documents.GroupBy(d => groupKey(d))
                    .Select(group =>
                    {
                        var docs = group.ToList();
                        var docIds = docs.Select(d => d.Id).ToHashSet();
                        return BuildRow(group.Key.Key, group.Key.Label, docs,
                            lines.Where(l => docIds.Contains(l.PurchaseDocumentId)).ToList(),
                            receipts.Where(r => docIds.Contains(r.PurchaseDocumentId)).ToList(),
                            null, itemGrain: false);
                    }).ToList();
            }

            IOrderedEnumerable<PurchaseAnalysisRow> ordered = sort switch
            {
                "value" => descending ? rows.OrderByDescending(x => x.Value) : rows.OrderBy(x => x.Value),
                "paid" => descending ? rows.OrderByDescending(x => x.PaidAmount ?? -1m) : rows.OrderBy(x => x.PaidAmount ?? decimal.MaxValue),
                "receivedvalue" => descending ? rows.OrderByDescending(x => x.ReceivedValueKnown) : rows.OrderBy(x => x.ReceivedValueKnown),
                "label" => descending ? rows.OrderByDescending(x => x.LabelAr) : rows.OrderBy(x => x.LabelAr),
                "invoicecount" => descending ? rows.OrderByDescending(x => x.InvoiceCount) : rows.OrderBy(x => x.InvoiceCount),
                _ => descending
                    ? rows.OrderByDescending(x => x.InvoiceDate ?? DateOnly.MinValue)
                        .ThenByDescending(x => x.PostedAtUtc ?? DateTimeOffset.MinValue)
                    : rows.OrderBy(x => x.InvoiceDate ?? DateOnly.MaxValue)
                        .ThenBy(x => x.PostedAtUtc ?? DateTimeOffset.MaxValue),
            };
            var sorted = ordered.ThenBy(x => x.LabelAr, StringComparer.Ordinal)
                .ThenBy(x => x.Key, StringComparer.Ordinal).ToList();

            var allEconomics = lines.Select(x => economics[x.Id]).ToArray();
            var listKnownAll = allEconomics.Where(x => x.ListValue.HasValue).ToArray();
            var (totalBonusValue, totalBonusUnknown) = BonusValueOf(receipts);
            var totals = new PurchasesAnalysisTotals(
                documents.Count, lines.Count,
                listKnownAll.Length == 0 ? null : listKnownAll.Sum(x => x.ListValue!.Value),
                allEconomics.Count(x => !x.ListValue.HasValue),
                listKnownAll.Length == 0 ? null : listKnownAll.Sum(x => x.LineDiscount!.Value),
                listKnownAll.Length == 0 || listKnownAll.Sum(x => x.ListValue!.Value) == 0m ? null
                    : Math.Round(listKnownAll.Sum(x => x.LineDiscount!.Value)
                        / listKnownAll.Sum(x => x.ListValue!.Value) * 100m, 2),
                groupBy == "item" ? allEconomics.Sum(x => x.AllocatedDiscount) : documents.Sum(x => x.DiscountTotal),
                groupBy == "item" ? allEconomics.Sum(x => x.AllocatedCharges) : documents.Sum(x => x.ChargesTotal),
                groupBy == "item" ? allEconomics.Sum(x => x.AllocatedValue) : documents.Sum(x => x.GrandTotal),
                documents.Sum(x => x.PaidAmount),
                documents.All(x => PayableRemaining(x).HasValue)
                    ? documents.Sum(x => PayableRemaining(x)!.Value) : null,
                receipts.Select(x => x.ReceiptId).Distinct().Count(),
                receipts.Where(x => x.CostAmount.HasValue).Sum(x => x.CostAmount!.Value),
                receipts.Count(x => !x.CostAmount.HasValue),
                UnitQuantities(receipts.Select(x => (x.UnitId,
                    unitNames.GetValueOrDefault(x.UnitId, "وحدة غير متاحة"), Qty(x.QuantityText)))),
                UnitQuantities(receipts.Where(x => !Qty(x.BonusQuantityText).IsZero)
                    .Select(x => (x.UnitId, unitNames.GetValueOrDefault(x.UnitId, "وحدة غير متاحة"),
                        Qty(x.BonusQuantityText)))),
                totalBonusValue, totalBonusUnknown,
                documents.Count(x => x.PaymentMode == "Cash"),
                documents.Where(x => x.PaymentMode == "Cash").Sum(x => x.GrandTotal),
                documents.Count(x => x.PaymentMode == "Credit"),
                documents.Where(x => x.PaymentMode == "Credit").Sum(x => x.GrandTotal),
                documents.Count(x => x.PaymentMode == "Partial"),
                documents.Where(x => x.PaymentMode == "Partial").Sum(x => x.GrandTotal));

            var heldQuery = db.PurchaseDocuments.AsNoTracking()
                .Where(x => x.Status == PurchaseDocumentStatus.Held || x.Status == PurchaseDocumentStatus.PostingFailed);
            if (query.SupplierId.HasValue) heldQuery = heldQuery.Where(x => x.SupplierId == query.SupplierId.Value);
            if (query.StoreId.HasValue) heldQuery = heldQuery.Where(x => x.StoreLocationId == query.StoreId.Value);
            var heldDocs = await heldQuery.ToListAsync(ct);
            int? OldestAge(IEnumerable<PurchaseDocument> docs)
            {
                var ages = docs.Select(x => Math.Max(0,
                    today.DayNumber - Calendar.GetBusinessDate(x.HeldAtUtc ?? x.UpdatedAtUtc).DayNumber)).ToArray();
                return ages.Length == 0 ? null : ages.Max();
            }
            var held = new PurchasesHeldSummary(
                heldDocs.Count(x => x.Status == PurchaseDocumentStatus.Held),
                heldDocs.Where(x => x.Status == PurchaseDocumentStatus.Held).Sum(x => x.GrandTotal),
                OldestAge(heldDocs.Where(x => x.Status == PurchaseDocumentStatus.Held)),
                heldDocs.Count(x => x.Status == PurchaseDocumentStatus.PostingFailed),
                OldestAge(heldDocs.Where(x => x.Status == PurchaseDocumentStatus.PostingFailed)));

            var page = Math.Max(1, query.Page);
            return new PurchasesAnalysisResult(groupBy,
                groupBy == "item"
                    ? "صافي تكلفة سطور الصنف الموزعة بعد خصم ومصاريف الفاتورة"
                    : statusFilter.Equals("Posted", StringComparison.OrdinalIgnoreCase)
                        ? "قيمة فواتير الشراء المرحلة بتاريخ الفاتورة (كل فاتورة مرة واحدة)"
                        : statusFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
                            ? "قيمة فواتير الشراء بكل الحالات بتاريخ الفاتورة — المعلقة وفاشلة الترحيل مش مشتريات مرحلة ولا تدخل أرصدة الموردين"
                            : "قيمة فواتير الشراء بالحالة المختارة بتاريخ الفاتورة — مش مشتريات مرحلة ولا تدخل أرصدة الموردين",
                sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
                page, query.PageSize, sorted.Count, totals, held);
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }

    // ---------- Purchase orders ----------

    public async Task<PurchaseOrdersReportResult> ReadPurchaseOrdersReportAsync(PurchaseOrdersReportQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection, "created",
            ["created", "expectedvalue", "fulfillment", "age", "supplier"]);
        var fromUtc = Calendar.GetStartOfBusinessDateUtc(query.From);
        var toUtc = Calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var ordersQuery = db.PurchaseOrders.AsNoTracking()
                .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toUtc);
            if (query.SupplierId.HasValue) ordersQuery = ordersQuery.Where(x => x.SupplierId == query.SupplierId.Value);
            if (query.StoreId.HasValue) ordersQuery = ordersQuery.Where(x => x.StoreLocationId == query.StoreId.Value);
            if (!string.IsNullOrWhiteSpace(query.Status) && query.Status != "all")
            {
                if (!Enum.TryParse<PurchaseOrderStatus>(query.Status.Trim(), true, out var status))
                    throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة طلبية الشراء غير صالحة."] });
                ordersQuery = ordersQuery.Where(x => x.Status == status);
            }
            var orders = await ordersQuery.ToListAsync(ct);
            var orderIds = orders.Select(x => x.Id).ToArray();
            var lines = orderIds.Length == 0 ? [] : await db.PurchaseOrderLines.AsNoTracking()
                .Where(x => orderIds.Contains(x.PurchaseOrderId)).ToListAsync(ct);
            var lineIds = lines.Select(x => x.Id).ToArray();
            var allocations = lineIds.Length == 0 ? [] : await db.PurchaseOrderAllocations.AsNoTracking()
                .Where(x => lineIds.Contains(x.PurchaseOrderLineId)).ToListAsync(ct);
            var suppliers = await db.Suppliers.AsNoTracking()
                .Where(x => orders.Select(o => o.SupplierId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            var stores = await db.StoreLocations.AsNoTracking()
                .Where(x => orders.Select(o => o.StoreLocationId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var products = await db.CatalogProducts.AsNoTracking()
                .Where(x => lines.Select(l => l.CatalogProductId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var unitNames = await UnitNamesAsync(lines.Select(x => x.UnitDefinitionId), ct);

            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                var productOrderIds = lines
                    .Where(x => products.GetValueOrDefault(x.CatalogProductId, "")
                        .Contains(search, StringComparison.OrdinalIgnoreCase))
                    .Select(x => x.PurchaseOrderId).ToHashSet();
                orders = orders.Where(x =>
                    x.OrderNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (suppliers.GetValueOrDefault(x.SupplierId)?.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || productOrderIds.Contains(x.Id)).ToList();
            }

            static ExactRational Rational(string numerator, string denominator)
                => System.Numerics.BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
                    && System.Numerics.BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var d)
                    && ExactRational.TryCreate(n, d, out var value) ? value : ExactRational.Zero;

            var today = TodayBusinessDate;
            var rows = orders.Select(order =>
            {
                var orderLines = lines.Where(x => x.PurchaseOrderId == order.Id)
                    .OrderBy(x => x.LineNumber).ThenBy(x => x.Id).Select(line =>
                    {
                        var ordered = Rational(line.OrderedNumerator, line.OrderedDenominator);
                        var lineAllocations = allocations.Where(x => x.PurchaseOrderLineId == line.Id).ToArray();
                        var reserved = lineAllocations.Where(x => x.Status == PurchaseOrderAllocationStatus.Reserved)
                            .Aggregate(ExactRational.Zero, (sum, x) => sum.Add(Rational(x.QuantityNumerator, x.QuantityDenominator)));
                        var received = lineAllocations.Where(x => x.Status == PurchaseOrderAllocationStatus.Posted)
                            .Aggregate(ExactRational.Zero, (sum, x) => sum.Add(Rational(x.QuantityNumerator, x.QuantityDenominator)));
                        var remaining = ordered.Subtract(reserved).Subtract(received);
                        if (remaining.IsNegative) remaining = ExactRational.Zero;
                        decimal? expectedUnit = line.ExpectedPublicPrice.HasValue && line.ExpectedDiscountPercent.HasValue
                            ? line.ExpectedPublicPrice.Value * (1m - line.ExpectedDiscountPercent.Value / 100m)
                            : null;
                        decimal? Value(ExactRational qty) => expectedUnit.HasValue && qty.TryToDecimal(out var qtyDecimal)
                            ? Math.Round(expectedUnit.Value * qtyDecimal, 4, MidpointRounding.AwayFromZero) : null;
                        return new PurchaseOrderReportLine(line.Id, line.LineNumber, line.CatalogProductId,
                            products.GetValueOrDefault(line.CatalogProductId, "صنف غير متاح"),
                            line.UnitDefinitionId, unitNames.GetValueOrDefault(line.UnitDefinitionId, "وحدة غير متاحة"),
                            QtyText(ordered), QtyText(reserved), QtyText(received), QtyText(remaining),
                            line.ExpectedPublicPrice, line.ExpectedDiscountPercent,
                            Value(ordered), Value(received), Value(remaining),
                            line.SupplierProductCode);
                    }).ToArray();
                var known = orderLines.Where(x => x.ExpectedValue.HasValue).ToArray();
                decimal? expected = known.Length == 0 ? null : known.Sum(x => x.ExpectedValue!.Value);
                decimal? receivedValue = known.Length == 0 ? null : known.Sum(x => x.ReceivedExpectedValue ?? 0m);
                return new PurchaseOrderReportRow(order.Id, order.OrderNumber, order.SupplierId,
                    suppliers.GetValueOrDefault(order.SupplierId)?.NameAr ?? "مورد غير متاح",
                    suppliers.GetValueOrDefault(order.SupplierId)?.Code ?? "",
                    order.StoreLocationId, stores.GetValueOrDefault(order.StoreLocationId, "مخزن غير متاح"),
                    order.Status.ToString(), order.CreatedAtUtc, order.SentAtUtc, order.ClosedAtUtc,
                    Math.Max(0, today.DayNumber - Calendar.GetBusinessDate(order.CreatedAtUtc).DayNumber),
                    orderLines.Length,
                    orderLines.Count(x => Qty(x.RemainingText).IsZero && !Qty(x.OrderedText).IsZero),
                    expected, orderLines.Count(x => !x.ExpectedValue.HasValue),
                    receivedValue,
                    known.Length == 0 ? null : known.Sum(x => x.RemainingExpectedValue ?? 0m),
                    expected is > 0m && receivedValue.HasValue
                        ? Math.Round(receivedValue.Value / expected.Value * 100m, 2) : null,
                    order.CancelReason ?? order.CloseShortReason, orderLines);
            }).ToList();

            IOrderedEnumerable<PurchaseOrderReportRow> orderedRows = sort switch
            {
                "expectedvalue" => descending ? rows.OrderByDescending(x => x.ExpectedValueKnown ?? -1m) : rows.OrderBy(x => x.ExpectedValueKnown ?? decimal.MaxValue),
                "fulfillment" => descending ? rows.OrderByDescending(x => x.FulfillmentPercent ?? -1m) : rows.OrderBy(x => x.FulfillmentPercent ?? decimal.MaxValue),
                "age" => descending ? rows.OrderByDescending(x => x.AgeDays) : rows.OrderBy(x => x.AgeDays),
                "supplier" => descending ? rows.OrderByDescending(x => x.SupplierNameAr) : rows.OrderBy(x => x.SupplierNameAr),
                _ => descending ? rows.OrderByDescending(x => x.CreatedAtUtc) : rows.OrderBy(x => x.CreatedAtUtc),
            };
            var sorted = orderedRows.ThenByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToList();
            var knownRows = rows.Where(x => x.ExpectedValueKnown.HasValue).ToArray();
            var totals = new PurchaseOrdersTotals(
                rows.Count,
                rows.Count(x => x.Status == "Draft"), rows.Count(x => x.Status == "Open"),
                rows.Count(x => x.Status == "PartiallyReceived"), rows.Count(x => x.Status == "Completed"),
                rows.Count(x => x.Status == "Cancelled"), rows.Count(x => x.Status == "ClosedShort"),
                knownRows.Length == 0 ? null : knownRows.Sum(x => x.ExpectedValueKnown!.Value),
                rows.Sum(x => x.ExpectedUnknownLines),
                knownRows.Length == 0 ? null : knownRows.Sum(x => x.ReceivedExpectedValueKnown ?? 0m),
                knownRows.Length == 0 ? null : knownRows.Sum(x => x.RemainingExpectedValueKnown ?? 0m),
                knownRows.Length == 0 || knownRows.Sum(x => x.ExpectedValueKnown!.Value) == 0m ? null
                    : Math.Round(knownRows.Sum(x => x.ReceivedExpectedValueKnown ?? 0m)
                        / knownRows.Sum(x => x.ExpectedValueKnown!.Value) * 100m, 2));
            var bySupplier = rows.GroupBy(x => (x.SupplierId, x.SupplierNameAr, x.SupplierCode))
                .Select(group =>
                {
                    var known = group.Where(x => x.ExpectedValueKnown.HasValue).ToArray();
                    decimal? expected = known.Length == 0 ? null : known.Sum(x => x.ExpectedValueKnown!.Value);
                    decimal? received = known.Length == 0 ? null : known.Sum(x => x.ReceivedExpectedValueKnown ?? 0m);
                    return new PurchaseOrderSupplierFulfillment(group.Key.SupplierId, group.Key.SupplierNameAr,
                        group.Key.SupplierCode, group.Count(), expected, received,
                        expected is > 0m && received.HasValue
                            ? Math.Round(received.Value / expected.Value * 100m, 2) : null);
                })
                .OrderByDescending(x => x.FulfillmentPercent ?? -1m).ThenBy(x => x.SupplierId).ToArray();
            var page = Math.Max(1, query.Page);
            return new PurchaseOrdersReportResult(
                sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
                page, query.PageSize, sorted.Count, totals, bySupplier);
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }

    // ---------- Purchase returns ----------

    public async Task<PurchaseReturnsReportResult> ReadPurchaseReturnsReportAsync(PurchaseReturnsReportQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection, "posted",
            ["posted", "credit", "costrelieved", "supplier"]);
        var fromUtc = Calendar.GetStartOfBusinessDateUtc(query.From);
        var toUtc = Calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var allReturns = await db.PurchaseReturnDocuments.AsNoTracking().ToListAsync(ct);
            var finance = await LoadSupplierFinanceAsync(ct);
            var creditByReturn = finance.Adjustments
                .GroupBy(x => x.SourceDocumentId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount), StringComparer.Ordinal);

            // Attribute cash refunds FIFO to return credits on the same payable
            // row: a refund is not recorded against a return document itself,
            // so this allocation basis is labelled wherever it is shown.
            var attributedByReturn = new Dictionary<Guid, decimal>();
            var reversedMovementIds = finance.Movements
                .Where(x => x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId.HasValue)
                .Select(x => x.ReversesMovementId!.Value).ToHashSet();
            var refundAllocations = finance.Allocations
                .Where(x => !reversedMovementIds.Contains(x.AccountMovementId)
                    && finance.MovementById.TryGetValue(x.AccountMovementId, out var movement)
                    && movement.MovementType == FinancialMovementType.SupplierRefund)
                .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToList();
            var returnsByPayable = allReturns
                .Select(returnDoc =>
                {
                    var payable = finance.Payables.FirstOrDefault(x =>
                        x.SourceDocumentId == returnDoc.PurchaseDocumentId.ToString());
                    return (Return: returnDoc, PayableId: payable?.Id);
                })
                .Where(x => x.PayableId.HasValue)
                .GroupBy(x => x.PayableId!.Value);
            foreach (var group in returnsByPayable)
            {
                var refundPool = refundAllocations
                    .Where(x => x.SupplierPayableId == group.Key).Sum(x => x.Amount);
                foreach (var entry in group.OrderBy(x => x.Return.PostedAtUtc ?? x.Return.CreatedAtUtc)
                    .ThenBy(x => x.Return.Id))
                {
                    var credit = creditByReturn.GetValueOrDefault(entry.Return.Id.ToString());
                    var attributed = Math.Min(refundPool, credit);
                    attributedByReturn[entry.Return.Id] = attributed;
                    refundPool -= attributed;
                }
            }

            var statusFilter = string.IsNullOrWhiteSpace(query.Status) ? "Posted" : query.Status.Trim();
            IEnumerable<PurchaseReturnDocument> filtered = allReturns.Where(x =>
                (x.PostedAtUtc ?? x.CreatedAtUtc) >= fromUtc && (x.PostedAtUtc ?? x.CreatedAtUtc) < toUtc);
            if (!statusFilter.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                if (!Enum.TryParse<PurchaseReturnStatus>(statusFilter, true, out var status))
                    throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة مرتجع المشتريات غير صالحة."] });
                filtered = filtered.Where(x => x.Status == status);
            }
            if (query.SupplierId.HasValue) filtered = filtered.Where(x => x.SupplierId == query.SupplierId.Value);
            if (query.StoreId.HasValue) filtered = filtered.Where(x => x.StoreLocationId == query.StoreId.Value);
            filtered = (query.FinancialState?.Trim().ToLowerInvariant()) switch
            {
                null or "" or "all" => filtered,
                "unresolved" => filtered.Where(x => x.FinancialStatus != "SupplierCreditPosted"),
                "resolved" => filtered.Where(x => x.FinancialStatus == "SupplierCreditPosted"),
                _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["financialState"] = ["الحالة المالية للمرتجع غير صالحة."] }),
            };
            var returnDocs = filtered.ToList();
            var returnIds = returnDocs.Select(x => x.Id).ToArray();
            var returnLines = returnIds.Length == 0 ? [] : await db.PurchaseReturnLines.AsNoTracking()
                .Where(x => returnIds.Contains(x.PurchaseReturnDocumentId)).ToListAsync(ct);
            if (query.ProductId.HasValue)
            {
                var originalLineIds = returnLines.Select(x => x.OriginalPurchaseLineId).Distinct().ToArray();
                var productLineIds = await db.PurchaseLines.AsNoTracking()
                    .Where(x => originalLineIds.Contains(x.Id) && x.CatalogProductId == query.ProductId.Value)
                    .Select(x => x.Id).ToListAsync(ct);
                var matchingReturns = returnLines
                    .Where(x => productLineIds.Contains(x.OriginalPurchaseLineId))
                    .Select(x => x.PurchaseReturnDocumentId).ToHashSet();
                returnDocs = returnDocs.Where(x => matchingReturns.Contains(x.Id)).ToList();
                returnLines = returnLines.Where(x => matchingReturns.Contains(x.PurchaseReturnDocumentId)).ToList();
            }
            var originalLines = await db.PurchaseLines.AsNoTracking()
                .Where(x => returnLines.Select(l => l.OriginalPurchaseLineId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
            var purchases = await db.PurchaseDocuments.AsNoTracking()
                .Where(x => returnDocs.Select(r => r.PurchaseDocumentId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
            var suppliers = await db.Suppliers.AsNoTracking()
                .Where(x => returnDocs.Select(r => r.SupplierId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            var stores = await db.StoreLocations.AsNoTracking()
                .Where(x => returnDocs.Select(r => r.StoreLocationId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var products = await db.CatalogProducts.AsNoTracking()
                .Where(x => originalLines.Values.Select(l => l.CatalogProductId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var unitNames = await UnitNamesAsync(returnLines.Select(x => x.UnitDefinitionId), ct);
            var movementIds = returnLines.Where(x => x.InventoryMovementId.HasValue)
                .Select(x => x.InventoryMovementId!.Value).Distinct().ToArray();
            var movements = movementIds.Length == 0
                ? new Dictionary<Guid, PharmaCore.Api.Modules.Inventory.Entities.StockMovement>()
                : await db.StockMovements.AsNoTracking()
                    .Where(x => movementIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            var userNames = await UserNamesAsync(returnDocs.Select(x => x.CreatedByUserId), ct);

            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                returnDocs = returnDocs.Where(x =>
                    (purchases.GetValueOrDefault(x.PurchaseDocumentId)?.InvoiceNumber
                        .Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (suppliers.GetValueOrDefault(x.SupplierId)?.NameAr
                        .Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.Reason?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || returnLines.Where(l => l.PurchaseReturnDocumentId == x.Id)
                        .Any(l => originalLines.TryGetValue(l.OriginalPurchaseLineId, out var original)
                            && products.GetValueOrDefault(original.CatalogProductId, "")
                                .Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();
            }

            var rows = returnDocs.Select(returnDoc =>
            {
                var docLines = returnLines.Where(x => x.PurchaseReturnDocumentId == returnDoc.Id)
                    .Select(line =>
                    {
                        var original = originalLines.GetValueOrDefault(line.OriginalPurchaseLineId);
                        var movement = line.InventoryMovementId.HasValue
                            ? movements.GetValueOrDefault(line.InventoryMovementId.Value) : null;
                        var costKnown = movement?.CostAmount;
                        return new PurchaseReturnReportLine(line.Id,
                            original?.CatalogProductId ?? Guid.Empty,
                            original is null ? "صنف غير متاح"
                                : products.GetValueOrDefault(original.CatalogProductId, "صنف غير متاح"),
                            line.UnitDefinitionId,
                            unitNames.GetValueOrDefault(line.UnitDefinitionId, "وحدة غير متاحة"),
                            line.QuantityText, original?.PublicPrice, original?.DiscountPercent,
                            original?.UnitCost, original?.BonusQuantityText,
                            costKnown.HasValue ? Math.Abs(costKnown.Value) : null,
                            !costKnown.HasValue);
                    }).ToArray();
                var knownCosts = docLines.Where(x => x.CostRelievedKnown.HasValue).ToArray();
                return new PurchaseReturnReportRow(returnDoc.Id, returnDoc.PurchaseDocumentId,
                    purchases.GetValueOrDefault(returnDoc.PurchaseDocumentId)?.InvoiceNumber ?? "",
                    returnDoc.SupplierId,
                    suppliers.GetValueOrDefault(returnDoc.SupplierId)?.NameAr ?? "مورد غير متاح",
                    suppliers.GetValueOrDefault(returnDoc.SupplierId)?.Code ?? "",
                    returnDoc.StoreLocationId, stores.GetValueOrDefault(returnDoc.StoreLocationId, "مخزن غير متاح"),
                    returnDoc.Status.ToString(), returnDoc.FinancialStatus,
                    returnDoc.FinancialStatus != "SupplierCreditPosted",
                    returnDoc.Reason, returnDoc.CreatedAtUtc, returnDoc.PostedAtUtc,
                    returnDoc.CreatedByUserId,
                    userNames.GetValueOrDefault(returnDoc.CreatedByUserId ?? Guid.Empty),
                    UnitQuantities(docLines.Select(x => (x.UnitId, x.UnitNameAr, Qty(x.QuantityText)))),
                    knownCosts.Length == 0 ? null : knownCosts.Sum(x => x.CostRelievedKnown!.Value),
                    docLines.Count(x => x.CostUnknown),
                    creditByReturn.GetValueOrDefault(returnDoc.Id.ToString()),
                    attributedByReturn.GetValueOrDefault(returnDoc.Id),
                    docLines);
            }).ToList();

            IOrderedEnumerable<PurchaseReturnReportRow> orderedRows = sort switch
            {
                "credit" => descending ? rows.OrderByDescending(x => x.SupplierCredit) : rows.OrderBy(x => x.SupplierCredit),
                "costrelieved" => descending ? rows.OrderByDescending(x => x.CostRelievedKnown ?? -1m) : rows.OrderBy(x => x.CostRelievedKnown ?? decimal.MaxValue),
                "supplier" => descending ? rows.OrderByDescending(x => x.SupplierNameAr) : rows.OrderBy(x => x.SupplierNameAr),
                _ => descending
                    ? rows.OrderByDescending(x => x.PostedAtUtc ?? x.CreatedAtUtc)
                    : rows.OrderBy(x => x.PostedAtUtc ?? x.CreatedAtUtc),
            };
            var sorted = orderedRows.ThenByDescending(x => x.PostedAtUtc ?? x.CreatedAtUtc)
                .ThenBy(x => x.Id).ToList();
            var knownRows = rows.Where(x => x.CostRelievedKnown.HasValue).ToArray();
            var totals = new PurchaseReturnsTotals(
                rows.Count, rows.Count(x => x.Status == "Posted"),
                rows.Count(x => x.FinancialUnresolved),
                UnitQuantities(rows.SelectMany(x => x.Quantities)
                    .Select(x => (x.UnitId, x.UnitNameAr, Qty(x.QuantityText)))),
                knownRows.Length == 0 ? null : knownRows.Sum(x => x.CostRelievedKnown!.Value),
                rows.Sum(x => x.CostUnknownLines),
                rows.Sum(x => x.SupplierCredit), rows.Sum(x => x.AttributedCashRefund));
            var page = Math.Max(1, query.Page);
            return new PurchaseReturnsReportResult(
                sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
                page, query.PageSize, sorted.Count, totals);
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }

    // ---------- Price / discount comparison ----------

    public async Task<PriceComparisonResult> ReadPriceComparisonAsync(PriceComparisonQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection, "invoicedate",
            ["invoicedate", "effectivecost", "discountpercent", "publicprice", "supplier", "product"]);
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var documentsQuery = db.PurchaseDocuments.AsNoTracking()
                .Where(x => x.Status == PurchaseDocumentStatus.Posted
                    && x.InvoiceDate >= query.From && x.InvoiceDate <= query.To);
            if (query.SupplierId.HasValue) documentsQuery = documentsQuery.Where(x => x.SupplierId == query.SupplierId.Value);
            var documents = await documentsQuery.ToListAsync(ct);
            var documentIds = documents.Select(x => x.Id).ToArray();
            // Document discount/charges allocation must see every line of
            // each invoice; product/unit filters only narrow display rows.
            var allLines = await db.PurchaseLines.AsNoTracking()
                .Where(x => documentIds.Contains(x.PurchaseDocumentId)).ToListAsync(ct);
            var lines = allLines
                .Where(x => !query.ProductId.HasValue || x.CatalogProductId == query.ProductId.Value)
                .Where(x => !query.UnitId.HasValue || x.UnitDefinitionId == query.UnitId.Value)
                .ToList();
            var documentById = documents.ToDictionary(x => x.Id);
            var suppliers = await db.Suppliers.AsNoTracking()
                .Where(x => documents.Select(d => d.SupplierId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            var products = await db.CatalogProducts.AsNoTracking()
                .Where(x => lines.Select(l => l.CatalogProductId).Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
            var unitNames = await UnitNamesAsync(lines.Select(x => x.UnitDefinitionId), ct);
            var associations = await db.SupplierProductAssociations.AsNoTracking()
                .Where(x => documents.Select(d => d.SupplierId).Contains(x.SupplierId)
                    && lines.Select(l => l.CatalogProductId).Contains(x.CatalogProductId))
                .ToListAsync(ct);
            var associationByKey = associations
                .GroupBy(x => (x.SupplierId, x.CatalogProductId))
                .ToDictionary(g => g.Key, g => g.First());
            var economics = EconomicsByLine(documents, allLines);

            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                lines = lines.Where(x =>
                    products.GetValueOrDefault(x.CatalogProductId, "").Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (suppliers.GetValueOrDefault(documentById[x.PurchaseDocumentId].SupplierId)?.NameAr
                        .Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || documentById[x.PurchaseDocumentId].InvoiceNumber
                        .Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var groupKey = (PurchaseLine line) =>
                (line.CatalogProductId, line.UnitDefinitionId, line.PackagingDefinitionId, line.PackagingVersionNumber);
            var groups = lines.GroupBy(groupKey).ToList();
            var lastLineIds = new HashSet<Guid>();
            var bestLineIds = new HashSet<Guid>();
            var groupSummaries = new List<PriceComparisonGroup>();
            foreach (var group in groups)
            {
                var orderedGroup = group
                    .OrderByDescending(x => documentById[x.PurchaseDocumentId].InvoiceDate)
                    .ThenByDescending(x => documentById[x.PurchaseDocumentId].PostedAtUtc ?? DateTimeOffset.MinValue)
                    .ThenByDescending(x => x.Id).ToList();
                var last = orderedGroup[0];
                lastLineIds.Add(last.Id);
                var best = group.Where(x => economics[x.Id].EffectiveUnitCost.HasValue)
                    .OrderBy(x => economics[x.Id].EffectiveUnitCost!.Value)
                    .ThenByDescending(x => documentById[x.PurchaseDocumentId].InvoiceDate)
                    .ThenBy(x => x.Id).FirstOrDefault();
                if (best is not null) bestLineIds.Add(best.Id);
                groupSummaries.Add(new PriceComparisonGroup(
                    group.Key.CatalogProductId,
                    products.GetValueOrDefault(group.Key.CatalogProductId, "صنف غير متاح"),
                    group.Key.UnitDefinitionId,
                    unitNames.GetValueOrDefault(group.Key.UnitDefinitionId, "وحدة غير متاحة"),
                    group.Key.PackagingDefinitionId, group.Key.PackagingVersionNumber,
                    group.Count(),
                    group.Select(x => documentById[x.PurchaseDocumentId].SupplierId).Distinct().Count(),
                    economics[last.Id].EffectiveUnitCost,
                    documentById[last.PurchaseDocumentId].InvoiceDate,
                    suppliers.GetValueOrDefault(documentById[last.PurchaseDocumentId].SupplierId)?.NameAr,
                    best is null ? null : economics[best.Id].EffectiveUnitCost,
                    best is null ? null
                        : suppliers.GetValueOrDefault(documentById[best.PurchaseDocumentId].SupplierId)?.NameAr,
                    best is null ? null : documentById[best.PurchaseDocumentId].InvoiceDate));
            }

            var rows = lines.Select(line =>
            {
                var document = documentById[line.PurchaseDocumentId];
                var association = associationByKey.GetValueOrDefault((document.SupplierId, line.CatalogProductId));
                var paidQty = Qty(line.QuantityText);
                var bonusQty = Qty(line.BonusQuantityText);
                return new PriceComparisonRow(line.Id, document.Id, document.InvoiceNumber,
                    document.InvoiceDate, document.PostedAtUtc, document.SupplierId,
                    suppliers.GetValueOrDefault(document.SupplierId)?.NameAr ?? "مورد غير متاح",
                    suppliers.GetValueOrDefault(document.SupplierId)?.Code ?? "",
                    line.CatalogProductId, products.GetValueOrDefault(line.CatalogProductId, "صنف غير متاح"),
                    line.UnitDefinitionId, unitNames.GetValueOrDefault(line.UnitDefinitionId, "وحدة غير متاحة"),
                    line.PackagingDefinitionId, line.PackagingVersionNumber,
                    line.QuantityText, line.BonusQuantityText ?? "0",
                    line.PublicPrice, line.DiscountPercent,
                    line.PublicPrice.HasValue ? line.PublicPrice.Value - line.UnitCost : null,
                    line.UnitCost, economics[line.Id].EffectiveUnitCost,
                    paidQty.TryToDecimal(out var paidDecimal) && paidDecimal > 0m
                        && bonusQty.TryToDecimal(out var bonusDecimal)
                        ? Math.Round(bonusDecimal / paidDecimal * 100m, 2) : null,
                    lastLineIds.Contains(line.Id), bestLineIds.Contains(line.Id),
                    association?.LastPublicPrice, association?.LastDiscountPercent,
                    association?.LastBuyPrice, association?.LastTermsAtUtc);
            }).ToList();

            IOrderedEnumerable<PriceComparisonRow> orderedRows = sort switch
            {
                "effectivecost" => descending
                    ? rows.OrderByDescending(x => x.EffectiveUnitCost ?? -1m)
                    : rows.OrderBy(x => x.EffectiveUnitCost ?? decimal.MaxValue),
                "discountpercent" => descending
                    ? rows.OrderByDescending(x => x.DiscountPercent ?? -1m)
                    : rows.OrderBy(x => x.DiscountPercent ?? decimal.MaxValue),
                "publicprice" => descending
                    ? rows.OrderByDescending(x => x.PublicPrice ?? -1m)
                    : rows.OrderBy(x => x.PublicPrice ?? decimal.MaxValue),
                "supplier" => descending ? rows.OrderByDescending(x => x.SupplierNameAr) : rows.OrderBy(x => x.SupplierNameAr),
                "product" => descending ? rows.OrderByDescending(x => x.ProductNameAr) : rows.OrderBy(x => x.ProductNameAr),
                _ => descending
                    ? rows.OrderByDescending(x => x.InvoiceDate)
                        .ThenByDescending(x => x.PostedAtUtc ?? DateTimeOffset.MinValue)
                    : rows.OrderBy(x => x.InvoiceDate)
                        .ThenBy(x => x.PostedAtUtc ?? DateTimeOffset.MaxValue),
            };
            var sorted = orderedRows.ThenByDescending(x => x.InvoiceDate)
                .ThenBy(x => x.PurchaseLineId).ToList();
            var page = Math.Max(1, query.Page);
            return new PriceComparisonResult(
                sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
                page, query.PageSize, sorted.Count,
                groupSummaries.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal)
                    .ThenBy(x => x.UnitNameAr, StringComparer.Ordinal).Take(50).ToArray(),
                groupSummaries.Count,
                rows.Count(x => !x.PublicPrice.HasValue),
                rows.Count(x => !x.DiscountPercent.HasValue));
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }
}
