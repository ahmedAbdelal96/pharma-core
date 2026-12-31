using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R15 profitability by dimension (dictionary §15). One bounded fact
/// extraction feeds every dimension, the totals, the drill lines and the
/// exports, so dimension rows always sum to the totals. Event-period basis
/// (default) equals the operating result / dashboard / R9 for the same
/// period; cohort basis is labelled separately. A line split across cost
/// layers (supplier/batch) or tender allocations (payment method) is
/// allocated by exact quantity/tender share with the residual on the last
/// slice. Unknown cost suppresses profit/margin; masked cost/identity sides
/// are null / collapsed, never zero.</summary>
public sealed partial class ReportsService
{
    private const int R15FactCap = 50_000;

    private sealed class R15Fact
    {
        public Guid? InvoiceId;
        public long InvoiceNumber;
        public Guid? LineId;
        public Guid? ProductId;
        public string ProductNameAr = "";
        public string UnitNameAr = "";
        public string QuantityText = "";
        public DateTimeOffset ActivityUtc;
        public Guid? CustomerId;
        public string? CustomerNameAr;
        public Guid? EmployeeUserId;
        public string? EmployeeName;
        public Guid? StoreId;
        public string StoreNameAr = "";
        public Guid? SupplierId;
        public string? SupplierNameAr;
        public string? BatchReference;
        public DateOnly? ExpiryDate;
        public Guid? StockIdentityId;
        public string? CostLayerId;
        public string? PurchaseDocumentId;
        public string PaymentMethod = "";
        public string CostStatus = "Unknown";
        public bool IsSaleLine;
        public bool IsService;
        public decimal Gross, Discount, LineDiscount, InvoiceDiscount, ProductNet, Service;
        public decimal ReturnsCommercial;
        public int ReturnsUnknown;
        public decimal CogsKnown, ReturnedCogs;
        public int CogsUnknownLines, CogsPartialLines, UnresolvedReturnCost;
        public decimal KnownCostNet;
        public string SearchText = "";
    }

    private sealed class R15ReturnRow
    {
        public Guid ReturnLineId { get; set; }
        public Guid ReturnId { get; set; }
        public long DocumentNumber { get; set; }
        public DateTimeOffset CreatedAtUtc { get; set; }
        public Guid? CustomerId { get; set; }
        public Guid? StoreLocationId { get; set; }
        public Guid? ActorUserId { get; set; }
        public Guid? OriginalSaleLineId { get; set; }
        public decimal? Amount { get; set; }
        public string Disposition { get; set; } = "";
        public Guid? CatalogProductId { get; set; }
    }

    private static decimal Rational(string? numerator, string? denominator)
    {
        if (!decimal.TryParse(numerator, NumberStyles.Number, CultureInfo.InvariantCulture, out var n)
            || !decimal.TryParse(denominator, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
            || d == 0m) return 0m;
        return n / d;
    }

    private static decimal[] Allocate(decimal total, IReadOnlyList<decimal> weights)
    {
        var result = new decimal[weights.Count];
        if (weights.Count == 0) return result;
        var weightSum = weights.Sum();
        var allocated = 0m;
        for (var i = 0; i < weights.Count; i++)
        {
            if (i == weights.Count - 1) { result[i] = total - allocated; break; }
            var share = weightSum == 0m ? 0m
                : Math.Round(total * weights[i] / weightSum, 4, MidpointRounding.AwayFromZero);
            result[i] = share;
            allocated += share;
        }
        return result;
    }

    private static string R15Dimension(string? value)
    {
        var dimension = string.IsNullOrWhiteSpace(value) ? "item" : value.Trim().ToLowerInvariant();
        return dimension is "item" or "customer" or "supplier" or "employee" or "store"
            or "batch" or "payment" or "invoice"
            ? dimension
            : throw InvalidField("dimension", "تجميع الربحية غير معروف.");
    }

    private static string R15Basis(string? value)
    {
        var basis = string.IsNullOrWhiteSpace(value) ? "event" : value.Trim().ToLowerInvariant();
        return basis is "event" or "cohort"
            ? basis
            : throw InvalidField("basis", "أساس الربحية لازم يكون فترة الحدوث أو فترة البيع.");
    }

    private static string R15BasisLabelAr(string basis) => basis == "cohort"
        ? "أساس فترة البيع (كوhort): مرتجعات الفواتير دي حتى الآن مهما كان تاريخها"
        : "أساس فترة الحدوث: بيع الفترة ومرتجعات وتكلفة حدثت في الفترة";

    private static string R15DimensionLabelAr(string dimension) => dimension switch
    {
        "customer" => "حسب العميل",
        "supplier" => "حسب مورد طبقة التكلفة",
        "employee" => "حسب الموظف",
        "store" => "حسب المخزن",
        "batch" => "حسب التشغيلة والصلاحية",
        "payment" => "حسب طريقة الدفع",
        "invoice" => "حسب الفاتورة",
        _ => "حسب الصنف والوحدة",
    };

    private void GuardR15IdentityFilters(ISet<string> permissions,
        Guid? customerId, Guid? supplierId, Guid? employeeUserId)
    {
        GuardIdentityFilters(permissions, customerId, employeeUserId);
        if (supplierId.HasValue && !permissions.Contains("suppliers.view"))
            throw new ApplicationBlockedException(
                "فلتر المورد يحتاج صلاحية عرض الموردين.", ["REPORT_PERMISSION_REQUIRED"]);
    }

    private async Task<List<R15Fact>> LoadR15FactsAsync(
        DateOnly from, DateOnly to, string basis, ISet<string> permissions, CancellationToken ct)
    {
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var cohort = basis == "cohort";

        var periodDocs = await db.SaleDocuments.AsNoTracking()
            .Where(x => x.Status == SaleDocumentStatus.Posted
                && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc)
            .ToListAsync(ct);
        var periodDocIds = periodDocs.Select(x => x.Id).ToArray();
        var periodLines = periodDocIds.Length == 0 ? []
            : await db.SaleLines.AsNoTracking()
                .Where(x => periodDocIds.Contains(x.SaleDocumentId)).ToListAsync(ct);
        if (periodLines.Count > R15FactCap)
            throw ExportLimit("سطور بيع الفترة أكبر من الحد الآمن للربحية (50,000 سطر). ضيّق الفترة.");

        // Commercial return amounts: the exact cumulative allocation of the
        // original line net used by the operating activity / R9 definition.
        var returnRows = cohort
            ? await db.Database.SqlQuery<R15ReturnRow>($"""
                WITH cumulative AS (
                    SELECT return_line.id AS return_line_id,
                           return_line.original_sale_line_id,
                           return_document.created_at_utc,
                           return_document.document_number,
                           round(original.line_total *
                               sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                                   OVER (PARTITION BY return_line.original_sale_line_id ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                               / nullif(original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric, 0), 4) AS cumulative_amount
                    FROM sale_return_lines return_line
                    JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                    JOIN sale_lines original ON original.id = return_line.original_sale_line_id
                ), return_values AS (
                    SELECT return_line_id,
                           (cumulative_amount - coalesce(lag(cumulative_amount)
                               OVER (PARTITION BY original_sale_line_id ORDER BY created_at_utc, document_number, return_line_id), 0))::numeric AS amount
                    FROM cumulative
                )
                SELECT return_line.id AS "ReturnLineId", return_document.id AS "ReturnId",
                       return_document.document_number AS "DocumentNumber",
                       return_document.created_at_utc AS "CreatedAtUtc",
                       return_document.customer_id AS "CustomerId",
                       return_document.store_location_id AS "StoreLocationId",
                       return_document.actor_user_id AS "ActorUserId",
                       return_line.original_sale_line_id AS "OriginalSaleLineId",
                       value.amount AS "Amount",
                       return_line.disposition::text AS "Disposition",
                       return_line.catalog_product_id AS "CatalogProductId"
                FROM sale_return_lines return_line
                JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                JOIN sale_lines original ON original.id = return_line.original_sale_line_id
                JOIN sale_documents sale ON sale.id = original.sale_document_id
                     AND sale.status = 'Posted' AND sale.posted_at_utc >= {fromUtc} AND sale.posted_at_utc < {untilUtc}
                LEFT JOIN return_values value ON value.return_line_id = return_line.id
                """).ToListAsync(ct)
            : await db.Database.SqlQuery<R15ReturnRow>($"""
                WITH cumulative AS (
                    SELECT return_line.id AS return_line_id,
                           return_line.original_sale_line_id,
                           return_document.created_at_utc,
                           return_document.document_number,
                           round(original.line_total *
                               sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                                   OVER (PARTITION BY return_line.original_sale_line_id ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                               / nullif(original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric, 0), 4) AS cumulative_amount
                    FROM sale_return_lines return_line
                    JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                    JOIN sale_lines original ON original.id = return_line.original_sale_line_id
                ), return_values AS (
                    SELECT return_line_id,
                           (cumulative_amount - coalesce(lag(cumulative_amount)
                               OVER (PARTITION BY original_sale_line_id ORDER BY created_at_utc, document_number, return_line_id), 0))::numeric AS amount
                    FROM cumulative
                )
                SELECT return_line.id AS "ReturnLineId", return_document.id AS "ReturnId",
                       return_document.document_number AS "DocumentNumber",
                       return_document.created_at_utc AS "CreatedAtUtc",
                       return_document.customer_id AS "CustomerId",
                       return_document.store_location_id AS "StoreLocationId",
                       return_document.actor_user_id AS "ActorUserId",
                       return_line.original_sale_line_id AS "OriginalSaleLineId",
                       value.amount AS "Amount",
                       return_line.disposition::text AS "Disposition",
                       return_line.catalog_product_id AS "CatalogProductId"
                FROM sale_return_lines return_line
                JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                     AND return_document.created_at_utc >= {fromUtc} AND return_document.created_at_utc < {untilUtc}
                LEFT JOIN return_values value ON value.return_line_id = return_line.id
                """).ToListAsync(ct);
        if (returnRows.Count > R15FactCap)
            throw ExportLimit("سطور مرتجعات الفترة أكبر من الحد الآمن للربحية (50,000 سطر). ضيّق الفترة.");

        // Cost events effective in the period (event basis COGS source).
        var periodCostEvents = cohort ? []
            : await db.InventoryCostMovements.AsNoTracking()
                .Where(x => (x.Kind == InventoryCostMovementKind.SaleIssue
                        || x.Kind == InventoryCostMovementKind.SaleReturnRestore
                        || x.Kind == InventoryCostMovementKind.HistoricalCostCorrection)
                    && x.EffectiveAtUtc >= fromUtc && x.EffectiveAtUtc < untilUtc)
                .ToListAsync(ct);
        if (periodCostEvents.Count > R15FactCap)
            throw ExportLimit("حركات تكلفة الفترة أكبر من الحد الآمن للربحية (50,000 حركة). ضيّق الفترة.");

        // Original lines/docs behind return and cost facts outside the period.
        var knownLineIds = periodLines.Select(x => x.Id).ToHashSet();
        var originalLineIds = returnRows
            .Where(x => x.OriginalSaleLineId.HasValue && !knownLineIds.Contains(x.OriginalSaleLineId.Value))
            .Select(x => x.OriginalSaleLineId!.Value).Distinct().ToArray();
        var extraLines = originalLineIds.Length == 0 ? []
            : await db.SaleLines.AsNoTracking()
                .Where(x => originalLineIds.Contains(x.Id)).ToListAsync(ct);
        var allLines = periodLines.Concat(extraLines).ToList();
        var docsById = periodDocs.ToDictionary(x => x.Id);
        var extraDocIds = extraLines.Select(x => x.SaleDocumentId)
            .Where(id => !docsById.ContainsKey(id)).Distinct().ToArray();
        if (extraDocIds.Length > 0)
            foreach (var doc in await db.SaleDocuments.AsNoTracking()
                         .Where(x => extraDocIds.Contains(x.Id)).ToListAsync(ct))
                docsById[doc.Id] = doc;
        var linesById = allLines.ToDictionary(x => x.Id);

        // Cost movements joined to their stock movement (sale line id is the
        // stock movement source line) and cost layer (supplier/batch source).
        var lineIdTexts = allLines.Select(x => x.Id.ToString()).ToArray();
        var issueRows = lineIdTexts.Length == 0 ? []
            : await (from cost in db.InventoryCostMovements.AsNoTracking()
                     join movement in db.StockMovements.AsNoTracking()
                         on cost.StockMovementId equals movement.Id
                     where cost.Kind == InventoryCostMovementKind.SaleIssue
                         && movement.SourceLineId != null
                         && lineIdTexts.Contains(movement.SourceLineId)
                     select new { Cost = cost, Movement = movement }).ToListAsync(ct);
        var issueById = issueRows.ToDictionary(x => x.Cost.Id);
        var issuesByLine = issueRows
            .GroupBy(x => Guid.Parse(x.Movement.SourceLineId!))
            .ToDictionary(g => g.Key, g => g.Select(x => x.Cost).ToList());
        var issueIds = issueRows.Select(x => x.Cost.Id).ToArray();
        var relatedCost = issueIds.Length == 0 ? []
            : await db.InventoryCostMovements.AsNoTracking()
                .Where(x => x.OriginalCostMovementId != null
                    && issueIds.Contains(x.OriginalCostMovementId.Value)
                    && (x.Kind == InventoryCostMovementKind.SaleReturnRestore
                        || x.Kind == InventoryCostMovementKind.HistoricalCostCorrection))
                .ToListAsync(ct);
        var correctionsByIssue = relatedCost
            .Where(x => x.Kind == InventoryCostMovementKind.HistoricalCostCorrection)
            .GroupBy(x => x.OriginalCostMovementId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var restoresByIssue = relatedCost
            .Where(x => x.Kind == InventoryCostMovementKind.SaleReturnRestore)
            .GroupBy(x => x.OriginalCostMovementId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var correctedIssueIds = correctionsByIssue.Keys.ToHashSet();

        // Layers behind every cost movement we touch, with supplier (purchase
        // document of the layer source) and batch/expiry (stock identity).
        var layerIds = issueRows.Select(x => x.Cost.CostLayerId)
            .Concat(periodCostEvents.Select(x => x.CostLayerId))
            .Concat(relatedCost.Select(x => x.CostLayerId)).Distinct().ToArray();
        var layers = layerIds.Length == 0 ? []
            : await db.InventoryCostLayers.AsNoTracking()
                .Where(x => layerIds.Contains(x.Id)).ToListAsync(ct);
        var layersById = layers.ToDictionary(x => x.Id);
        var purchaseIds = layers
            .Select(x => Guid.TryParse(x.SourceDocumentId, out var id) ? id : (Guid?)null)
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var purchasesById = purchaseIds.Length == 0
            ? new Dictionary<Guid, PharmaCore.Api.Modules.SuppliersPurchases.Entities.PurchaseDocument>()
            : await db.PurchaseDocuments.AsNoTracking()
                .Where(x => purchaseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var identityIds = layers.Select(x => x.StockIdentityId).Distinct().ToArray();
        var identitiesById = identityIds.Length == 0
            ? new Dictionary<Guid, StockIdentity>()
            : await db.StockIdentities.AsNoTracking()
                .Where(x => identityIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);

        // Names (identity masking applied at grouping/search, not here).
        var customerIds = docsById.Values.Where(x => x.CustomerId.HasValue)
            .Select(x => x.CustomerId!.Value)
            .Concat(returnRows.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId!.Value))
            .Distinct().ToArray();
        var customersById = customerIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var supplierIds = purchasesById.Values.Select(x => x.SupplierId).Distinct().ToArray();
        var suppliersById = supplierIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Suppliers.AsNoTracking().Where(x => supplierIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var userIds = docsById.Values.Where(x => x.ActorUserId.HasValue)
            .Select(x => x.ActorUserId!.Value)
            .Concat(returnRows.Where(x => x.ActorUserId.HasValue).Select(x => x.ActorUserId!.Value))
            .Distinct().ToArray();
        var usersById = userIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.UserAccounts.AsNoTracking().Where(x => userIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        var storeIds = docsById.Values.Select(x => x.StoreLocationId)
            .Concat(returnRows.Where(x => x.StoreLocationId.HasValue).Select(x => x.StoreLocationId!.Value))
            .Distinct().ToArray();
        var storesById = storeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.StoreLocations.AsNoTracking().Where(x => storeIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var docIds = docsById.Keys.ToArray();
        var paymentsByDoc = docIds.Length == 0
            ? new Dictionary<Guid, List<SalePaymentAllocation>>()
            : (await db.SalePaymentAllocations.AsNoTracking()
                .Where(x => docIds.Contains(x.SaleDocumentId))
                .OrderBy(x => x.AllocationIndex).ToListAsync(ct))
                .GroupBy(x => x.SaleDocumentId).ToDictionary(g => g.Key, g => g.ToList());

        var canCustomer = CanCustomer(permissions);
        var canEmployee = CanEmployee(permissions);
        var canSupplier = permissions.Contains("suppliers.view");

        R15Fact BaseFact(SaleDocument? doc, SaleLine? line, DateTimeOffset activity) => new()
        {
            InvoiceId = doc?.Id,
            InvoiceNumber = doc?.DocumentNumber ?? 0,
            LineId = line?.Id,
            ProductId = line?.CatalogProductId,
            ProductNameAr = line?.ProductNameArSnapshot ?? "",
            UnitNameAr = line?.UnitNameArSnapshot ?? "",
            QuantityText = line?.QuantityText ?? "",
            ActivityUtc = activity,
            CustomerId = doc?.CustomerId,
            CustomerNameAr = doc?.CustomerId is Guid cid
                ? customersById.GetValueOrDefault(cid) : null,
            EmployeeUserId = doc?.ActorUserId,
            EmployeeName = doc?.ActorUserId is Guid uid
                ? usersById.GetValueOrDefault(uid) : null,
            StoreId = doc?.StoreLocationId,
            StoreNameAr = doc is null ? "" : storesById.GetValueOrDefault(doc.StoreLocationId, ""),
        };

        void ApplyLayer(R15Fact fact, InventoryCostMovement cost)
        {
            fact.CostLayerId = cost.CostLayerId.ToString("D");
            if (!layersById.TryGetValue(cost.CostLayerId, out var layer)) return;
            fact.StockIdentityId = layer.StockIdentityId;
            fact.PurchaseDocumentId = layer.SourceDocumentId;
            if (identitiesById.TryGetValue(layer.StockIdentityId, out var identity))
            {
                fact.BatchReference = identity.BatchReference;
                fact.ExpiryDate = identity.ExpiryDate;
            }
            if (Guid.TryParse(layer.SourceDocumentId, out var purchaseId)
                && purchasesById.TryGetValue(purchaseId, out var purchase))
            {
                fact.SupplierId = purchase.SupplierId;
                fact.SupplierNameAr = suppliersById.GetValueOrDefault(purchase.SupplierId);
            }
        }

        string SearchText(R15Fact fact) => string.Join(' ',
            fact.ProductNameAr, fact.InvoiceNumber.ToString(CultureInfo.InvariantCulture),
            canCustomer ? fact.CustomerNameAr ?? "" : "",
            canSupplier ? fact.SupplierNameAr ?? "" : "",
            canEmployee ? fact.EmployeeName ?? "" : "",
            fact.StoreNameAr, fact.BatchReference ?? "",
            fact.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "");

        // Split a fact across the invoice tender allocations (payment
        // dimension); every other dimension sums the slices back exactly.
        List<R15Fact> SplitByPayment(R15Fact fact, SaleDocument? doc)
        {
            var payments = doc is null ? null : paymentsByDoc.GetValueOrDefault(doc.Id);
            if (payments is null || payments.Count == 0 || doc!.Total == 0m)
            {
                fact.PaymentMethod = "";
                fact.SearchText = SearchText(fact);
                return [fact];
            }
            var weights = payments.Select(x => x.Amount).ToList();
            var gross = Allocate(fact.Gross, weights);
            var discount = Allocate(fact.Discount, weights);
            var lineDiscount = Allocate(fact.LineDiscount, weights);
            var invoiceDiscount = Allocate(fact.InvoiceDiscount, weights);
            var net = Allocate(fact.ProductNet, weights);
            var service = Allocate(fact.Service, weights);
            var returns = Allocate(fact.ReturnsCommercial, weights);
            var cogs = Allocate(fact.CogsKnown, weights);
            var returnedCogs = Allocate(fact.ReturnedCogs, weights);
            var knownNet = Allocate(fact.KnownCostNet, weights);
            var result = new List<R15Fact>();
            for (var i = 0; i < payments.Count; i++)
            {
                var slice = new R15Fact
                {
                    InvoiceId = fact.InvoiceId, InvoiceNumber = fact.InvoiceNumber,
                    LineId = fact.LineId, ProductId = fact.ProductId,
                    ProductNameAr = fact.ProductNameAr, UnitNameAr = fact.UnitNameAr,
                    QuantityText = fact.QuantityText, ActivityUtc = fact.ActivityUtc,
                    CustomerId = fact.CustomerId, CustomerNameAr = fact.CustomerNameAr,
                    EmployeeUserId = fact.EmployeeUserId, EmployeeName = fact.EmployeeName,
                    StoreId = fact.StoreId, StoreNameAr = fact.StoreNameAr,
                    SupplierId = fact.SupplierId, SupplierNameAr = fact.SupplierNameAr,
                    BatchReference = fact.BatchReference, ExpiryDate = fact.ExpiryDate,
                    StockIdentityId = fact.StockIdentityId, CostLayerId = fact.CostLayerId,
                    PurchaseDocumentId = fact.PurchaseDocumentId,
                    PaymentMethod = payments[i].Method, CostStatus = fact.CostStatus,
                    IsSaleLine = fact.IsSaleLine && i == 0, IsService = fact.IsService,
                    Gross = gross[i], Discount = discount[i], LineDiscount = lineDiscount[i],
                    InvoiceDiscount = invoiceDiscount[i], ProductNet = net[i],
                    Service = service[i], ReturnsCommercial = returns[i],
                    ReturnsUnknown = i == 0 ? fact.ReturnsUnknown : 0,
                    CogsKnown = cogs[i], ReturnedCogs = returnedCogs[i],
                    CogsUnknownLines = i == 0 ? fact.CogsUnknownLines : 0,
                    CogsPartialLines = i == 0 ? fact.CogsPartialLines : 0,
                    UnresolvedReturnCost = i == 0 ? fact.UnresolvedReturnCost : 0,
                    KnownCostNet = knownNet[i],
                };
                slice.SearchText = SearchText(slice);
                result.Add(slice);
            }
            return result;
        }

        var facts = new List<R15Fact>();

        // Sale line facts, sliced by consumed cost layers.
        foreach (var line in periodLines)
        {
            var doc = docsById[line.SaleDocumentId];
            var issues = issuesByLine.GetValueOrDefault(line.Id) ?? [];
            var lineQty = Rational(line.ExactQuantityNumerator, line.ExactQuantityDenominator);
            // Effective cohort cost/status (existing definition).
            var knownIssue = issues.Where(x => x.Amount.HasValue
                    && x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                .Sum(x => -x.Amount!.Value);
            var unknownIssues = issues.Count(x => !x.Amount.HasValue
                || x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero));
            var correctionAmount = issues
                .SelectMany(x => correctionsByIssue.GetValueOrDefault(x.Id) ?? [])
                .Sum(x => x.Amount ?? 0m);
            var correctedCount = issues.Count(x => correctedIssueIds.Contains(x.Id));
            string effectiveStatus;
            decimal effectiveCost;
            if (line.CostStatus is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
            {
                effectiveStatus = line.CostStatus.ToString();
                effectiveCost = line.CostAmount ?? 0m;
            }
            else if (issues.Count > 0 && unknownIssues > 0 && correctedCount >= unknownIssues)
            {
                effectiveCost = knownIssue + correctionAmount;
                effectiveStatus = effectiveCost == 0m ? "VerifiedZero" : "Verified";
            }
            else
            {
                effectiveCost = knownIssue + correctionAmount;
                effectiveStatus = effectiveCost > 0m ? "Partial" : "Unknown";
            }
            var costKnown = effectiveStatus is "Verified" or "VerifiedZero";

            var slices = issues.Count == 0
                ? [(Cost: (InventoryCostMovement?)null, Weight: 1m)]
                : issues.Select(cost => (Cost: (InventoryCostMovement?)cost,
                    Weight: lineQty == 0m ? 0m
                        : Math.Abs(Rational(cost.QuantityNumerator, cost.QuantityDenominator)) / lineQty))
                    .ToList();
            var weights = slices.Select(x => x.Weight).ToList();
            var grossParts = Allocate(line.GrossAmount, weights);
            var discountParts = Allocate(line.GrossAmount - line.LineTotal, weights);
            var lineDiscountParts = Allocate(line.LineDiscountAmount, weights);
            var invoiceDiscountParts = Allocate(line.AllocatedInvoiceDiscountAmount, weights);
            var netParts = Allocate(line.LineTotal, weights);
            var cogsParts = cohort ? Allocate(effectiveCost, weights) : new decimal[slices.Count];
            for (var i = 0; i < slices.Count; i++)
            {
                var fact = BaseFact(doc, line, doc.PostedAtUtc ?? doc.CreatedAtUtc);
                fact.IsSaleLine = i == 0;
                fact.Gross = grossParts[i];
                fact.Discount = discountParts[i];
                fact.LineDiscount = lineDiscountParts[i];
                fact.InvoiceDiscount = invoiceDiscountParts[i];
                fact.ProductNet = netParts[i];
                fact.CostStatus = effectiveStatus;
                if (cohort)
                {
                    fact.CogsKnown = cogsParts[i];
                    fact.KnownCostNet = costKnown ? netParts[i] : 0m;
                    if (i == 0 && effectiveStatus == "Partial") fact.CogsPartialLines = 1;
                    if (i == 0 && effectiveStatus is "Unknown" or "Unavailable") fact.CogsUnknownLines = 1;
                }
                else
                {
                    // Event COGS comes from period cost-event facts below;
                    // here only coverage/unknown evidence is recorded.
                    var sliceKnown = slices[i].Cost is { } cost
                        && ((cost.Amount.HasValue && cost.Status is InventoryCostStatus.Verified
                                or InventoryCostStatus.VerifiedZero)
                            || correctedIssueIds.Contains(cost.Id));
                    fact.KnownCostNet = sliceKnown ? netParts[i] : 0m;
                    if (i == 0 && (issues.Count == 0 || unknownIssues > correctedCount))
                        fact.CogsUnknownLines = 1;
                }
                if (slices[i].Cost is { } sliceCost) ApplyLayer(fact, sliceCost);
                facts.AddRange(SplitByPayment(fact, doc));
            }
        }

        // Service income facts (invoice grain, split by tender).
        foreach (var doc in periodDocs.Where(x => x.AdditionalChargeTotal != 0m))
        {
            var fact = BaseFact(doc, null, doc.PostedAtUtc ?? doc.CreatedAtUtc);
            fact.IsService = true;
            fact.Service = doc.AdditionalChargeTotal;
            facts.AddRange(SplitByPayment(fact, doc));
        }

        // Return commercial facts.
        var cohortReturnedCogsCounted = new HashSet<Guid>();
        foreach (var row in returnRows)
        {
            SaleLine? original = row.OriginalSaleLineId is Guid oid
                ? linesById.GetValueOrDefault(oid) : null;
            var doc = original is null ? null : docsById.GetValueOrDefault(original.SaleDocumentId);
            var fact = BaseFact(doc, original, row.CreatedAtUtc);
            if (doc is null)
            {
                fact.CustomerId = row.CustomerId;
                fact.CustomerNameAr = row.CustomerId is Guid cid
                    ? customersById.GetValueOrDefault(cid) : null;
                fact.EmployeeUserId = row.ActorUserId;
                fact.EmployeeName = row.ActorUserId is Guid uid
                    ? usersById.GetValueOrDefault(uid) : null;
                fact.StoreId = row.StoreLocationId;
                fact.StoreNameAr = row.StoreLocationId is Guid sid
                    ? storesById.GetValueOrDefault(sid, "") : "";
                fact.ProductId = row.CatalogProductId;
            }
            if (row.Amount.HasValue && original is not null)
            {
                fact.ReturnsCommercial = row.Amount.Value;
                // Known-cost net only when the restore evidence is verified
                // (or the stock was rejected, a known zero restore).
                var issues = issuesByLine.GetValueOrDefault(original.Id) ?? [];
                var restores = issues.SelectMany(x => restoresByIssue.GetValueOrDefault(x.Id) ?? []).ToList();
                var restoreKnown = row.Disposition == "Rejected"
                    || (restores.Count > 0 && restores.All(x => x.Amount.HasValue
                        && x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero));
                fact.KnownCostNet = restoreKnown ? -row.Amount.Value : 0m;
                if (!restoreKnown) fact.UnresolvedReturnCost = 1;
                if (cohort && cohortReturnedCogsCounted.Add(original.Id))
                    fact.ReturnedCogs = restores
                        .Where(x => x.Amount.HasValue
                            && x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                        .Sum(x => x.Amount!.Value);
                // Attribute to the original line's first cost layer for
                // supplier/batch dimensions (exact layer split of a return
                // follows its restore movements in the cost facts).
                if (issues.Count > 0) ApplyLayer(fact, issues[0]);
            }
            else
            {
                fact.ReturnsUnknown = 1;
            }
            facts.AddRange(SplitByPayment(fact, doc));
        }

        // Event-basis COGS facts from cost movements effective in the period.
        if (!cohort)
        {
            var stockMovementIds = periodCostEvents
                .Where(x => x.StockMovementId.HasValue)
                .Select(x => x.StockMovementId!.Value).Distinct().ToArray();
            var stockMovementsById = stockMovementIds.Length == 0
                ? new Dictionary<Guid, StockMovement>()
                : await db.StockMovements.AsNoTracking()
                    .Where(x => stockMovementIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, ct);
            Guid? EventLineId(InventoryCostMovement cost)
            {
                if (cost.Kind == InventoryCostMovementKind.SaleIssue
                    && cost.StockMovementId is Guid smid
                    && stockMovementsById.TryGetValue(smid, out var movement)
                    && Guid.TryParse(movement.SourceLineId, out var parsed))
                    return parsed;
                if (cost.OriginalCostMovementId is Guid originalId
                    && issueById.TryGetValue(originalId, out var originalIssue)
                    && Guid.TryParse(originalIssue.Movement.SourceLineId, out var parsedOriginal))
                    return parsedOriginal;
                return null;
            }
            // Batch-load original lines/docs outside the period (no N+1).
            var missingLineIds = periodCostEvents.Select(EventLineId)
                .Where(x => x.HasValue && !linesById.ContainsKey(x.Value))
                .Select(x => x!.Value).Distinct().ToArray();
            if (missingLineIds.Length > 0)
            {
                var missingLines = await db.SaleLines.AsNoTracking()
                    .Where(x => missingLineIds.Contains(x.Id)).ToListAsync(ct);
                foreach (var missing in missingLines) linesById[missing.Id] = missing;
                var missingDocIds = missingLines.Select(x => x.SaleDocumentId)
                    .Where(id => !docsById.ContainsKey(id)).Distinct().ToArray();
                if (missingDocIds.Length > 0)
                    foreach (var extraDoc in await db.SaleDocuments.AsNoTracking()
                                 .Where(x => missingDocIds.Contains(x.Id)).ToListAsync(ct))
                        docsById[extraDoc.Id] = extraDoc;
            }
            foreach (var cost in periodCostEvents)
            {
                Guid? lineId = EventLineId(cost);
                SaleLine? line = lineId is Guid lid ? linesById.GetValueOrDefault(lid) : null;
                var doc = line is null ? null : docsById.GetValueOrDefault(line.SaleDocumentId);
                var fact = BaseFact(doc, line, cost.EffectiveAtUtc);
                var known = cost.Amount.HasValue
                    && cost.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero;
                switch (cost.Kind)
                {
                    case InventoryCostMovementKind.SaleIssue:
                        if (known) fact.CogsKnown = -cost.Amount!.Value;
                        // Period sale lines already counted their unknown
                        // evidence on the sale-line fact; count here only
                        // for issues whose sale is outside the period.
                        else if (!correctedIssueIds.Contains(cost.Id)
                                 && !(lineId is Guid periodLineId && knownLineIds.Contains(periodLineId)))
                            fact.CogsUnknownLines = 1;
                        break;
                    case InventoryCostMovementKind.HistoricalCostCorrection:
                        if (cost.Amount.HasValue) fact.CogsKnown = cost.Amount.Value;
                        break;
                    case InventoryCostMovementKind.SaleReturnRestore:
                        if (known) fact.ReturnedCogs = cost.Amount!.Value;
                        else fact.UnresolvedReturnCost = 1;
                        break;
                }
                ApplyLayer(fact, cost);
                facts.AddRange(SplitByPayment(fact, doc));
            }
        }

        if (facts.Count > R15FactCap * 4)
            throw ExportLimit("حقائق الربحية أكبر من الحد الآمن. ضيّق الفترة أو الفلاتر.");
        return facts;
    }

    private static List<R15Fact> FilterR15Facts(List<R15Fact> facts,
        Guid? storeId, Guid? customerId, Guid? supplierId, Guid? employeeUserId,
        Guid? productId, string? paymentMethod, string? search)
    {
        IEnumerable<R15Fact> query = facts;
        if (storeId.HasValue) query = query.Where(x => x.StoreId == storeId);
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId);
        if (supplierId.HasValue) query = query.Where(x => x.SupplierId == supplierId);
        if (employeeUserId.HasValue) query = query.Where(x => x.EmployeeUserId == employeeUserId);
        if (productId.HasValue) query = query.Where(x => x.ProductId == productId);
        if (!string.IsNullOrWhiteSpace(paymentMethod))
            query = query.Where(x => string.Equals(x.PaymentMethod, paymentMethod.Trim(),
                StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.SearchText.Contains(search.Trim(),
                StringComparison.OrdinalIgnoreCase));
        return query.ToList();
    }

    private sealed class R15Group
    {
        public string Key = "";
        public string Label = "";
        public string? SubLabel;
        public HashSet<Guid> Invoices = [];
        public int SaleLines;
        public decimal Gross, Discount, LineDiscount, InvoiceDiscount, ProductNet, Service, ReturnsCommercial;
        public int ReturnsUnknown;
        public decimal CogsKnown, ReturnedCogs, KnownCostNet;
        public int CogsUnknownLines, CogsPartialLines, UnresolvedReturnCost;
        public DateTimeOffset? LastActivityUtc;
        public decimal ProductNetAfterReturns => ProductNet - ReturnsCommercial;
        public decimal NetCogs => CogsKnown - ReturnedCogs;
        public bool Complete => CogsUnknownLines == 0 && CogsPartialLines == 0
            && UnresolvedReturnCost == 0 && ReturnsUnknown == 0;
        public decimal? Profit => Complete ? ProductNetAfterReturns - NetCogs : null;
        public decimal? Margin => Profit.HasValue && ProductNetAfterReturns > 0m
            ? Profit.Value * 100m / ProductNetAfterReturns : null;
        public decimal? Coverage => ProductNetAfterReturns > 0m
            ? KnownCostNet * 100m / ProductNetAfterReturns : null;
        public List<string> Reasons()
        {
            var reasons = new List<string>();
            if (CogsUnknownLines > 0) reasons.Add($"تكلفة {CogsUnknownLines} سطر غير محسومة");
            if (CogsPartialLines > 0) reasons.Add($"تكلفة {CogsPartialLines} سطر جزئية");
            if (UnresolvedReturnCost > 0) reasons.Add($"{UnresolvedReturnCost} عكس تكلفة مرتجع غير محسوم");
            if (ReturnsUnknown > 0) reasons.Add($"{ReturnsUnknown} سطر مرتجع بدون ربط بالأصلي");
            return reasons;
        }
    }

    private static void Accumulate(R15Group group, R15Fact fact)
    {
        if (fact.InvoiceId.HasValue) group.Invoices.Add(fact.InvoiceId.Value);
        if (fact.IsSaleLine) group.SaleLines++;
        group.Gross += fact.Gross;
        group.Discount += fact.Discount;
        group.LineDiscount += fact.LineDiscount;
        group.InvoiceDiscount += fact.InvoiceDiscount;
        group.ProductNet += fact.ProductNet;
        group.Service += fact.Service;
        group.ReturnsCommercial += fact.ReturnsCommercial;
        group.ReturnsUnknown += fact.ReturnsUnknown;
        group.CogsKnown += fact.CogsKnown;
        group.ReturnedCogs += fact.ReturnedCogs;
        group.KnownCostNet += fact.KnownCostNet;
        group.CogsUnknownLines += fact.CogsUnknownLines;
        group.CogsPartialLines += fact.CogsPartialLines;
        group.UnresolvedReturnCost += fact.UnresolvedReturnCost;
        if (group.LastActivityUtc is null || fact.ActivityUtc > group.LastActivityUtc)
            group.LastActivityUtc = fact.ActivityUtc;
    }

    private (string Key, string Label, string? SubLabel)? R15GroupKey(
        R15Fact fact, string dimension, ISet<string> permissions)
    {
        switch (dimension)
        {
            case "item":
                if (fact.IsService) return null;
                return fact.ProductId.HasValue
                    ? ($"{fact.ProductId.Value:D}|{fact.UnitNameAr}", fact.ProductNameAr, fact.UnitNameAr)
                    : ("unknown-item", "صنف غير مرتبط (مرتجع بدون أصل)", null);
            case "customer":
                if (!fact.CustomerId.HasValue) return ("walk-in", "بيع نقدي / بدون عميل مسجل", null);
                return CanCustomer(permissions)
                    ? (fact.CustomerId.Value.ToString("D"), fact.CustomerNameAr ?? "عميل غير مرتبط", null)
                    : ("masked-customers", "عملاء مسجلون (محجوب بالصلاحية)", null);
            case "supplier":
                if (fact.IsService) return null;
                if (!fact.SupplierId.HasValue)
                    return ("unknown-supplier", "مورد طبقة التكلفة غير معروف", "فتح/قديم أو بدون طبقة شراء");
                return permissions.Contains("suppliers.view")
                    ? (fact.SupplierId.Value.ToString("D"), fact.SupplierNameAr ?? "مورد غير مرتبط", null)
                    : ("masked-suppliers", "موردون (محجوب بالصلاحية)", null);
            case "employee":
                if (!fact.EmployeeUserId.HasValue) return ("unassigned", "بدون تسجيل موظف", null);
                return CanEmployee(permissions)
                    ? (fact.EmployeeUserId.Value.ToString("D"), fact.EmployeeName ?? "حساب غير متاح", null)
                    : ("masked-employees", "موظفون (محجوب بالصلاحية)", null);
            case "store":
                return fact.StoreId.HasValue
                    ? (fact.StoreId.Value.ToString("D"), fact.StoreNameAr, null)
                    : ("unknown-store", "مخزن غير مرتبط", null);
            case "batch":
                if (fact.IsService) return null;
                if (!fact.StockIdentityId.HasValue)
                    return ("unknown-batch", "تشغيلة غير معروفة", fact.ProductNameAr);
                var expiry = fact.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    ?? "بدون صلاحية مثبتة";
                return (fact.StockIdentityId.Value.ToString("D"),
                    $"{fact.ProductNameAr} · {fact.BatchReference ?? "بدون رقم تشغيلة"}",
                    $"صلاحية {expiry} · {fact.UnitNameAr}");
            case "payment":
                return string.IsNullOrEmpty(fact.PaymentMethod)
                    ? ("unknown-payment", "تسوية غير مسجلة", null)
                    : (fact.PaymentMethod, PaymentMethodLabelAr(fact.PaymentMethod), null);
            default: // invoice
                return fact.InvoiceId.HasValue
                    ? (fact.InvoiceId.Value.ToString("D"),
                        $"فاتورة {fact.InvoiceNumber.ToString(CultureInfo.InvariantCulture)}",
                        fact.StoreNameAr)
                    : ("unknown-invoice", "بدون فاتورة أصلية", null);
        }
    }

    public async Task<ProfitabilityResponse> ProfitabilityAsync(
        ProfitabilityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var dimension = R15Dimension(request.Dimension);
        var basis = R15Basis(request.Basis);
        GuardR15IdentityFilters(permissions, request.CustomerId, request.SupplierId,
            request.EmployeeUserId);
        var includeCost = CanCost(permissions);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "net" : request.SortBy.Trim();
        if (sortBy is not ("net" or "gross" or "discount" or "returns" or "service"
                or "cogs" or "profit" or "margin" or "coverage" or "invoices" or "label" or "activity"))
            throw InvalidField("sortBy", "ترتيب الربحية غير معروف.");
        if (!includeCost && sortBy is "cogs" or "profit" or "margin" or "coverage")
            throw new ApplicationBlockedException(
                "الترتيب بالتكلفة أو الربح يحتاج صلاحية عرض التكلفة.", ["REPORT_PERMISSION_REQUIRED"]);
        var descending = R14Descending(request.SortDirection);
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var facts = await LoadR15FactsAsync(from, to, basis, permissions, ct);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var filtered = FilterR15Facts(facts, request.StoreId, request.CustomerId,
            request.SupplierId, request.EmployeeUserId, request.ProductId,
            request.PaymentMethod, NormalizeSearch(request.Search));

        var groups = new Dictionary<string, R15Group>(StringComparer.Ordinal);
        var totals = new R15Group { Key = "totals", Label = "الإجمالي" };
        foreach (var fact in filtered)
        {
            Accumulate(totals, fact);
            var key = R15GroupKey(fact, dimension, permissions);
            if (key is null) continue;
            if (!groups.TryGetValue(key.Value.Key, out var group))
            {
                group = new R15Group
                {
                    Key = key.Value.Key, Label = key.Value.Label, SubLabel = key.Value.SubLabel,
                };
                groups[key.Value.Key] = group;
            }
            Accumulate(group, fact);
        }
        IOrderedEnumerable<R15Group> ordered = sortBy switch
        {
            "gross" => descending ? groups.Values.OrderByDescending(x => x.Gross) : groups.Values.OrderBy(x => x.Gross),
            "discount" => descending ? groups.Values.OrderByDescending(x => x.Discount) : groups.Values.OrderBy(x => x.Discount),
            "returns" => descending ? groups.Values.OrderByDescending(x => x.ReturnsCommercial) : groups.Values.OrderBy(x => x.ReturnsCommercial),
            "service" => descending ? groups.Values.OrderByDescending(x => x.Service) : groups.Values.OrderBy(x => x.Service),
            "cogs" => descending ? groups.Values.OrderByDescending(x => x.NetCogs) : groups.Values.OrderBy(x => x.NetCogs),
            "profit" => descending
                ? groups.Values.OrderByDescending(x => x.Profit.HasValue).ThenByDescending(x => x.Profit)
                : groups.Values.OrderBy(x => x.Profit.HasValue).ThenBy(x => x.Profit),
            "margin" => descending
                ? groups.Values.OrderByDescending(x => x.Margin.HasValue).ThenByDescending(x => x.Margin)
                : groups.Values.OrderBy(x => x.Margin.HasValue).ThenBy(x => x.Margin),
            "coverage" => descending
                ? groups.Values.OrderByDescending(x => x.Coverage.HasValue).ThenByDescending(x => x.Coverage)
                : groups.Values.OrderBy(x => x.Coverage.HasValue).ThenBy(x => x.Coverage),
            "invoices" => descending ? groups.Values.OrderByDescending(x => x.Invoices.Count) : groups.Values.OrderBy(x => x.Invoices.Count),
            "label" => descending
                ? groups.Values.OrderByDescending(x => x.Label, StringComparer.Ordinal)
                : groups.Values.OrderBy(x => x.Label, StringComparer.Ordinal),
            "activity" => descending
                ? groups.Values.OrderByDescending(x => x.LastActivityUtc)
                : groups.Values.OrderBy(x => x.LastActivityUtc),
            _ => descending
                ? groups.Values.OrderByDescending(x => x.ProductNetAfterReturns)
                : groups.Values.OrderBy(x => x.ProductNetAfterReturns),
        };
        var sorted = System.Linq.Enumerable.ThenBy(
                System.Linq.Enumerable.ThenBy(ordered, x => x.Label, StringComparer.Ordinal),
                x => x.Key, StringComparer.Ordinal).ToList();
        var serviceAttributable = dimension is "customer" or "employee" or "store"
            or "invoice" or "payment";
        ProfitabilityRowDto MapRow(R15Group group) => new(
            group.Key, group.Label, group.SubLabel,
            group.Invoices.Count, group.SaleLines,
            Fmt(group.Gross), Fmt(group.Discount), Fmt(group.ProductNet),
            serviceAttributable ? Fmt(group.Service) : null,
            Fmt(group.ReturnsCommercial), group.ReturnsUnknown,
            Fmt(group.ProductNetAfterReturns),
            includeCost ? Fmt(group.CogsKnown) : null,
            includeCost ? Fmt(group.ReturnedCogs) : null,
            includeCost ? Fmt(group.NetCogs) : null,
            group.CogsUnknownLines, group.CogsPartialLines, group.UnresolvedReturnCost,
            includeCost && group.Coverage.HasValue ? Fmt(group.Coverage.Value) : null,
            includeCost && group.Profit.HasValue ? Fmt(group.Profit.Value) : null,
            includeCost && group.Margin.HasValue ? Fmt(group.Margin.Value) : null,
            group.Complete, group.Reasons(), group.LastActivityUtc,
            [new R15ActionDto("lines", "سطور وفواتير",
                $"/reports/profitability?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&basis={basis}&dimension={dimension}&groupKey={Uri.EscapeDataString(group.Key)}")]);
        return new(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            dimension, R15DimensionLabelAr(dimension), basis, R15BasisLabelAr(basis),
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(MapRow).ToArray(),
            request.Page, request.PageSize, sorted.Count,
            new(totals.Invoices.Count, totals.SaleLines,
                Fmt(totals.Gross), Fmt(totals.Discount), Fmt(totals.ProductNet),
                Fmt(totals.Service), serviceAttributable,
                Fmt(totals.ReturnsCommercial), totals.ReturnsUnknown,
                Fmt(totals.ProductNetAfterReturns),
                Fmt(totals.ProductNetAfterReturns + totals.Service),
                includeCost ? Fmt(totals.CogsKnown) : null,
                includeCost ? Fmt(totals.ReturnedCogs) : null,
                includeCost ? Fmt(totals.NetCogs) : null,
                totals.CogsUnknownLines, totals.CogsPartialLines, totals.UnresolvedReturnCost,
                includeCost && totals.Coverage.HasValue ? Fmt(totals.Coverage.Value) : null,
                includeCost && totals.Profit.HasValue ? Fmt(totals.Profit.Value) : null,
                includeCost && totals.Margin.HasValue ? Fmt(totals.Margin.Value) : null,
                totals.Complete, totals.Reasons()),
            includeCost, CanCustomer(permissions), permissions.Contains("suppliers.view"),
            CanEmployee(permissions), clock.UtcNow);
    }

    public async Task<ProfitabilityLinesResponse> ProfitabilityLinesAsync(
        ProfitabilityLinesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var dimension = R15Dimension(request.Dimension);
        var basis = R15Basis(request.Basis);
        GuardR15IdentityFilters(permissions, request.CustomerId, request.SupplierId,
            request.EmployeeUserId);
        var includeCost = CanCost(permissions);
        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "activity" : request.SortBy.Trim();
        if (sortBy is not ("activity" or "invoice" or "product" or "net" or "returns" or "cogs" or "profit"))
            throw InvalidField("sortBy", "ترتيب سطور الربحية غير معروف.");
        if (!includeCost && sortBy is "cogs" or "profit")
            throw new ApplicationBlockedException(
                "الترتيب بالتكلفة أو الربح يحتاج صلاحية عرض التكلفة.", ["REPORT_PERMISSION_REQUIRED"]);
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var facts = await LoadR15FactsAsync(from, to, basis, permissions, ct);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var filtered = FilterR15Facts(facts, request.StoreId, request.CustomerId,
            request.SupplierId, request.EmployeeUserId, request.ProductId,
            request.PaymentMethod, NormalizeSearch(request.Search))
            .Where(x => x.LineId.HasValue && !x.IsService)
            .Where(x => string.IsNullOrWhiteSpace(request.GroupKey)
                || R15GroupKey(x, dimension, permissions)?.Key == request.GroupKey)
            .ToList();

        var byLine = new Dictionary<string, (R15Fact First, R15Group Group)>(StringComparer.Ordinal);
        foreach (var fact in filtered)
        {
            var lineKey = dimension is "supplier" or "batch"
                ? $"{fact.LineId!.Value:D}|{fact.CostLayerId ?? "none"}"
                : fact.LineId!.Value.ToString("D");
            if (!byLine.TryGetValue(lineKey, out var entry))
            {
                entry = (fact, new R15Group { Key = lineKey });
                byLine[lineKey] = entry;
            }
            Accumulate(entry.Group, fact);
        }
        IOrderedEnumerable<(R15Fact First, R15Group Group)> ordered = sortBy switch
        {
            "invoice" => descending
                ? byLine.Values.OrderByDescending(x => x.First.InvoiceNumber)
                : byLine.Values.OrderBy(x => x.First.InvoiceNumber),
            "product" => descending
                ? byLine.Values.OrderByDescending(x => x.First.ProductNameAr, StringComparer.Ordinal)
                : byLine.Values.OrderBy(x => x.First.ProductNameAr, StringComparer.Ordinal),
            "net" => descending
                ? byLine.Values.OrderByDescending(x => x.Group.ProductNetAfterReturns)
                : byLine.Values.OrderBy(x => x.Group.ProductNetAfterReturns),
            "returns" => descending
                ? byLine.Values.OrderByDescending(x => x.Group.ReturnsCommercial)
                : byLine.Values.OrderBy(x => x.Group.ReturnsCommercial),
            "cogs" => descending
                ? byLine.Values.OrderByDescending(x => x.Group.NetCogs)
                : byLine.Values.OrderBy(x => x.Group.NetCogs),
            "profit" => descending
                ? byLine.Values.OrderByDescending(x => x.Group.Profit.HasValue).ThenByDescending(x => x.Group.Profit)
                : byLine.Values.OrderBy(x => x.Group.Profit.HasValue).ThenBy(x => x.Group.Profit),
            _ => descending
                ? byLine.Values.OrderByDescending(x => x.First.ActivityUtc)
                : byLine.Values.OrderBy(x => x.First.ActivityUtc),
        };
        var sorted = System.Linq.Enumerable.ThenBy(
                System.Linq.Enumerable.ThenByDescending(ordered, x => x.First.InvoiceNumber),
                x => x.Group.Key, StringComparer.Ordinal).ToList();
        var totals = new R15Group();
        foreach (var fact in filtered) Accumulate(totals, fact);
        string CostLabel(string status) => status switch
        {
            "Verified" => "تكلفة معروفة",
            "VerifiedZero" => "صفر تكلفة مؤكد",
            "Partial" => "تكلفة جزئية",
            _ => "تكلفة غير محسومة",
        };
        return new(from, to, basis, R15BasisLabelAr(basis), request.GroupKey,
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(entry =>
                {
                    var fact = entry.First;
                    var group = entry.Group;
                    return new ProfitabilityLineDto(
                        fact.InvoiceId ?? Guid.Empty, fact.InvoiceNumber, fact.ActivityUtc,
                        pharmacyCalendar.GetBusinessDate(fact.ActivityUtc),
                        fact.ProductId ?? Guid.Empty, fact.ProductNameAr, fact.UnitNameAr,
                        fact.QuantityText,
                        CanCustomer(permissions) ? fact.CustomerNameAr
                            : fact.CustomerId.HasValue ? "محجوب بالصلاحية" : null,
                        CanEmployee(permissions) ? fact.EmployeeName
                            : fact.EmployeeUserId.HasValue ? "محجوب بالصلاحية" : null,
                        fact.StoreNameAr,
                        Fmt(group.Gross), Fmt(group.Discount), Fmt(group.LineDiscount),
                        Fmt(group.InvoiceDiscount), Fmt(group.ProductNet),
                        Fmt(group.ReturnsCommercial), group.ReturnsUnknown,
                        fact.CostStatus, CostLabel(fact.CostStatus),
                        includeCost ? Fmt(group.CogsKnown) : null,
                        includeCost ? Fmt(group.ReturnedCogs) : null,
                        includeCost ? Fmt(group.NetCogs) : null,
                        includeCost && group.Profit.HasValue ? Fmt(group.Profit.Value) : null,
                        permissions.Contains("suppliers.view") ? fact.SupplierNameAr
                            : fact.SupplierId.HasValue ? "محجوب بالصلاحية" : null,
                        fact.BatchReference, fact.ExpiryDate,
                        fact.PurchaseDocumentId, fact.CostLayerId,
                        [new R15ActionDto("invoice", "الفاتورة",
                            $"/reports/sales-detail?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&search={fact.InvoiceNumber.ToString(CultureInfo.InvariantCulture)}")]);
                }).ToArray(),
            request.Page, request.PageSize, sorted.Count,
            Fmt(totals.ProductNet), Fmt(totals.ReturnsCommercial),
            includeCost ? Fmt(totals.NetCogs) : null,
            includeCost, clock.UtcNow);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        ProfitabilityExportRowsAsync(ProfitabilityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await ProfitabilityAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await ProfitabilityAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var masked = "محجوب بالصلاحية";
        var headers = new[]
        {
            report.DimensionLabelAr, "تفصيل", "الفواتير", "سطور البيع",
            "قيمة الأصناف قبل الخصم", "الخصم المسجل", "مبيعات الأصناف بعد الخصم",
            "إيراد الخدمات الإضافية", "مرتجعات تجارية", "مرتجعات غير مرتبطة",
            "صافي الأصناف بعد المرتجعات", "تكلفة معروفة", "عكس تكلفة مرتجعات",
            "صافي التكلفة المعروف", "تغطية التكلفة %", "مجمل الربح", "الهامش %",
            "أسباب عدم الاكتمال",
        };
        string[] Cells(ProfitabilityRowDto row) =>
        [
            row.Label, row.SubLabel ?? "", row.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            row.SaleLineCount.ToString(CultureInfo.InvariantCulture),
            row.GrossProductText, row.DiscountText, row.ProductNetText,
            row.ServiceIncomeText ?? "غير منسوب لهذا التجميع",
            row.ReturnsCommercialText, row.ReturnsUnknownCount.ToString(CultureInfo.InvariantCulture),
            row.ProductNetAfterReturnsText,
            MaskedCell(row.KnownCogsText, report.IncludeCost),
            MaskedCell(row.ReturnedCogsText, report.IncludeCost),
            MaskedCell(row.NetCogsKnownText, report.IncludeCost),
            report.IncludeCost ? row.CoveragePercentText ?? "غير متاح" : masked,
            report.IncludeCost ? row.GrossProfitText ?? "غير مكتمل" : masked,
            report.IncludeCost ? row.MarginPercentText ?? "غير متاح" : masked,
            string.Join(" · ", row.IncompleteReasonsAr),
        ];
        var t = report.Totals;
        var totals = new[]
        {
            "الإجمالي (كامل الفلتر)", report.BasisLabelAr,
            t.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            t.SaleLineCount.ToString(CultureInfo.InvariantCulture),
            t.GrossProductText, t.DiscountText, t.ProductNetText,
            t.ServiceAttributable ? t.ServiceIncomeText
                : $"{t.ServiceIncomeText} (غير منسوب لهذا التجميع)",
            t.ReturnsCommercialText, t.ReturnsUnknownCount.ToString(CultureInfo.InvariantCulture),
            t.ProductNetAfterReturnsText,
            MaskedCell(t.KnownCogsText, report.IncludeCost),
            MaskedCell(t.ReturnedCogsText, report.IncludeCost),
            MaskedCell(t.NetCogsKnownText, report.IncludeCost),
            report.IncludeCost ? t.CoveragePercentText ?? "غير متاح" : masked,
            report.IncludeCost ? t.GrossProfitText ?? "غير مكتمل" : masked,
            report.IncludeCost ? t.MarginPercentText ?? "غير متاح" : masked,
            string.Join(" · ", t.IncompleteReasonsAr),
        };
        var filters = FilterSummary(
            ("الأساس", report.BasisLabelAr), ("التجميع", report.DimensionLabelAr),
            ("مخزن محدد", request.StoreId), ("عميل محدد", request.CustomerId),
            ("مورد محدد", request.SupplierId), ("موظف محدد", request.EmployeeUserId),
            ("صنف محدد", request.ProductId), ("طريقة دفع", request.PaymentMethod),
            ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "net"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportProfitabilityCsvAsync(
        ProfitabilityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ProfitabilityExportRowsAsync(request, permissions, ct);
        return R9Csv("الربحية", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportProfitabilityPdfAsync(
        ProfitabilityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ProfitabilityExportRowsAsync(request, permissions, ct);
        return R9Pdf("الربحية", period, filters, total, headers, rows, totals,
            "الربح محجوب عند عدم اكتمال التكلفة، وإيراد الخدمات منفصل عن مبيعات الأصناف");
    }
}
