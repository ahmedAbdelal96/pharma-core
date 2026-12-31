using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

/// <summary>
/// R11 suppliers / statement / aging (dictionary §11). Signed balance is
/// reconstructed as of the period end from payable originals, payment and
/// refund movements, return/edit adjustments and overpayment credit, which
/// is exactly Σ outstanding today, so dashboard = suppliers report = aging
/// = statement closing for the same as-of. علينا/لنا net inside each
/// supplier first; one supplier's credit never hides another's debt.
/// </summary>
public sealed partial class PurchasesReportingReader
{
    private async Task<IDisposable?> R11SnapshotAsync(CancellationToken ct)
        => db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;

    private static async Task CommitR11SnapshotAsync(IDisposable? snapshot, CancellationToken ct)
    {
        if (snapshot is Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
            await tx.CommitAsync(ct);
        snapshot?.Dispose();
    }

    private static (string Sort, bool Descending) R11Sort(string? sortBy, string? direction, string fallback, string[] allowed)
    {
        var descending = !string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(direction)
            && !string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortDirection"] = ["اتجاه الترتيب تصاعدي أو تنازلي فقط."] });
        var sort = string.IsNullOrWhiteSpace(sortBy) ? fallback : sortBy.Trim().ToLowerInvariant();
        if (!allowed.Contains(sort))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["sortBy"] = ["عمود الترتيب غير مدعوم في التقرير ده."] });
        return (sort, descending);
    }

    private static ExactRational Qty(string? text)
        => ExactRational.TryParseDecimal(text, out var value) ? value : ExactRational.Zero;

    private static string QtyText(ExactRational value)
        => value.IsZero ? "0"
            : value.TryToDecimal(out var dec) ? dec.ToString("0.####", CultureInfo.InvariantCulture)
            : value.ToString();

    private static IReadOnlyList<R11UnitQuantity> UnitQuantities(
        IEnumerable<(Guid UnitId, string UnitNameAr, ExactRational Quantity)> rows)
        => rows.GroupBy(x => (x.UnitId, x.UnitNameAr))
            .Select(g => new R11UnitQuantity(g.Key.UnitId, g.Key.UnitNameAr,
                QtyText(g.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(x.Quantity)))))
            .OrderBy(x => x.UnitNameAr, StringComparer.Ordinal).ThenBy(x => x.UnitId)
            .ToArray();

    private static string SupplierDirection(decimal signed)
        => signed > 0m ? "dueTo" : signed < 0m ? "dueFrom" : "settled";

    private static string SupplierLimitState(decimal? limit, decimal signed) =>
        limit is null ? "open"
        : signed > limit.Value ? "over"
        : limit.Value > 0m && signed >= limit.Value * 0.8m ? "near"
        : "within";

    private static decimal? SupplierUtilization(decimal? limit, decimal signed) =>
        limit is > 0m ? Math.Round(Math.Max(signed, 0m) / limit.Value * 100m, 2) : null;

    private sealed record PayableLot(
        Guid PayableId, Guid SupplierId, decimal Remaining, DateOnly BusinessDate,
        DateTimeOffset CreatedAtUtc, string SourceDocumentId);

    private sealed class SupplierFinanceData
    {
        public List<SupplierPayable> Payables { get; init; } = [];
        public List<SupplierPaymentAllocation> Allocations { get; init; } = [];
        public List<SupplierPayableAdjustment> Adjustments { get; init; } = [];
        public List<AccountMovement> Movements { get; init; } = [];
        public Dictionary<Guid, AccountMovement> MovementById { get; init; } = [];
        public Dictionary<Guid, SupplierPayable> PayableById { get; init; } = [];
    }

    private async Task<SupplierFinanceData> LoadSupplierFinanceAsync(CancellationToken ct)
    {
        var payables = await db.SupplierPayables.AsNoTracking().ToListAsync(ct);
        var allocations = await db.SupplierPaymentAllocations.AsNoTracking().ToListAsync(ct);
        var adjustments = await db.SupplierPayableAdjustments.AsNoTracking().ToListAsync(ct);
        var movements = await db.AccountMovements.AsNoTracking()
            .Where(x => x.MovementType == FinancialMovementType.SupplierPayment
                || x.MovementType == FinancialMovementType.SupplierRefund
                || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null
                    && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId
                        && (o.MovementType == FinancialMovementType.SupplierPayment
                            || o.MovementType == FinancialMovementType.SupplierRefund))))
            .ToListAsync(ct);
        return new SupplierFinanceData
        {
            Payables = payables,
            Allocations = allocations,
            Adjustments = adjustments,
            Movements = movements,
            MovementById = movements.ToDictionary(x => x.Id),
            PayableById = payables.ToDictionary(x => x.Id),
        };
    }

    private static Guid? ParseSupplierSource(string? source)
        => source is not null && source.StartsWith("SUPPLIER:", StringComparison.Ordinal)
            && Guid.TryParse(source["SUPPLIER:".Length..], out var id) ? id : null;

    private Guid? MovementSupplierId(SupplierFinanceData data, AccountMovement movement)
    {
        var direct = ParseSupplierSource(movement.SourceDocumentId);
        if (direct.HasValue) return direct;
        if (movement.ReversesMovementId.HasValue
            && data.MovementById.TryGetValue(movement.ReversesMovementId.Value, out var original))
            return ParseSupplierSource(original.SourceDocumentId);
        return null;
    }

    /// <summary>Remaining payable lots as of an instant, per supplier. The sum
    /// of a supplier's lots is the signed balance (positive = علينا).</summary>
    private static Dictionary<Guid, List<PayableLot>> LotsAsOf(SupplierFinanceData data, DateTimeOffset asOfEndUtc)
    {
        // A reversal posted before the as-of instant undoes its original
        // payment/refund completely: allocations and overpayment credit of
        // the original movement net to zero, exactly as the restored
        // outstanding amounts do today.
        var reversedMovementIds = data.Movements
            .Where(x => x.MovementType == FinancialMovementType.Reversal
                && x.ReversesMovementId.HasValue && x.CreatedAtUtc < asOfEndUtc)
            .Select(x => x.ReversesMovementId!.Value).ToHashSet();
        var payAlloc = new Dictionary<Guid, decimal>();
        var refundAlloc = new Dictionary<Guid, decimal>();
        foreach (var allocation in data.Allocations.Where(x => x.CreatedAtUtc < asOfEndUtc
                     && !reversedMovementIds.Contains(x.AccountMovementId)))
        {
            if (!data.MovementById.TryGetValue(allocation.AccountMovementId, out var movement)) continue;
            var target = movement.MovementType == FinancialMovementType.SupplierRefund ? refundAlloc : payAlloc;
            target[allocation.SupplierPayableId] = target.GetValueOrDefault(allocation.SupplierPayableId) + allocation.Amount;
        }
        var adjustmentByPayable = data.Adjustments.Where(x => x.CreatedAtUtc < asOfEndUtc)
            .GroupBy(x => x.SupplierPayableId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        // Overpayment credit rows carry OriginalAmount 0; the credit created
        // by the payment (amount − allocations) is their opening negative lot.
        var creditCreatedByRow = new Dictionary<Guid, decimal>();
        foreach (var payable in data.Payables)
        {
            if (!payable.SourceDocumentId.StartsWith("SUPPLIER-CREDIT:", StringComparison.Ordinal)) continue;
            var movementKey = payable.SourceDocumentId["SUPPLIER-CREDIT:".Length..];
            var movement = data.Movements.FirstOrDefault(x =>
                x.Id.ToString("N").Equals(movementKey, StringComparison.OrdinalIgnoreCase));
            if (movement is null || reversedMovementIds.Contains(movement.Id)) continue;
            var allocated = data.Allocations
                .Where(x => x.AccountMovementId == movement.Id && x.CreatedAtUtc < asOfEndUtc)
                .Sum(x => x.Amount);
            creditCreatedByRow[payable.Id] = Math.Abs(movement.Amount) - allocated;
        }
        return data.Payables.Where(x => x.CreatedAtUtc < asOfEndUtc)
            .Select(x => new PayableLot(x.Id, x.SupplierId,
                x.OriginalAmount
                    - payAlloc.GetValueOrDefault(x.Id)
                    + refundAlloc.GetValueOrDefault(x.Id)
                    - adjustmentByPayable.GetValueOrDefault(x.Id)
                    - creditCreatedByRow.GetValueOrDefault(x.Id),
                x.BusinessDate, x.CreatedAtUtc, x.SourceDocumentId))
            .Where(x => x.Remaining != 0m)
            .GroupBy(x => x.SupplierId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.PayableId).ToList());
    }

    /// <summary>Net one supplier's lots: the smaller side offsets the oldest
    /// lots of the larger side first (FIFO), so aging/oldest age describe the
    /// net علينا/لنا, never the gross lots.</summary>
    private static (decimal Signed, List<PayableLot> NetLots) NetSupplierLots(List<PayableLot>? lots)
    {
        if (lots is null || lots.Count == 0) return (0m, []);
        var signed = lots.Sum(x => x.Remaining);
        if (signed == 0m) return (0m, []);
        var main = lots.Where(x => signed > 0m ? x.Remaining > 0m : x.Remaining < 0m)
            .Select(x => x with { Remaining = Math.Abs(x.Remaining) }).ToList();
        var offset = Math.Abs(signed) == main.Sum(x => x.Remaining)
            ? 0m
            : main.Sum(x => x.Remaining) - Math.Abs(signed);
        for (var i = 0; i < main.Count && offset > 0m; i++)
        {
            var take = Math.Min(offset, main[i].Remaining);
            offset -= take;
            main[i] = main[i] with { Remaining = main[i].Remaining - take };
        }
        return (signed, main.Where(x => x.Remaining > 0m).ToList());
    }

    private static int LotAgeDays(DateOnly asOf, DateOnly lotDate)
        => Math.Max(0, asOf.DayNumber - lotDate.DayNumber);

    private static int AgingBucketIndex(int ageDays)
        => ageDays <= 30 ? 0 : ageDays <= 60 ? 1 : ageDays <= 90 ? 2 : ageDays <= 180 ? 3 : 4;

    private static readonly string[] AgingBucketKeys = ["0-30", "31-60", "61-90", "91-180", "over-180"];
    private static readonly string[] AgingBucketLabels = ["0–30 يوم", "31–60 يوم", "61–90 يوم", "91–180 يوم", "أكتر من 180 يوم"];

    private async Task<Dictionary<Guid, string>> UnitNamesAsync(IEnumerable<Guid> unitIds, CancellationToken ct)
    {
        var ids = unitIds.Distinct().ToArray();
        return ids.Length == 0 ? [] : await db.UnitDefinitions.AsNoTracking()
            .Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
    }

    private async Task<Dictionary<Guid, string>> UserNamesAsync(IEnumerable<Guid?> userIds, CancellationToken ct)
    {
        var ids = userIds.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        return ids.Length == 0 ? [] : await db.UserAccounts.AsNoTracking()
            .Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
    }

    // ---------- Suppliers report ----------

    public async Task<SuppliersReportResult> ReadSuppliersReportAsync(SuppliersReportQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection, "lastactivity",
            ["lastactivity", "name", "balance", "dueto", "duefrom", "periodpurchases",
             "periodpayments", "oldestage", "utilization", "created"]);
        var fromUtc = Calendar.GetStartOfBusinessDateUtc(query.From);
        var toUtc = Calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var suppliers = await db.Suppliers.AsNoTracking().ToListAsync(ct);
            var finance = await LoadSupplierFinanceAsync(ct);
            var lotsBySupplier = LotsAsOf(finance, toUtc);

            var purchases = await db.PurchaseDocuments.AsNoTracking()
                .Where(x => x.Status == PurchaseDocumentStatus.Posted)
                .Select(x => new { x.Id, x.SupplierId, x.InvoiceDate, x.GrandTotal, x.PaidAmount, x.PostedAtUtc, x.CreatedAtUtc })
                .ToListAsync(ct);
            var receipts = await (from line in db.GoodsReceiptLines.AsNoTracking()
                                  join receipt in db.GoodsReceipts.AsNoTracking() on line.GoodsReceiptId equals receipt.Id
                                  join document in db.PurchaseDocuments.AsNoTracking() on receipt.PurchaseDocumentId equals document.Id
                                  where receipt.Status == GoodsReceiptStatus.Posted
                                  select new
                                  {
                                      document.SupplierId, receipt.Id, receipt.PostedAtUtc,
                                      line.UnitDefinitionId, line.QuantityText, line.BonusQuantityText, line.CostAmount,
                                  }).ToListAsync(ct);
            var returns = await db.PurchaseReturnDocuments.AsNoTracking()
                .Where(x => x.Status == PurchaseReturnStatus.Posted)
                .Select(x => new { x.Id, x.SupplierId, x.PostedAtUtc, x.CreatedAtUtc, x.FinancialStatus })
                .ToListAsync(ct);
            var returnCreditById = finance.Adjustments
                .GroupBy(x => x.SourceDocumentId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount), StringComparer.Ordinal);
            var unitNames = await UnitNamesAsync(receipts.Select(x => x.UnitDefinitionId), ct);

            var rows = suppliers.Select(supplier =>
            {
                var (signed, netLots) = NetSupplierLots(lotsBySupplier.GetValueOrDefault(supplier.Id));
                var oldest = netLots.Count == 0 ? null : netLots.MinBy(x => x.BusinessDate);
                var periodPurchases = purchases.Where(x => x.SupplierId == supplier.Id
                    && x.InvoiceDate >= query.From && x.InvoiceDate <= query.To).ToArray();
                var periodReceiptLines = receipts.Where(x => x.SupplierId == supplier.Id
                    && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < toUtc).ToArray();
                var bonusLines = periodReceiptLines.Where(x => !Qty(x.BonusQuantityText).IsZero).ToArray();
                var bonusValue = 0m;
                var bonusUnknown = 0;
                foreach (var line in bonusLines)
                {
                    var paid = Qty(line.QuantityText);
                    var bonus = Qty(line.BonusQuantityText);
                    if (line.CostAmount.HasValue && paid.Add(bonus).TryToDecimal(out var totalQty) && totalQty > 0m
                        && bonus.TryToDecimal(out var bonusQty))
                        bonusValue += Math.Round(line.CostAmount.Value * bonusQty / totalQty, 4, MidpointRounding.AwayFromZero);
                    else bonusUnknown++;
                }
                var supplierMovements = finance.Movements
                    .Where(x => MovementSupplierId(finance, x) == supplier.Id).ToArray();
                decimal PeriodMovement(FinancialMovementType type) => supplierMovements
                    .Where(x => x.MovementType == type && x.BusinessDate >= query.From && x.BusinessDate <= query.To)
                    .Sum(x => Math.Abs(x.Amount));
                var paymentReversals = supplierMovements
                    .Where(x => x.MovementType == FinancialMovementType.Reversal
                        && x.ReversesMovementId.HasValue
                        && finance.MovementById.TryGetValue(x.ReversesMovementId.Value, out var original)
                        && original.MovementType == FinancialMovementType.SupplierPayment
                        && x.BusinessDate >= query.From && x.BusinessDate <= query.To)
                    .Sum(x => Math.Abs(x.Amount));
                var periodReturns = returns.Where(x => x.SupplierId == supplier.Id
                    && (x.PostedAtUtc ?? x.CreatedAtUtc) >= fromUtc && (x.PostedAtUtc ?? x.CreatedAtUtc) < toUtc).ToArray();
                DateTimeOffset? Last(IEnumerable<DateTimeOffset?> values)
                    => values.Where(x => x.HasValue && x.Value < toUtc).Max();
                var lastPurchase = Last(purchases.Where(x => x.SupplierId == supplier.Id)
                    .Select(x => x.PostedAtUtc ?? (DateTimeOffset?)x.CreatedAtUtc));
                var lastPayment = Last(supplierMovements
                    .Where(x => x.MovementType == FinancialMovementType.SupplierPayment)
                    .Select(x => (DateTimeOffset?)x.CreatedAtUtc));
                var lastRefund = Last(supplierMovements
                    .Where(x => x.MovementType == FinancialMovementType.SupplierRefund)
                    .Select(x => (DateTimeOffset?)x.CreatedAtUtc));
                var lastReturn = Last(returns.Where(x => x.SupplierId == supplier.Id)
                    .Select(x => x.PostedAtUtc ?? (DateTimeOffset?)x.CreatedAtUtc));
                var paymentsGross = PeriodMovement(FinancialMovementType.SupplierPayment);
                return new SupplierReportRow(
                    supplier.Id, supplier.Code, supplier.NameAr, supplier.NameEn, supplier.Lifecycle.ToString(),
                    supplier.Phone, supplier.Mobile, supplier.Telephone, supplier.Address, supplier.CreatedAtUtc,
                    signed, Math.Max(signed, 0m), Math.Max(-signed, 0m), SupplierDirection(signed),
                    supplier.MaxPayableLimit, SupplierLimitState(supplier.MaxPayableLimit, signed),
                    SupplierUtilization(supplier.MaxPayableLimit, signed),
                    oldest is null ? null : LotAgeDays(query.To, oldest.BusinessDate),
                    oldest?.BusinessDate,
                    lastPurchase, lastPayment, lastRefund, lastReturn,
                    Last([lastPurchase, lastPayment, lastRefund, lastReturn]),
                    periodPurchases.Length, periodPurchases.Sum(x => x.GrandTotal),
                    periodPurchases.Sum(x => x.PaidAmount),
                    periodReceiptLines.Select(x => x.Id).Distinct().Count(),
                    periodReceiptLines.Where(x => x.CostAmount.HasValue).Sum(x => x.CostAmount!.Value),
                    periodReceiptLines.Count(x => !x.CostAmount.HasValue),
                    paymentsGross, paymentReversals, paymentsGross - paymentReversals,
                    PeriodMovement(FinancialMovementType.SupplierRefund),
                    periodReturns.Length,
                    periodReturns.Sum(x => returnCreditById.GetValueOrDefault(x.Id.ToString())),
                    periodReturns.Count(x => x.FinancialStatus != "SupplierCreditPosted"),
                    UnitQuantities(bonusLines.Select(x => (x.UnitDefinitionId,
                        unitNames.GetValueOrDefault(x.UnitDefinitionId, "وحدة غير متاحة"), Qty(x.BonusQuantityText)))),
                    bonusValue, bonusUnknown);
            }).ToList();

            var search = query.Search?.Trim();
            IEnumerable<SupplierReportRow> filtered = rows;
            if (!string.IsNullOrEmpty(search))
                filtered = filtered.Where(x => x.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (x.NameEn?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || x.Code.Contains(search, StringComparison.OrdinalIgnoreCase));
            filtered = (query.Status?.Trim().ToLowerInvariant()) switch
            {
                null or "" or "all" => filtered,
                "active" => filtered.Where(x => x.Lifecycle == "Active"),
                "inactive" => filtered.Where(x => x.Lifecycle == "Inactive"),
                "blocked" => filtered.Where(x => x.Lifecycle == "Blocked"),
                _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة المورد غير صالحة."] }),
            };
            filtered = (query.Direction?.Trim()) switch
            {
                null or "" or "all" => filtered,
                "dueTo" => filtered.Where(x => x.Direction == "dueTo"),
                "dueFrom" => filtered.Where(x => x.Direction == "dueFrom"),
                "settled" => filtered.Where(x => x.Direction == "settled"),
                "withBalance" => filtered.Where(x => x.Direction != "settled"),
                _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["direction"] = ["اتجاه الرصيد غير صالح."] }),
            };
            filtered = (query.LimitState?.Trim()) switch
            {
                null or "" or "all" => filtered,
                "open" => filtered.Where(x => x.LimitState == "open"),
                "withLimit" => filtered.Where(x => x.LimitState != "open"),
                "over" => filtered.Where(x => x.LimitState == "over"),
                "near" => filtered.Where(x => x.LimitState == "near"),
                "within" => filtered.Where(x => x.LimitState == "within"),
                _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["limitState"] = ["حالة الحد غير صالحة."] }),
            };
            var list = filtered.ToList();

            IOrderedEnumerable<SupplierReportRow> ordered = sort switch
            {
                "name" => descending ? list.OrderByDescending(x => x.NameAr) : list.OrderBy(x => x.NameAr),
                "balance" => descending ? list.OrderByDescending(x => x.SignedBalance) : list.OrderBy(x => x.SignedBalance),
                "dueto" => descending ? list.OrderByDescending(x => x.DueToSupplier) : list.OrderBy(x => x.DueToSupplier),
                "duefrom" => descending ? list.OrderByDescending(x => x.DueFromSupplier) : list.OrderBy(x => x.DueFromSupplier),
                "periodpurchases" => descending ? list.OrderByDescending(x => x.PeriodPurchasesValue) : list.OrderBy(x => x.PeriodPurchasesValue),
                "periodpayments" => descending ? list.OrderByDescending(x => x.PeriodPaymentsNet) : list.OrderBy(x => x.PeriodPaymentsNet),
                "oldestage" => descending ? list.OrderByDescending(x => x.OldestBalanceAgeDays ?? -1) : list.OrderBy(x => x.OldestBalanceAgeDays ?? int.MaxValue),
                "utilization" => descending ? list.OrderByDescending(x => x.UtilizationPercent ?? -1m) : list.OrderBy(x => x.UtilizationPercent ?? decimal.MaxValue),
                "created" => descending ? list.OrderByDescending(x => x.CreatedAtUtc) : list.OrderBy(x => x.CreatedAtUtc),
                _ => descending
                    ? list.OrderByDescending(x => x.LastActivityAtUtc ?? DateTimeOffset.MinValue)
                    : list.OrderBy(x => x.LastActivityAtUtc ?? DateTimeOffset.MaxValue),
            };
            var sorted = ordered.ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.Id).ToList();

            var filteredIds = list.Select(x => x.Id).ToHashSet();
            var undated = finance.Movements.Where(x => x.BusinessDate is null
                && MovementSupplierId(finance, x) is Guid sid && filteredIds.Contains(sid)
                && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toUtc).ToArray();
            var undatedNet = undated.Where(x => x.MovementType == FinancialMovementType.SupplierPayment).Sum(x => Math.Abs(x.Amount))
                - undated.Where(x => x.MovementType == FinancialMovementType.Reversal).Sum(x => Math.Abs(x.Amount));

            var totals = new SuppliersReportTotals(
                list.Count,
                list.Count(x => x.Lifecycle == "Active"),
                list.Count(x => x.Lifecycle == "Inactive"),
                list.Count(x => x.Lifecycle == "Blocked"),
                list.Count(x => x.Direction == "dueTo"),
                list.Count(x => x.Direction == "dueFrom"),
                list.Count(x => x.Direction == "settled"),
                list.Sum(x => x.DueToSupplier), list.Sum(x => x.DueFromSupplier),
                list.Sum(x => x.SignedBalance),
                list.Count(x => x.LimitState == "over"),
                list.Count(x => x.LimitState == "near"),
                list.Count(x => x.LimitState == "open"),
                list.Count(x => x.LimitState != "open"),
                list.Sum(x => x.PeriodInvoiceCount), list.Sum(x => x.PeriodPurchasesValue),
                list.Sum(x => x.PeriodPaidOnInvoices),
                list.Sum(x => x.PeriodReceiptCount), list.Sum(x => x.PeriodReceivedValueKnown),
                list.Sum(x => x.PeriodReceivedUnknownLines),
                list.Sum(x => x.PeriodPaymentsGross), list.Sum(x => x.PeriodPaymentReversals),
                list.Sum(x => x.PeriodPaymentsNet), list.Sum(x => x.PeriodRefunds),
                list.Sum(x => x.PeriodReturnCount), list.Sum(x => x.PeriodReturnCredit),
                list.Sum(x => x.PeriodUnresolvedReturns),
                UnitQuantities(list.SelectMany(x => x.PeriodBonusQuantities)
                    .Select(x => (x.UnitId, x.UnitNameAr, Qty(x.QuantityText)))),
                list.Sum(x => x.PeriodBonusValueKnown), list.Sum(x => x.PeriodBonusUnknownLines),
                undated.Count(x => x.MovementType == FinancialMovementType.SupplierPayment), undatedNet);

            var page = Math.Max(1, query.Page);
            var items = sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray();
            return new SuppliersReportResult(items, page, query.PageSize, sorted.Count, totals,
                list.Where(x => x.DueToSupplier > 0m).OrderByDescending(x => x.DueToSupplier).ThenBy(x => x.Id)
                    .Take(5).Select(x => new SupplierTopEntry(x.Id, x.NameAr, x.Code, x.DueToSupplier)).ToArray(),
                list.Where(x => x.PeriodPurchasesValue > 0m).OrderByDescending(x => x.PeriodPurchasesValue).ThenBy(x => x.Id)
                    .Take(5).Select(x => new SupplierTopEntry(x.Id, x.NameAr, x.Code, x.PeriodPurchasesValue)).ToArray());
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }

    // ---------- Aging ----------

    public async Task<SupplierAgingResult> ReadSupplierAgingAsync(SupplierAgingQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection, "oldestage",
            ["oldestage", "name", "balance", "dueto", "duefrom"]);
        var asOfEndUtc = Calendar.GetStartOfBusinessDateUtc(query.AsOf.AddDays(1));
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var suppliers = await db.Suppliers.AsNoTracking().ToListAsync(ct);
            var finance = await LoadSupplierFinanceAsync(ct);
            var lotsBySupplier = LotsAsOf(finance, asOfEndUtc);
            var rows = suppliers.Select(supplier =>
            {
                var (signed, netLots) = NetSupplierLots(lotsBySupplier.GetValueOrDefault(supplier.Id));
                var dueToBuckets = new decimal[5];
                var dueFromBuckets = new decimal[5];
                foreach (var lot in netLots)
                {
                    var bucket = AgingBucketIndex(LotAgeDays(query.AsOf, lot.BusinessDate));
                    if (signed > 0m) dueToBuckets[bucket] += lot.Remaining;
                    else dueFromBuckets[bucket] += lot.Remaining;
                }
                var oldest = netLots.Count == 0 ? null : netLots.MinBy(x => x.BusinessDate);
                return new SupplierAgingRow(supplier.Id, supplier.Code, supplier.NameAr,
                    supplier.Lifecycle.ToString(), SupplierDirection(signed), signed,
                    Math.Max(signed, 0m), Math.Max(-signed, 0m), dueToBuckets, dueFromBuckets,
                    oldest is null ? null : LotAgeDays(query.AsOf, oldest.BusinessDate),
                    oldest?.BusinessDate);
            }).ToList();

            var search = query.Search?.Trim();
            IEnumerable<SupplierAgingRow> filtered = rows;
            if (!string.IsNullOrEmpty(search))
                filtered = filtered.Where(x => x.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || x.Code.Contains(search, StringComparison.OrdinalIgnoreCase));
            filtered = (query.Status?.Trim().ToLowerInvariant()) switch
            {
                null or "" or "all" => filtered,
                "active" => filtered.Where(x => x.Lifecycle == "Active"),
                "inactive" => filtered.Where(x => x.Lifecycle == "Inactive"),
                "blocked" => filtered.Where(x => x.Lifecycle == "Blocked"),
                _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة المورد غير صالحة."] }),
            };
            filtered = (query.Direction?.Trim()) switch
            {
                null or "" or "all" => filtered,
                "dueTo" => filtered.Where(x => x.Direction == "dueTo"),
                "dueFrom" => filtered.Where(x => x.Direction == "dueFrom"),
                "settled" => filtered.Where(x => x.Direction == "settled"),
                "withBalance" => filtered.Where(x => x.Direction != "settled"),
                _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["direction"] = ["اتجاه الرصيد غير صالح."] }),
            };
            var list = filtered.ToList();
            IOrderedEnumerable<SupplierAgingRow> ordered = sort switch
            {
                "name" => descending ? list.OrderByDescending(x => x.NameAr) : list.OrderBy(x => x.NameAr),
                "balance" => descending ? list.OrderByDescending(x => x.SignedBalance) : list.OrderBy(x => x.SignedBalance),
                "dueto" => descending ? list.OrderByDescending(x => x.DueToSupplier) : list.OrderBy(x => x.DueToSupplier),
                "duefrom" => descending ? list.OrderByDescending(x => x.DueFromSupplier) : list.OrderBy(x => x.DueFromSupplier),
                _ => descending
                    ? list.OrderByDescending(x => x.OldestBalanceAgeDays ?? -1)
                    : list.OrderBy(x => x.OldestBalanceAgeDays ?? int.MaxValue),
            };
            var sorted = ordered.ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.Id).ToList();
            var buckets = Enumerable.Range(0, 5).Select(i => new SupplierAgingBucket(
                AgingBucketKeys[i], AgingBucketLabels[i],
                list.Sum(x => x.DueToBuckets[i]), list.Count(x => x.DueToBuckets[i] > 0m),
                list.Sum(x => x.DueFromBuckets[i]), list.Count(x => x.DueFromBuckets[i] > 0m))).ToArray();
            var page = Math.Max(1, query.Page);
            return new SupplierAgingResult(buckets,
                list.Sum(x => x.DueToSupplier), list.Count(x => x.Direction == "dueTo"),
                list.Sum(x => x.DueFromSupplier), list.Count(x => x.Direction == "dueFrom"),
                list.Sum(x => x.SignedBalance),
                sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
                page, query.PageSize, sorted.Count);
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }

    // ---------- Statement (temporal ledger) ----------

    private sealed record LedgerEvent(
        string Id, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
        DateOnly? BusinessDate, bool IsUndated, Guid? DocumentId, string? DocumentNumber,
        decimal? DocumentTotal, decimal Effect, string? Method, string? AccountName,
        Guid? EmployeeUserId, string? EmployeeName, string? DetailAr, string SearchText);

    public async Task<SupplierStatementResult> ReadSupplierStatementAsync(SupplierStatementQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R11Sort(query.SortBy, query.SortDirection, "occurred",
            ["occurred", "effect", "runningbalance"]);
        var fromUtc = Calendar.GetStartOfBusinessDateUtc(query.From);
        var toUtc = Calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        using var snapshot = await R11SnapshotAsync(ct);
        try
        {
            var supplier = await db.Suppliers.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == query.SupplierId, ct)
                ?? throw new ApplicationNotFoundException("المورد غير موجود.");
            var finance = await LoadSupplierFinanceAsync(ct);
            var purchases = await db.PurchaseDocuments.AsNoTracking()
                .Where(x => x.SupplierId == supplier.Id).ToListAsync(ct);
            var purchaseById = purchases.ToDictionary(x => x.Id);
            var returnDocs = await db.PurchaseReturnDocuments.AsNoTracking()
                .Where(x => x.SupplierId == supplier.Id).ToListAsync(ct);
            var returnById = returnDocs.ToDictionary(x => x.Id);
            var accounts = await db.FinancialAccounts.AsNoTracking()
                .ToDictionaryAsync(x => x.Id, x => x, ct);
            var userNames = await UserNamesAsync(
                purchases.Select(x => x.PostedByUserId ?? x.CreatedByUserId)
                    .Concat(returnDocs.Select(x => x.CreatedByUserId))
                    .Concat(finance.Movements.Select(x => x.ActorUserId)), ct);

            var events = new List<LedgerEvent>();
            foreach (var payable in finance.Payables.Where(x => x.SupplierId == supplier.Id))
            {
                if (payable.SourceDocumentId.StartsWith("SUPPLIER-CREDIT:", StringComparison.Ordinal))
                    continue; // overpayment credit is part of its payment event
                if (payable.SourceDocumentId.StartsWith("OPENING:", StringComparison.Ordinal))
                {
                    events.Add(new LedgerEvent($"opening:{payable.Id:N}", "opening", "رصيد أول المدة المعتمد",
                        payable.CreatedAtUtc, payable.BusinessDate, false, null, null,
                        payable.OriginalAmount, payable.OriginalAmount, null, null, null, null,
                        "رصيد افتتاحي معتمد للمورد", "رصيد أول المدة"));
                    continue;
                }
                var sourceId = payable.SourceDocumentId.Split(':')[0];
                if (Guid.TryParse(sourceId, out var purchaseId) && purchaseById.TryGetValue(purchaseId, out var purchase))
                {
                    var isEdit = payable.SourceDocumentId.Contains(":edit:", StringComparison.Ordinal);
                    var modeLabel = purchase.PaymentMode switch
                    {
                        "Cash" => "كاش",
                        "Partial" => "جزئي",
                        _ => "آجل",
                    };
                    var detail = isEdit
                        ? "زيادة مستحق بعد تعديل فاتورة مرحلة"
                        : purchase.PaymentMode == "Cash"
                            ? $"فاتورة كاش مسددة عند الاستلام بمبلغ {FmtMoney(purchase.PaidAmount)} جنيه — لا زيادة صافية في علينا بعد دفعتها"
                            : purchase.PaymentMode == "Partial"
                                ? $"فاتورة جزئي: مدفوع منها {FmtMoney(purchase.PaidAmount)} جنيه عند الاستلام"
                                : "فاتورة آجل تزود علينا للمورد";
                    events.Add(new LedgerEvent($"payable:{payable.Id:N}",
                        isEdit ? "adjustmentIncrease" : "purchase",
                        isEdit ? "تسوية زيادة بعد تعديل فاتورة" : $"فاتورة شراء {modeLabel}",
                        payable.CreatedAtUtc, payable.BusinessDate, false,
                        purchase.Id, purchase.InvoiceNumber,
                        isEdit ? payable.OriginalAmount : purchase.GrandTotal,
                        payable.OriginalAmount, purchase.PaymentMode, null,
                        purchase.PostedByUserId ?? purchase.CreatedByUserId,
                        userNames.GetValueOrDefault(purchase.PostedByUserId ?? purchase.CreatedByUserId ?? Guid.Empty),
                        detail, $"{purchase.InvoiceNumber} {purchase.SupplierInvoiceNumber}"));
                    continue;
                }
                events.Add(new LedgerEvent($"payable:{payable.Id:N}", "otherPayable", "مستحق مورد آخر",
                    payable.CreatedAtUtc, payable.BusinessDate, false, null, payable.SourceDocumentId,
                    payable.OriginalAmount, payable.OriginalAmount, null, null, null, null,
                    "مستحق مسجل من غير فاتورة شراء مرتبطة في التقرير", payable.SourceDocumentId));
            }

            foreach (var adjustment in finance.Adjustments
                .Where(x => finance.PayableById.TryGetValue(x.SupplierPayableId, out var p) && p.SupplierId == supplier.Id))
            {
                if (Guid.TryParse(adjustment.SourceDocumentId, out var returnId)
                    && returnById.TryGetValue(returnId, out var returnDoc))
                {
                    var invoice = purchaseById.GetValueOrDefault(returnDoc.PurchaseDocumentId);
                    events.Add(new LedgerEvent($"adjustment:{adjustment.Id:N}", "returnCredit",
                        "مرتجع مشتريات — رصيد دائن للمورد",
                        adjustment.CreatedAtUtc, Calendar.GetBusinessDate(adjustment.CreatedAtUtc), false,
                        returnDoc.Id, invoice?.InvoiceNumber, adjustment.Amount, -adjustment.Amount,
                        null, null, returnDoc.CreatedByUserId,
                        userNames.GetValueOrDefault(returnDoc.CreatedByUserId ?? Guid.Empty),
                        returnDoc.Reason, $"{invoice?.InvoiceNumber} مرتجع {returnDoc.Reason}"));
                }
                else
                {
                    events.Add(new LedgerEvent($"adjustment:{adjustment.Id:N}", "adjustmentDecrease",
                        "تسوية تخفيض مستحق مورد",
                        adjustment.CreatedAtUtc, Calendar.GetBusinessDate(adjustment.CreatedAtUtc), false,
                        Guid.TryParse(adjustment.SourceDocumentId, out var docId) ? docId : null,
                        null, adjustment.Amount, -adjustment.Amount, null, null, null, null,
                        adjustment.Reason, adjustment.Reason));
                }
            }

            foreach (var movement in finance.Movements
                .Where(x => MovementSupplierId(finance, x) == supplier.Id))
            {
                var account = accounts.GetValueOrDefault(movement.AccountId);
                var method = account?.Type.ToString();
                var allocations = finance.Allocations.Where(x => x.AccountMovementId == movement.Id).ToArray();
                var allocated = allocations.Sum(x => x.Amount);
                var amount = Math.Abs(movement.Amount);
                string kind, label, detail;
                decimal effect;
                if (movement.MovementType == FinancialMovementType.SupplierPayment)
                {
                    kind = "payment"; label = "دفعة للمورد"; effect = -amount;
                    var credit = amount - allocated;
                    detail = credit > 0m
                        ? $"موزعة {FmtMoney(allocated)} جنيه على فواتير، والزيادة {FmtMoney(credit)} جنيه بقت لنا عند المورد"
                        : $"موزعة على {allocations.Length} مستحق";
                    if (!string.IsNullOrWhiteSpace(movement.OperatorReference))
                        detail += $" · مرجع: {movement.OperatorReference}";
                }
                else if (movement.MovementType == FinancialMovementType.SupplierRefund)
                {
                    kind = "refund"; label = "رد نقدي من المورد"; effect = amount;
                    detail = "رد من رصيد لنا عند المورد إلى حساب الصيدلية";
                    if (!string.IsNullOrWhiteSpace(movement.OperatorReference))
                        detail += $" · مرجع: {movement.OperatorReference}";
                }
                else
                {
                    var original = movement.ReversesMovementId.HasValue
                        ? finance.MovementById.GetValueOrDefault(movement.ReversesMovementId.Value) : null;
                    var wasPayment = original?.MovementType == FinancialMovementType.SupplierPayment;
                    kind = "reversal";
                    label = wasPayment ? "عكس دفعة مورد" : "عكس رد مورد";
                    effect = wasPayment ? amount : -amount;
                    detail = movement.Reason ?? "حركة عكسية مرتبطة بالحركة الأصلية";
                }
                events.Add(new LedgerEvent($"movement:{movement.Id:N}", kind, label,
                    movement.CreatedAtUtc, movement.BusinessDate, movement.BusinessDate is null,
                    movement.Id, movement.OperatorReference, amount, effect,
                    method, account?.Name, movement.ActorUserId,
                    userNames.GetValueOrDefault(movement.ActorUserId ?? Guid.Empty),
                    detail, $"{label} {movement.OperatorReference} {movement.Reason}"));
            }

            // Same-instant cash purchase: the invoice lands before its
            // immediate payment, so the running balance never dips negative
            // between the pair.
            static int KindPriority(string kind) => kind switch
            {
                "opening" or "purchase" or "otherPayable" or "adjustmentIncrease" => 0,
                "returnCredit" or "adjustmentDecrease" => 1,
                "payment" or "refund" => 2,
                _ => 3,
            };
            var chronological = events
                .OrderBy(x => x.OccurredAtUtc).ThenBy(x => KindPriority(x.Kind))
                .ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
            var opening = chronological.Where(x => x.OccurredAtUtc < fromUtc).Sum(x => x.Effect);
            var running = opening;
            var periodRows = new List<SupplierStatementRow>();
            foreach (var ledgerEvent in chronological.Where(x => x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < toUtc))
            {
                running += ledgerEvent.Effect;
                periodRows.Add(new SupplierStatementRow(ledgerEvent.Id, ledgerEvent.Kind, ledgerEvent.LabelAr,
                    ledgerEvent.OccurredAtUtc, ledgerEvent.BusinessDate, ledgerEvent.IsUndated,
                    ledgerEvent.DocumentId, ledgerEvent.DocumentNumber, ledgerEvent.DocumentTotal,
                    ledgerEvent.Effect, running, ledgerEvent.Method, ledgerEvent.AccountName,
                    ledgerEvent.EmployeeUserId, ledgerEvent.EmployeeName, ledgerEvent.DetailAr));
            }
            var closing = running;
            var periodEffect = periodRows.Sum(x => x.Effect);

            IEnumerable<SupplierStatementRow> filtered = periodRows;
            var kindFilter = query.Kind?.Trim();
            if (!string.IsNullOrEmpty(kindFilter) && kindFilter != "all")
                filtered = filtered.Where(x => x.Kind == kindFilter);
            var search = query.Search?.Trim();
            if (!string.IsNullOrEmpty(search))
            {
                var searchById = chronological.ToDictionary(x => x.Id, x => x.SearchText);
                filtered = filtered.Where(x => x.LabelAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (x.DocumentNumber?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.DetailAr?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || searchById.GetValueOrDefault(x.Id, "").Contains(search, StringComparison.OrdinalIgnoreCase));
            }
            var list = filtered.ToList();
            IOrderedEnumerable<SupplierStatementRow> ordered = sort switch
            {
                "effect" => descending ? list.OrderByDescending(x => x.Effect) : list.OrderBy(x => x.Effect),
                "runningbalance" => descending ? list.OrderByDescending(x => x.RunningBalance) : list.OrderBy(x => x.RunningBalance),
                _ => descending ? list.OrderByDescending(x => x.OccurredAtUtc) : list.OrderBy(x => x.OccurredAtUtc),
            };
            var sorted = (sort == "occurred" && !descending
                ? ordered.ThenBy(x => KindPriority(x.Kind))
                : ordered.ThenByDescending(x => x.OccurredAtUtc))
                .ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
            var page = Math.Max(1, query.Page);
            var signedNow = closing;
            return new SupplierStatementResult(supplier.Id, supplier.Code, supplier.NameAr,
                supplier.Lifecycle.ToString(), supplier.Phone, supplier.Mobile,
                supplier.MaxPayableLimit, SupplierLimitState(supplier.MaxPayableLimit, signedNow),
                opening, periodEffect, closing,
                periodRows.Where(x => x.Effect > 0m).Sum(x => x.Effect),
                periodRows.Where(x => x.Effect < 0m).Sum(x => -x.Effect),
                periodRows.Count,
                sorted.Skip((page - 1) * query.PageSize).Take(query.PageSize).ToArray(),
                page, query.PageSize, sorted.Count);
        }
        finally { await CommitR11SnapshotAsync(snapshot, ct); }
    }

    private static string FmtMoney(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    // ---------- Options for searchable comboboxes ----------

    public async Task<IReadOnlyList<ReportSupplierOption>> ReadSupplierOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct = default)
    {
        var term = search?.Trim();
        var query = db.Suppliers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(term))
            query = query.Where(x => x.NameAr.Contains(term) || x.Code.Contains(term)
                || (x.NameEn != null && x.NameEn.Contains(term)));
        var rows = await query.OrderBy(x => x.NameAr).ThenBy(x => x.Id)
            .Take(Math.Clamp(limit, 1, 50))
            .Select(x => new ReportSupplierOption(x.Id, x.Code, x.NameAr, x.Lifecycle.ToString()))
            .ToListAsync(ct);
        if (selectedId.HasValue && rows.All(x => x.Id != selectedId.Value))
        {
            var selected = await db.Suppliers.AsNoTracking()
                .Where(x => x.Id == selectedId.Value)
                .Select(x => new ReportSupplierOption(x.Id, x.Code, x.NameAr, x.Lifecycle.ToString()))
                .SingleOrDefaultAsync(ct);
            if (selected is not null) rows.Insert(0, selected);
        }
        return rows;
    }

    public async Task<IReadOnlyList<ReportProductOption>> ReadProductOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct = default)
    {
        var term = search?.Trim();
        var query = db.CatalogProducts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(term))
            query = query.Where(x => x.NameAr.Contains(term)
                || (x.NameEn != null && x.NameEn.Contains(term))
                || db.ProductIdentifiers.Any(identifier =>
                    identifier.CatalogProductId == x.Id
                    && identifier.NormalizedValue == term.ToLowerInvariant()));
        var rows = await query.OrderBy(x => x.NameAr).ThenBy(x => x.Id)
            .Take(Math.Clamp(limit, 1, 50))
            .Select(x => new ReportProductOption(x.Id, x.NameAr, x.NameEn))
            .ToListAsync(ct);
        if (selectedId.HasValue && rows.All(x => x.Id != selectedId.Value))
        {
            var selected = await db.CatalogProducts.AsNoTracking()
                .Where(x => x.Id == selectedId.Value)
                .Select(x => new ReportProductOption(x.Id, x.NameAr, x.NameEn))
                .SingleOrDefaultAsync(ct);
            if (selected is not null) rows.Insert(0, selected);
        }
        return rows;
    }

    public async Task<IReadOnlyList<ReportUnitOption>> ReadUnitOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct = default)
    {
        var term = search?.Trim();
        var query = db.UnitDefinitions.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(term))
            query = query.Where(x => x.NameAr.Contains(term)
                || (x.NameEn != null && x.NameEn.Contains(term)));
        var rows = await query.OrderBy(x => x.NameAr).ThenBy(x => x.Id)
            .Take(Math.Clamp(limit, 1, 50))
            .Select(x => new ReportUnitOption(x.Id, x.NameAr))
            .ToListAsync(ct);
        if (selectedId.HasValue && rows.All(x => x.Id != selectedId.Value))
        {
            var selected = await db.UnitDefinitions.AsNoTracking()
                .Where(x => x.Id == selectedId.Value)
                .Select(x => new ReportUnitOption(x.Id, x.NameAr))
                .SingleOrDefaultAsync(ct);
            if (selected is not null) rows.Insert(0, selected);
        }
        return rows;
    }
}
