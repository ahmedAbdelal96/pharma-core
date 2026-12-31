using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

/// <summary>
/// R10 customers / statement / aging / collections. Definitions in metric
/// dictionary §10. Balance lots are reconstructed as of the period end from
/// posted events (receivable originals − collection allocations − return
/// adjustments − credit originals + credit consumptions), which is exactly
/// outstanding − remaining today, so every surface agrees for the same as-of.
/// </summary>
public sealed partial class CashFinancialReportingReader : ICustomerReportingReader
{
    private async Task<IDisposable?> R10SnapshotAsync(CancellationToken ct)
        => db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;

    private static async Task CommitR10SnapshotAsync(IDisposable? snapshot, CancellationToken ct)
    {
        if (snapshot is Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
            await tx.CommitAsync(ct);
        snapshot?.Dispose();
    }

    private static (string Sort, bool Descending) R10Sort(string? sortBy, string? direction, string fallback, string[] allowed)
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

    private sealed record Lot(Guid CustomerId, decimal Remaining, DateTimeOffset CreatedAtUtc);

    /// <summary>Open receivable/credit lots as of an instant, per customer.</summary>
    private async Task<(Dictionary<Guid, List<Lot>> Receivables, Dictionary<Guid, List<Lot>> Credits)>
        ReadLotsAsOfAsync(DateTimeOffset asOfEndUtc, CancellationToken ct)
    {
        var receivables = await db.CustomerReceivables.AsNoTracking()
            .Where(x => x.CreatedAtUtc < asOfEndUtc)
            .Select(x => new { x.Id, x.CustomerId, x.OriginalAmount, x.CreatedAtUtc })
            .ToListAsync(ct);
        var allocations = await db.CustomerCollectionAllocations.AsNoTracking()
            .Where(x => x.CreatedAtUtc < asOfEndUtc)
            .GroupBy(x => x.CustomerReceivableId)
            .Select(g => new { Id = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var adjustments = await db.CustomerReceivableAdjustments.AsNoTracking()
            .Where(x => x.CreatedAtUtc < asOfEndUtc)
            .GroupBy(x => x.CustomerReceivableId)
            .Select(g => new { Id = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var receivableLots = receivables
            .Select(x => new Lot(x.CustomerId,
                x.OriginalAmount - allocations.GetValueOrDefault(x.Id) - adjustments.GetValueOrDefault(x.Id),
                x.CreatedAtUtc))
            .Where(x => x.Remaining > 0m)
            .GroupBy(x => x.CustomerId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.CreatedAtUtc).ToList());

        var credits = await db.CustomerCreditEntries.AsNoTracking()
            .Where(x => x.CreatedAtUtc < asOfEndUtc)
            .Select(x => new { x.Id, x.CustomerId, x.OriginalAmount, x.CreatedAtUtc })
            .ToListAsync(ct);
        var consumptions = await db.CustomerCreditConsumptions.AsNoTracking()
            .Where(x => x.CreatedAtUtc < asOfEndUtc)
            .GroupBy(x => x.CustomerCreditEntryId)
            .Select(g => new { Id = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var creditLots = credits
            .Select(x => new Lot(x.CustomerId,
                x.OriginalAmount - consumptions.GetValueOrDefault(x.Id), x.CreatedAtUtc))
            .Where(x => x.Remaining > 0m)
            .GroupBy(x => x.CustomerId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.CreatedAtUtc).ToList());
        return (receivableLots, creditLots);
    }

    /// <summary>
    /// Net one customer's lots: the smaller side offsets the oldest lots of
    /// the larger side first (FIFO, same as collections), so aging and oldest
    /// age describe the net عليه/له, never the gross lots.
    /// </summary>
    private static (decimal Signed, List<Lot> NetLots) NetLots(List<Lot>? receivables, List<Lot>? credits)
    {
        var receivableTotal = receivables?.Sum(x => x.Remaining) ?? 0m;
        var creditTotal = credits?.Sum(x => x.Remaining) ?? 0m;
        var signed = receivableTotal - creditTotal;
        if (signed == 0m) return (0m, []);
        var lots = (signed > 0m ? receivables! : credits!)
            .Select(x => x with { }).ToList();
        var offset = signed > 0m ? creditTotal : receivableTotal;
        for (var i = 0; i < lots.Count && offset > 0m; i++)
        {
            var take = Math.Min(offset, lots[i].Remaining);
            offset -= take;
            lots[i] = lots[i] with { Remaining = lots[i].Remaining - take };
        }
        return (signed, lots.Where(x => x.Remaining > 0m).ToList());
    }

    private static string LimitState(decimal? limit, decimal signed) =>
        limit is null ? "open"
        : signed > limit.Value ? "over"
        : limit.Value > 0m && signed >= limit.Value * 0.8m ? "near"
        : "within";

    private static decimal? Utilization(decimal? limit, decimal signed) =>
        limit is > 0m ? Math.Round(Math.Max(signed, 0m) / limit.Value * 100m, 2) : null;

    private sealed class CommercialReturnSqlRow
    {
        public Guid CustomerId { get; set; }
        public decimal KnownCommercial { get; set; }
        public int UnknownLines { get; set; }
    }

    // Same commercial-return definition as R9 (cumulative allocation of the
    // original line net total); a line without an original link is unknown.
    private async Task<Dictionary<Guid, (decimal Known, int UnknownLines)>> ReadPeriodCommercialReturnsAsync(
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct)
    {
        const string sql = """
            WITH commercial_cumulative AS (
                SELECT return_line.id AS return_line_id, return_document.id AS return_id,
                       return_document.created_at_utc, return_document.document_number,
                       return_line.original_sale_line_id,
                       round(original.line_total *
                           sum(return_line.exact_quantity_numerator::numeric / return_line.exact_quantity_denominator::numeric)
                               OVER (PARTITION BY return_line.original_sale_line_id
                                     ORDER BY return_document.created_at_utc, return_document.document_number, return_line.id)
                           / nullif(original.exact_quantity_numerator::numeric / original.exact_quantity_denominator::numeric, 0), 4) AS cumulative_net_value
                FROM sale_return_lines return_line
                JOIN sale_returns return_document ON return_document.id = return_line.sale_return_id AND return_document.status = 'Posted'
                JOIN sale_lines original ON original.id = return_line.original_sale_line_id
            ), commercial_values AS (
                SELECT return_line_id, return_id, created_at_utc,
                       cumulative_net_value - coalesce(lag(cumulative_net_value) OVER (
                           PARTITION BY original_sale_line_id ORDER BY created_at_utc, document_number, return_line_id), 0)::numeric AS commercial_value
                FROM commercial_cumulative
            )
            SELECT r.customer_id AS "CustomerId",
                   coalesce(sum(cv.commercial_value), 0)::numeric AS "KnownCommercial",
                   count(*) FILTER (WHERE l.original_sale_line_id IS NULL)::int AS "UnknownLines"
            FROM sale_returns r
            JOIN sale_return_lines l ON l.sale_return_id = r.id
            LEFT JOIN commercial_values cv ON cv.return_line_id = l.id
            WHERE r.status = 'Posted' AND r.customer_id IS NOT NULL
              AND r.created_at_utc >= @fromUtc AND r.created_at_utc < @toUtc
            GROUP BY r.customer_id
            """;
        var rows = await db.Database.SqlQueryRaw<CommercialReturnSqlRow>(sql,
            new NpgsqlParameter("fromUtc", fromUtc), new NpgsqlParameter("toUtc", toUtc)).ToListAsync(ct);
        return rows.ToDictionary(x => x.CustomerId, x => (x.KnownCommercial, x.UnknownLines));
    }

    private static Guid? ParseCustomerSource(string sourceDocumentId) =>
        sourceDocumentId.StartsWith("CUSTOMER:", StringComparison.Ordinal)
        && Guid.TryParse(sourceDocumentId["CUSTOMER:".Length..], out var id) ? id : null;

    // ---------- Customers report ----------

    public async Task<CustomersReportResult> ReadCustomersReportAsync(CustomersReportQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R10Sort(query.SortBy, query.SortDirection, "lastactivity",
            ["lastactivity", "name", "balance", "duefrom", "dueto", "periodsales", "periodcollections",
             "invoicecount", "lastpurchase", "oldestage", "utilization", "created"]);
        var fromUtc = calendar.GetStartOfBusinessDateUtc(query.From);
        var toUtc = calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        using var snapshot = await R10SnapshotAsync(ct);

        var customers = await db.Customers.AsNoTracking().ToListAsync(ct);
        var (receivableLots, creditLots) = await ReadLotsAsOfAsync(toUtc, ct);

        var periodSales = await db.SaleDocuments.AsNoTracking()
            .Where(x => x.Status == SaleDocumentStatus.Posted && x.CustomerId != null
                && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < toUtc)
            .GroupBy(x => x.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Count = g.Count(), Total = g.Sum(x => x.Total) })
            .ToDictionaryAsync(x => x.CustomerId, x => (x.Count, x.Total), ct);
        var periodDiscounts = await (from line in db.SaleLines.AsNoTracking()
                                     join sale in db.SaleDocuments.AsNoTracking() on line.SaleDocumentId equals sale.Id
                                     where sale.Status == SaleDocumentStatus.Posted && sale.CustomerId != null
                                         && sale.PostedAtUtc >= fromUtc && sale.PostedAtUtc < toUtc
                                     group line by sale.CustomerId!.Value into g
                                     select new { CustomerId = g.Key, Discount = g.Sum(x => x.GrossAmount - x.LineTotal) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Discount, ct);
        var lastPurchase = await db.SaleDocuments.AsNoTracking()
            .Where(x => x.Status == SaleDocumentStatus.Posted && x.CustomerId != null && x.PostedAtUtc < toUtc)
            .GroupBy(x => x.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Last = g.Max(x => x.PostedAtUtc) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Last, ct);
        var commercialReturns = await ReadPeriodCommercialReturnsAsync(fromUtc, toUtc, ct);
        var lastReturn = await db.SaleReturns.AsNoTracking()
            .Where(x => x.Status == SaleReturnStatus.Posted && x.CustomerId != null && x.CreatedAtUtc < toUtc)
            .GroupBy(x => x.CustomerId!.Value)
            .Select(g => new { CustomerId = g.Key, Last = g.Max(x => x.CreatedAtUtc) })
            .ToDictionaryAsync(x => x.CustomerId, x => (DateTimeOffset?)x.Last, ct);

        var collectionMovements = await db.AccountMovements.AsNoTracking()
            .Where(x => x.MovementType == FinancialMovementType.CustomerCollection
                || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null
                    && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId
                        && o.MovementType == FinancialMovementType.CustomerCollection)))
            .Select(x => new { x.Id, x.MovementType, x.Amount, x.SourceDocumentId, x.ClassificationCode, x.BusinessDate, x.CreatedAtUtc, x.ReversesMovementId })
            .ToListAsync(ct);
        var originalById = collectionMovements
            .Where(x => x.MovementType == FinancialMovementType.CustomerCollection)
            .ToDictionary(x => x.Id);
        Guid? MovementCustomer(FinancialMovementType type, string sourceDocumentId, Guid? reversesId) =>
            type == FinancialMovementType.CustomerCollection
                ? ParseCustomerSource(sourceDocumentId)
                : reversesId is Guid originalId && originalById.TryGetValue(originalId, out var original)
                    ? ParseCustomerSource(original.SourceDocumentId) : null;

        var periodCollections = new Dictionary<Guid, decimal>();
        var periodDeposits = new Dictionary<Guid, decimal>();
        var lastCollection = new Dictionary<Guid, DateTimeOffset>();
        var lastDeposit = new Dictionary<Guid, DateTimeOffset>();
        var periodCollectionMovementIds = new HashSet<Guid>();
        foreach (var movement in collectionMovements)
        {
            var customerId = MovementCustomer(movement.MovementType, movement.SourceDocumentId, movement.ReversesMovementId);
            if (customerId is null) continue;
            if (movement.MovementType == FinancialMovementType.CustomerCollection && movement.CreatedAtUtc < toUtc)
            {
                if (!lastCollection.TryGetValue(customerId.Value, out var seen) || movement.CreatedAtUtc > seen)
                    lastCollection[customerId.Value] = movement.CreatedAtUtc;
                if (movement.ClassificationCode == "CUSTOMER_DEPOSIT"
                    && (!lastDeposit.TryGetValue(customerId.Value, out var seenDeposit) || movement.CreatedAtUtc > seenDeposit))
                    lastDeposit[customerId.Value] = movement.CreatedAtUtc;
            }
            if (movement.BusinessDate is { } businessDate && businessDate >= query.From && businessDate <= query.To)
            {
                periodCollections[customerId.Value] = periodCollections.GetValueOrDefault(customerId.Value) + movement.Amount;
                if (movement.MovementType == FinancialMovementType.CustomerCollection)
                {
                    periodCollectionMovementIds.Add(movement.Id);
                    if (movement.ClassificationCode == "CUSTOMER_DEPOSIT")
                        periodDeposits[customerId.Value] = periodDeposits.GetValueOrDefault(customerId.Value) + movement.Amount;
                }
            }
        }
        var periodCreditCreated = await db.CustomerCreditEntries.AsNoTracking()
            .Where(x => x.AccountMovementId != null && periodCollectionMovementIds.Contains(x.AccountMovementId.Value))
            .GroupBy(x => x.CustomerId)
            .Select(g => new { CustomerId = g.Key, Amount = g.Sum(x => x.OriginalAmount) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Amount, ct);
        var periodConsumption = await (from consumption in db.CustomerCreditConsumptions.AsNoTracking()
                                       join entry in db.CustomerCreditEntries.AsNoTracking()
                                           on consumption.CustomerCreditEntryId equals entry.Id
                                       where consumption.CreatedAtUtc >= fromUtc && consumption.CreatedAtUtc < toUtc
                                       group consumption by entry.CustomerId into g
                                       select new { CustomerId = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Amount, ct);

        var rows = customers.Select(customer =>
        {
            receivableLots.TryGetValue(customer.Id, out var receivables);
            creditLots.TryGetValue(customer.Id, out var credits);
            var (signed, netLots) = NetLots(receivables, credits);
            var oldest = netLots.Count > 0 ? netLots.Min(x => x.CreatedAtUtc) : (DateTimeOffset?)null;
            var oldestDate = oldest.HasValue ? calendar.GetBusinessDate(oldest.Value) : (DateOnly?)null;
            periodSales.TryGetValue(customer.Id, out var sales);
            commercialReturns.TryGetValue(customer.Id, out var returns);
            lastPurchase.TryGetValue(customer.Id, out var lastBuy);
            var isNew = customer.CreatedAtUtc >= fromUtc && customer.CreatedAtUtc < toUtc;
            var isDormant = sales.Count == 0 && lastBuy.HasValue && lastBuy.Value < fromUtc;
            var lastActivity = new DateTimeOffset?[]
                {
                    lastBuy,
                    lastCollection.TryGetValue(customer.Id, out var lastCol) ? lastCol : null,
                    lastReturn.GetValueOrDefault(customer.Id),
                }.Where(x => x.HasValue).Select(x => x!.Value)
                .DefaultIfEmpty(customer.CreatedAtUtc).Max();
            return new CustomerReportRow(
                customer.Id, customer.Code, customer.NameAr, customer.NameEn, customer.IsActive,
                customer.CreditEligible, customer.Phone, customer.Mobile, customer.Address,
                customer.CreatedAtUtc, signed, Math.Max(signed, 0m), Math.Max(-signed, 0m),
                signed > 0m ? "dueFrom" : signed < 0m ? "dueTo" : "settled",
                customer.CreditLimit, LimitState(customer.CreditLimit, signed),
                Utilization(customer.CreditLimit, signed),
                oldestDate.HasValue ? query.To.DayNumber - oldestDate.Value.DayNumber : null,
                oldestDate,
                lastBuy, lastCollection.TryGetValue(customer.Id, out var lcol) ? lcol : null,
                lastDeposit.TryGetValue(customer.Id, out var ldep) ? ldep : null,
                lastReturn.GetValueOrDefault(customer.Id), lastActivity,
                sales.Count, sales.Total,
                sales.Count > 0 ? Math.Round(sales.Total / sales.Count, 4) : null,
                returns.Known, returns.UnknownLines,
                periodDiscounts.GetValueOrDefault(customer.Id),
                periodCollections.GetValueOrDefault(customer.Id),
                periodDeposits.GetValueOrDefault(customer.Id),
                periodCreditCreated.GetValueOrDefault(customer.Id),
                periodConsumption.GetValueOrDefault(customer.Id),
                isNew, isDormant,
                lastBuy.HasValue ? query.To.DayNumber - calendar.GetBusinessDate(lastBuy.Value).DayNumber : null);
        }).ToList();

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            rows = rows.Where(x => x.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (x.NameEn?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (query.IncludeContactInSearch && ((x.Phone?.Contains(search) ?? false) || (x.Mobile?.Contains(search) ?? false)))).ToList();
        rows = query.Status?.ToLowerInvariant() switch
        {
            "active" => rows.Where(x => x.IsActive).ToList(),
            "inactive" => rows.Where(x => !x.IsActive).ToList(),
            null or "" or "all" => rows,
            _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة العميل غير صالحة."] }),
        };
        rows = query.Direction?.ToLowerInvariant() switch
        {
            "duefrom" => rows.Where(x => x.Direction == "dueFrom").ToList(),
            "dueto" => rows.Where(x => x.Direction == "dueTo").ToList(),
            "settled" => rows.Where(x => x.Direction == "settled").ToList(),
            "withbalance" => rows.Where(x => x.SignedBalance != 0m).ToList(),
            null or "" or "all" => rows,
            _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["direction"] = ["اتجاه الرصيد غير صالح."] }),
        };
        rows = query.LimitState?.ToLowerInvariant() switch
        {
            "open" => rows.Where(x => x.LimitState == "open").ToList(),
            "withlimit" => rows.Where(x => x.CreditLimit.HasValue).ToList(),
            "over" => rows.Where(x => x.LimitState == "over").ToList(),
            "near" => rows.Where(x => x.LimitState == "near").ToList(),
            "within" => rows.Where(x => x.LimitState == "within").ToList(),
            null or "" or "all" => rows,
            _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["limitState"] = ["حالة الحد غير صالحة."] }),
        };
        rows = query.Activity?.ToLowerInvariant() switch
        {
            "new" => rows.Where(x => x.IsNew).ToList(),
            "dormant" => rows.Where(x => x.IsDormant).ToList(),
            "bought" => rows.Where(x => x.PeriodInvoiceCount > 0).ToList(),
            null or "" or "all" => rows,
            _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["activity"] = ["نشاط العميل غير صالح."] }),
        };

        var totals = new CustomersReportTotals(
            rows.Count, rows.Count(x => x.IsActive), rows.Count(x => !x.IsActive),
            rows.Count(x => x.Direction == "dueFrom"), rows.Count(x => x.Direction == "dueTo"),
            rows.Count(x => x.Direction == "settled"),
            rows.Sum(x => x.DueFrom), rows.Sum(x => x.DueTo),
            rows.Sum(x => x.DueFrom) - rows.Sum(x => x.DueTo),
            rows.Count(x => x.LimitState == "over"), rows.Count(x => x.LimitState == "near"),
            rows.Count(x => x.LimitState == "open"), rows.Count(x => x.CreditLimit.HasValue),
            rows.Count(x => x.IsNew), rows.Count(x => x.IsDormant),
            rows.Sum(x => x.PeriodInvoiceCount), rows.Sum(x => x.PeriodSales),
            rows.Sum(x => x.PeriodReturnsCommercial), rows.Sum(x => x.PeriodUnknownReturnLines),
            rows.Sum(x => x.PeriodDiscounts), rows.Sum(x => x.PeriodCollections),
            rows.Sum(x => x.PeriodDeposits), rows.Sum(x => x.PeriodCreditCreated),
            rows.Sum(x => x.PeriodCreditConsumption));
        var topDebtors = rows.Where(x => x.DueFrom > 0m).OrderByDescending(x => x.DueFrom)
            .ThenBy(x => x.NameAr).Take(10)
            .Select(x => new CustomerTopEntry(x.Id, x.NameAr, x.Code, x.DueFrom)).ToArray();
        var topBuyers = rows.Where(x => x.PeriodSales > 0m).OrderByDescending(x => x.PeriodSales)
            .ThenBy(x => x.NameAr).Take(10)
            .Select(x => new CustomerTopEntry(x.Id, x.NameAr, x.Code, x.PeriodSales)).ToArray();

        IOrderedEnumerable<CustomerReportRow> ordered = sort switch
        {
            "name" => descending ? rows.OrderByDescending(x => x.NameAr) : rows.OrderBy(x => x.NameAr),
            "balance" => descending ? rows.OrderByDescending(x => x.SignedBalance) : rows.OrderBy(x => x.SignedBalance),
            "duefrom" => descending ? rows.OrderByDescending(x => x.DueFrom) : rows.OrderBy(x => x.DueFrom),
            "dueto" => descending ? rows.OrderByDescending(x => x.DueTo) : rows.OrderBy(x => x.DueTo),
            "periodsales" => descending ? rows.OrderByDescending(x => x.PeriodSales) : rows.OrderBy(x => x.PeriodSales),
            "periodcollections" => descending ? rows.OrderByDescending(x => x.PeriodCollections) : rows.OrderBy(x => x.PeriodCollections),
            "invoicecount" => descending ? rows.OrderByDescending(x => x.PeriodInvoiceCount) : rows.OrderBy(x => x.PeriodInvoiceCount),
            "lastpurchase" => OrderNullable(rows, x => x.LastPurchaseAtUtc, descending),
            "oldestage" => OrderNullable(rows, x => x.OldestBalanceAgeDays, descending),
            "utilization" => OrderNullable(rows, x => x.UtilizationPercent, descending),
            "created" => descending ? rows.OrderByDescending(x => x.CreatedAtUtc) : rows.OrderBy(x => x.CreatedAtUtc),
            _ => descending ? rows.OrderByDescending(x => x.LastActivityAtUtc) : rows.OrderBy(x => x.LastActivityAtUtc),
        };
        var sorted = ordered.ThenBy(x => x.NameAr).ThenBy(x => x.Id).ToList();
        var page = sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray();
        await CommitR10SnapshotAsync(snapshot, ct);
        return new(page, query.Page, query.PageSize, sorted.Count, totals, topDebtors, topBuyers);
    }

    private static IOrderedEnumerable<T> OrderNullable<T, TKey>(
        IEnumerable<T> rows, Func<T, TKey?> key, bool descending) where TKey : struct, IComparable<TKey> =>
        descending
            ? rows.OrderBy(x => key(x) is null).ThenByDescending(x => key(x))
            : rows.OrderBy(x => key(x) is null).ThenBy(x => key(x));
}
