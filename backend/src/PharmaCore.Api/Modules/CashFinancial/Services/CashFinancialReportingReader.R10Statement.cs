using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

/// <summary>R10 statement, aging and collections/deposits (dictionary §10).</summary>
public sealed partial class CashFinancialReportingReader
{
    private async Task<Dictionary<Guid, string>> EmployeeNamesAsync(
        IEnumerable<Guid?> actorIds, CancellationToken ct)
    {
        var ids = actorIds.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await db.UserAccounts.AsNoTracking().Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
    }

    // ---------- Temporal statement ----------

    public async Task<CustomerStatementResult> ReadCustomerStatementAsync(CustomerStatementQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R10Sort(query.SortBy, query.SortDirection, "occurred",
            ["occurred", "effect", "runningbalance", "documenttotal"]);
        var fromUtc = calendar.GetStartOfBusinessDateUtc(query.From);
        var toUtc = calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        using var snapshot = await R10SnapshotAsync(ct);
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == query.CustomerId, ct)
            ?? throw new ApplicationNotFoundException("العميل غير موجود.");

        var sales = await db.SaleDocuments.AsNoTracking()
            .Where(x => x.Status == SaleDocumentStatus.Posted && x.CustomerId == query.CustomerId
                && x.PostedAtUtc < toUtc)
            .Select(x => new { x.Id, x.DocumentNumber, x.Total, x.PostedAtUtc, x.ActorUserId })
            .ToListAsync(ct);
        var saleIds = sales.Select(x => x.Id).ToHashSet();
        var receivables = await db.CustomerReceivables.AsNoTracking()
            .Where(x => x.CustomerId == query.CustomerId && x.CreatedAtUtc < toUtc)
            .Select(x => new { x.Id, x.SourceDocumentId, x.OriginalAmount, x.CreatedAtUtc })
            .ToListAsync(ct);
        var receivableBySale = receivables
            .Where(x => Guid.TryParse(x.SourceDocumentId, out var saleId) && saleIds.Contains(saleId))
            .ToDictionary(x => Guid.Parse(x.SourceDocumentId), x => x.OriginalAmount);
        var consumptions = await (from consumption in db.CustomerCreditConsumptions.AsNoTracking()
                                  join entry in db.CustomerCreditEntries.AsNoTracking()
                                      on consumption.CustomerCreditEntryId equals entry.Id
                                  where entry.CustomerId == query.CustomerId && consumption.CreatedAtUtc < toUtc
                                  select new
                                  {
                                      consumption.Id, consumption.Amount, consumption.SourceModule,
                                      consumption.SourceDocumentId, consumption.CreatedAtUtc,
                                      consumption.ActorUserId,
                                  }).ToListAsync(ct);
        var consumptionBySale = consumptions
            .Where(x => x.SourceModule == "Sales" && Guid.TryParse(x.SourceDocumentId, out var saleId) && saleIds.Contains(saleId))
            .GroupBy(x => Guid.Parse(x.SourceDocumentId))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var payments = await db.SalePaymentAllocations.AsNoTracking()
            .Where(x => saleIds.Contains(x.SaleDocumentId))
            .Select(x => new { x.SaleDocumentId, x.Method, x.Amount })
            .ToListAsync(ct);

        var returns = await db.SaleReturns.AsNoTracking()
            .Where(x => x.Status == SaleReturnStatus.Posted && x.CustomerId == query.CustomerId
                && x.CreatedAtUtc < toUtc)
            .Select(x => new
            {
                x.Id, x.DocumentNumber, x.OriginalSaleId, x.RefundMethod,
                x.TotalRefundAmount, x.CreatedAtUtc, x.ActorUserId, x.Reason,
            }).ToListAsync(ct);
        var returnIds = returns.Select(x => x.Id).ToHashSet();
        var adjustments = await (from adjustment in db.CustomerReceivableAdjustments.AsNoTracking()
                                 join receivable in db.CustomerReceivables.AsNoTracking()
                                     on adjustment.CustomerReceivableId equals receivable.Id
                                 where receivable.CustomerId == query.CustomerId
                                     && adjustment.CreatedAtUtc < toUtc
                                 select new
                                 {
                                     adjustment.Id, adjustment.Amount, adjustment.SourceModule,
                                     adjustment.SourceDocumentId, adjustment.CreatedAtUtc,
                                 }).ToListAsync(ct);
        var creditEntries = await db.CustomerCreditEntries.AsNoTracking()
            .Where(x => x.CustomerId == query.CustomerId && x.CreatedAtUtc < toUtc)
            .Select(x => new
            {
                x.Id, x.OriginalAmount, x.SourceModule, x.SourceDocumentId,
                x.AccountMovementId, x.ActorUserId, x.CreatedAtUtc,
            }).ToListAsync(ct);
        var returnCreditByReturn = new Dictionary<Guid, decimal>();
        foreach (var adjustment in adjustments.Where(x => x.SourceModule == "Sales"
                     && Guid.TryParse(x.SourceDocumentId, out var returnId) && returnIds.Contains(returnId)))
            returnCreditByReturn[Guid.Parse(adjustment.SourceDocumentId)] =
                returnCreditByReturn.GetValueOrDefault(Guid.Parse(adjustment.SourceDocumentId)) + adjustment.Amount;
        foreach (var entry in creditEntries.Where(x => x.SourceModule == "Sales"
                     && Guid.TryParse(x.SourceDocumentId, out var returnId) && returnIds.Contains(returnId)))
            returnCreditByReturn[Guid.Parse(entry.SourceDocumentId)] =
                returnCreditByReturn.GetValueOrDefault(Guid.Parse(entry.SourceDocumentId)) + entry.OriginalAmount;

        var collectionMovements = await db.AccountMovements.AsNoTracking()
            .Where(x => x.MovementType == FinancialMovementType.CustomerCollection
                && x.SourceDocumentId == "CUSTOMER:" + query.CustomerId && x.CreatedAtUtc < toUtc)
            .ToListAsync(ct);
        var collectionIds = collectionMovements.Select(x => x.Id).ToHashSet();
        var reversalMovements = await db.AccountMovements.AsNoTracking()
            .Where(x => x.MovementType == FinancialMovementType.Reversal
                && x.ReversesMovementId != null && collectionIds.Contains(x.ReversesMovementId.Value)
                && x.CreatedAtUtc < toUtc)
            .ToListAsync(ct);
        var accounts = await db.FinancialAccounts.AsNoTracking()
            .Where(x => collectionMovements.Select(m => m.AccountId)
                .Concat(reversalMovements.Select(m => m.AccountId)).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);
        var allocations = await (from allocation in db.CustomerCollectionAllocations.AsNoTracking()
                                 join receivable in db.CustomerReceivables.AsNoTracking()
                                     on allocation.CustomerReceivableId equals receivable.Id
                                 where collectionIds.Contains(allocation.AccountMovementId)
                                 select new
                                 {
                                     allocation.AccountMovementId, allocation.Amount,
                                     receivable.SourceDocumentId,
                                 }).ToListAsync(ct);
        var saleNumberById = sales.ToDictionary(x => x.Id, x => x.DocumentNumber);
        var employeeNames = await EmployeeNamesAsync(
            sales.Select(x => x.ActorUserId)
                .Concat(returns.Select(x => x.ActorUserId))
                .Concat(collectionMovements.Select(x => x.ActorUserId))
                .Concat(reversalMovements.Select(x => x.ActorUserId))
                .Concat(creditEntries.Select(x => x.ActorUserId))
                .Concat(consumptions.Select(x => x.ActorUserId)), ct);
        string? Employee(Guid? id) => id.HasValue && employeeNames.TryGetValue(id.Value, out var name) ? name : null;

        var events = new List<CustomerStatementRow>();
        void Add(string id, string kind, string label, DateTimeOffset occurred, DateOnly? businessDate,
            Guid? documentId, long? documentNumber, decimal? documentTotal, decimal effect,
            string? method, string? accountName, Guid? employeeId, string? detail) =>
            events.Add(new(id, kind, label, occurred,
                businessDate ?? calendar.GetBusinessDate(occurred), businessDate is null && kind is "collection" or "deposit" or "collectionWithCredit" or "reversal",
                documentId, documentNumber, documentTotal, effect, 0m,
                method, accountName, employeeId, Employee(employeeId), detail));

        foreach (var sale in sales)
        {
            var credit = receivableBySale.GetValueOrDefault(sale.Id);
            var fromBalance = consumptionBySale.GetValueOrDefault(sale.Id);
            var settledNow = payments.Where(x => x.SaleDocumentId == sale.Id
                && x.Method is not ("Credit" or "CustomerCredit")).Sum(x => x.Amount);
            Add($"sale:{sale.Id}", "sale", "فاتورة بيع مرحلة", sale.PostedAtUtc!.Value, null,
                sale.Id, sale.DocumentNumber, sale.Total, credit + fromBalance, null, null,
                sale.ActorUserId,
                $"مسدد الآن {settledNow:0.####} · آجل {credit:0.####} · من رصيد العميل {fromBalance:0.####}");
        }
        foreach (var receivable in receivables.Where(x =>
                     !(Guid.TryParse(x.SourceDocumentId, out var saleId) && saleIds.Contains(saleId))))
        {
            var isOpening = receivable.SourceDocumentId.StartsWith("OPENING:", StringComparison.Ordinal);
            Add($"receivable:{receivable.Id}", isOpening ? "opening" : "adjustment",
                isOpening ? "رصيد افتتاحي عليه" : "تسوية آجل على العميل",
                receivable.CreatedAtUtc, null, null, null, receivable.OriginalAmount,
                receivable.OriginalAmount, null, null, null, receivable.SourceDocumentId);
        }
        foreach (var consumption in consumptions.Where(x =>
                     !(x.SourceModule == "Sales" && Guid.TryParse(x.SourceDocumentId, out var saleId) && saleIds.Contains(saleId))))
            Add($"consumption:{consumption.Id}", "creditConsumption", "دفع من رصيد العميل الدائن (له)",
                consumption.CreatedAtUtc, null, null, null, consumption.Amount, consumption.Amount,
                "CustomerCredit", null, consumption.ActorUserId, consumption.SourceDocumentId);
        foreach (var saleReturn in returns)
        {
            var toBalance = returnCreditByReturn.GetValueOrDefault(saleReturn.Id);
            Add($"return:{saleReturn.Id}", toBalance > 0m ? "returnCredit" : "return",
                toBalance > 0m ? "مرتجع رد لحساب العميل" : "مرتجع بيع",
                saleReturn.CreatedAtUtc, null, saleReturn.Id, saleReturn.DocumentNumber,
                saleReturn.TotalRefundAmount, -toBalance, saleReturn.RefundMethod, null,
                saleReturn.ActorUserId,
                saleReturn.OriginalSaleId.HasValue && saleNumberById.TryGetValue(saleReturn.OriginalSaleId.Value, out var original)
                    ? $"على فاتورة {original} · {saleReturn.Reason}" : saleReturn.Reason);
        }
        foreach (var adjustment in adjustments.Where(x =>
                     !(x.SourceModule == "Sales" && Guid.TryParse(x.SourceDocumentId, out var returnId) && returnIds.Contains(returnId))))
            Add($"adjustment:{adjustment.Id}", "adjustment", "تسوية تخفيض آجل العميل",
                adjustment.CreatedAtUtc, null, null, null, adjustment.Amount, -adjustment.Amount,
                null, null, null, adjustment.SourceDocumentId);
        foreach (var entry in creditEntries.Where(x => x.AccountMovementId is null
                     && !(x.SourceModule == "Sales" && Guid.TryParse(x.SourceDocumentId, out var returnId) && returnIds.Contains(returnId))))
            Add($"credit:{entry.Id}", "creditEntry", "رصيد دائن للعميل (له)",
                entry.CreatedAtUtc, null, null, null, entry.OriginalAmount, -entry.OriginalAmount,
                null, null, entry.ActorUserId, entry.SourceDocumentId);
        foreach (var movement in collectionMovements)
        {
            var movementAllocations = allocations.Where(x => x.AccountMovementId == movement.Id).ToArray();
            var creditCreated = creditEntries.Where(x => x.AccountMovementId == movement.Id)
                .Sum(x => x.OriginalAmount);
            var kind = movement.ClassificationCode == "CUSTOMER_DEPOSIT" ? "deposit"
                : creditCreated > 0m ? "collectionWithCredit" : "collection";
            var account = accounts.GetValueOrDefault(movement.AccountId);
            var allocationDetail = movementAllocations.Length == 0 ? "توريد مقدم أصبح رصيدًا دائنًا (له)"
                : string.Join("؛ ", movementAllocations.Select(x =>
                    Guid.TryParse(x.SourceDocumentId, out var saleId) && saleNumberById.TryGetValue(saleId, out var number)
                        ? $"فاتورة {number}: {x.Amount:0.####}" : $"آجل: {x.Amount:0.####}"));
            if (creditCreated > 0m && movementAllocations.Length > 0)
                allocationDetail += $" · زيادة أصبحت له {creditCreated:0.####}";
            Add($"collection:{movement.Id}", kind,
                kind == "deposit" ? "توريد / مقدم من العميل" : "تحصيل من العميل",
                movement.CreatedAtUtc, movement.BusinessDate, movement.Id, null, movement.Amount,
                -movement.Amount, account?.Type.ToString(), account?.Name, movement.ActorUserId,
                allocationDetail);
        }
        foreach (var movement in reversalMovements)
        {
            var account = accounts.GetValueOrDefault(movement.AccountId);
            Add($"reversal:{movement.Id}", "reversal", "عكس تحصيل",
                movement.CreatedAtUtc, movement.BusinessDate, movement.Id, null,
                Math.Abs(movement.Amount), Math.Abs(movement.Amount),
                account?.Type.ToString(), account?.Name, movement.ActorUserId, movement.Reason);
        }

        // Running balance is always computed chronologically ascending; the
        // display sort (newest by default) never changes a row's balance.
        var chronological = events.OrderBy(x => x.OccurredAtUtc)
            .ThenBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
        var running = 0m;
        for (var i = 0; i < chronological.Count; i++)
        {
            running += chronological[i].Effect;
            chronological[i] = chronological[i] with { RunningBalance = running };
        }
        var opening = chronological.Where(x => x.OccurredAtUtc < fromUtc).Sum(x => x.Effect);
        var period = chronological.Where(x => x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < toUtc).ToList();
        var closing = opening + period.Sum(x => x.Effect);

        var filtered = period;
        if (!string.IsNullOrWhiteSpace(query.Kind) && query.Kind != "all")
            filtered = filtered.Where(x => x.Kind == query.Kind).ToList();
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            filtered = filtered.Where(x => x.LabelAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (x.DetailAr?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.DocumentNumber?.ToString().Contains(search) ?? false)).ToList();

        IOrderedEnumerable<CustomerStatementRow> ordered = sort switch
        {
            "effect" => descending ? filtered.OrderByDescending(x => x.Effect) : filtered.OrderBy(x => x.Effect),
            "runningbalance" => descending ? filtered.OrderByDescending(x => x.RunningBalance) : filtered.OrderBy(x => x.RunningBalance),
            "documenttotal" => OrderNullable(filtered, x => x.DocumentTotal, descending),
            _ => descending ? filtered.OrderByDescending(x => x.OccurredAtUtc) : filtered.OrderBy(x => x.OccurredAtUtc),
        };
        var sorted = ordered.ThenByDescending(x => x.OccurredAtUtc).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
        var page = sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray();
        await CommitR10SnapshotAsync(snapshot, ct);
        return new(customer.Id, customer.Code, customer.NameAr, customer.IsActive,
            customer.Phone, customer.Mobile, customer.CreditLimit,
            LimitState(customer.CreditLimit, closing),
            opening, period.Sum(x => x.Effect), closing,
            period.Where(x => x.Effect > 0m).Sum(x => x.Effect),
            period.Where(x => x.Effect < 0m).Sum(x => -x.Effect),
            period.Count, page, query.Page, query.PageSize, sorted.Count);
    }

    // ---------- Aging ----------

    private static readonly (string Key, string Label, int MaxDays)[] AgingBuckets =
    [
        ("0-30", "من 0 إلى 30 يوم", 30), ("31-60", "من 31 إلى 60 يوم", 60),
        ("61-90", "من 61 إلى 90 يوم", 90), ("91-180", "من 91 إلى 180 يوم", 180),
        ("181+", "أكتر من 180 يوم", int.MaxValue),
    ];

    public async Task<CustomerAgingResult> ReadCustomerAgingAsync(CustomerAgingQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R10Sort(query.SortBy, query.SortDirection, "oldestage",
            ["oldestage", "name", "balance", "duefrom", "dueto"]);
        var asOfEndUtc = calendar.GetStartOfBusinessDateUtc(query.AsOf.AddDays(1));
        using var snapshot = await R10SnapshotAsync(ct);
        var customers = await db.Customers.AsNoTracking().ToListAsync(ct);
        var (receivableLots, creditLots) = await ReadLotsAsOfAsync(asOfEndUtc, ct);

        var rows = new List<CustomerAgingRow>();
        foreach (var customer in customers)
        {
            receivableLots.TryGetValue(customer.Id, out var receivables);
            creditLots.TryGetValue(customer.Id, out var credits);
            var (signed, netLots) = NetLots(receivables, credits);
            if (signed == 0m) continue;
            var dueFromBuckets = new decimal[AgingBuckets.Length];
            var dueToBuckets = new decimal[AgingBuckets.Length];
            foreach (var lot in netLots)
            {
                var age = query.AsOf.DayNumber - calendar.GetBusinessDate(lot.CreatedAtUtc).DayNumber;
                var index = Array.FindIndex(AgingBuckets, bucket => age <= bucket.MaxDays);
                if (signed > 0m) dueFromBuckets[index] += lot.Remaining;
                else dueToBuckets[index] += lot.Remaining;
            }
            var oldest = netLots.Min(x => x.CreatedAtUtc);
            var oldestDate = calendar.GetBusinessDate(oldest);
            rows.Add(new(customer.Id, customer.Code, customer.NameAr, customer.IsActive,
                signed > 0m ? "dueFrom" : "dueTo", signed,
                Math.Max(signed, 0m), Math.Max(-signed, 0m),
                dueFromBuckets, dueToBuckets,
                query.AsOf.DayNumber - oldestDate.DayNumber, oldestDate));
        }
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            rows = rows.Where(x => x.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.Code.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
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
            null or "" or "all" => rows,
            _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["direction"] = ["اتجاه الرصيد غير صالح."] }),
        };

        var buckets = AgingBuckets.Select((bucket, index) => new CustomerAgingBucket(
            bucket.Key, bucket.Label,
            rows.Sum(x => x.DueFromBuckets[index]),
            rows.Count(x => x.DueFromBuckets[index] > 0m),
            rows.Sum(x => x.DueToBuckets[index]),
            rows.Count(x => x.DueToBuckets[index] > 0m))).ToArray();

        IOrderedEnumerable<CustomerAgingRow> ordered = sort switch
        {
            "name" => descending ? rows.OrderByDescending(x => x.NameAr) : rows.OrderBy(x => x.NameAr),
            "balance" => descending ? rows.OrderByDescending(x => x.SignedBalance) : rows.OrderBy(x => x.SignedBalance),
            "duefrom" => descending ? rows.OrderByDescending(x => x.DueFrom) : rows.OrderBy(x => x.DueFrom),
            "dueto" => descending ? rows.OrderByDescending(x => x.DueTo) : rows.OrderBy(x => x.DueTo),
            _ => OrderNullable(rows, x => x.OldestBalanceAgeDays, descending),
        };
        var sorted = ordered.ThenBy(x => x.NameAr).ThenBy(x => x.Id).ToList();
        var page = sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray();
        await CommitR10SnapshotAsync(snapshot, ct);
        return new(query.AsOf, buckets,
            rows.Sum(x => x.DueFrom), rows.Count(x => x.Direction == "dueFrom"),
            rows.Sum(x => x.DueTo), rows.Count(x => x.Direction == "dueTo"),
            rows.Sum(x => x.DueFrom) - rows.Sum(x => x.DueTo),
            page, query.Page, query.PageSize, sorted.Count);
    }

    // ---------- Collections / deposits ----------

    public async Task<CustomerCollectionsResult> ReadCustomerCollectionsAsync(CustomerCollectionsQuery query, CancellationToken ct = default)
    {
        var (sort, descending) = R10Sort(query.SortBy, query.SortDirection, "occurred",
            ["occurred", "amount", "customer"]);
        using var snapshot = await R10SnapshotAsync(ct);
        var movements = await db.AccountMovements.AsNoTracking()
            .Where(x => x.MovementType == FinancialMovementType.CustomerCollection
                || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null
                    && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId
                        && o.MovementType == FinancialMovementType.CustomerCollection)))
            .ToListAsync(ct);
        var originalById = movements
            .Where(x => x.MovementType == FinancialMovementType.CustomerCollection)
            .ToDictionary(x => x.Id);
        var accounts = await db.FinancialAccounts.AsNoTracking().ToDictionaryAsync(x => x.Id, ct);
        var customers = await db.Customers.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => (x.NameAr, x.Code), ct);
        var collectionIds = originalById.Keys.ToHashSet();
        var allocatedByMovement = await db.CustomerCollectionAllocations.AsNoTracking()
            .Where(x => collectionIds.Contains(x.AccountMovementId))
            .GroupBy(x => x.AccountMovementId)
            .Select(g => new { Id = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var creditByMovement = await db.CustomerCreditEntries.AsNoTracking()
            .Where(x => x.AccountMovementId != null && collectionIds.Contains(x.AccountMovementId.Value))
            .GroupBy(x => x.AccountMovementId!.Value)
            .Select(g => new { Id = g.Key, Amount = g.Sum(x => x.OriginalAmount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var employeeNames = await EmployeeNamesAsync(movements.Select(x => x.ActorUserId), ct);

        var rows = new List<CustomerCollectionRow>();
        foreach (var movement in movements)
        {
            var isReversal = movement.MovementType == FinancialMovementType.Reversal;
            var original = isReversal && movement.ReversesMovementId.HasValue
                ? originalById.GetValueOrDefault(movement.ReversesMovementId.Value) : movement;
            var customerId = original is null ? null : ParseCustomerSource(original.SourceDocumentId);
            if (customerId is null || !customers.TryGetValue(customerId.Value, out var customer)) continue;
            var account = accounts.GetValueOrDefault(movement.AccountId);
            var creditCreated = isReversal ? 0m : creditByMovement.GetValueOrDefault(movement.Id);
            var kind = isReversal ? "reversal"
                : movement.ClassificationCode == "CUSTOMER_DEPOSIT" ? "deposit"
                : creditCreated > 0m ? "collectionWithCredit" : "collection";
            rows.Add(new(movement.Id, kind,
                kind switch
                {
                    "deposit" => "توريد / مقدم من العميل",
                    "reversal" => "عكس تحصيل",
                    "collectionWithCredit" => "تحصيل وزيادة أصبحت له",
                    _ => "تحصيل من العميل",
                },
                movement.CreatedAtUtc, movement.BusinessDate, movement.BusinessDate is null,
                customerId.Value, customer.NameAr, customer.Code,
                movement.Amount,
                isReversal ? 0m : allocatedByMovement.GetValueOrDefault(movement.Id),
                creditCreated,
                account?.Type.ToString() ?? "Unknown", movement.AccountId, account?.Name ?? "حساب غير معروف",
                movement.ActorUserId,
                movement.ActorUserId.HasValue && employeeNames.TryGetValue(movement.ActorUserId.Value, out var name) ? name : null,
                movement.OperatorReference));
        }

        if (query.CustomerId.HasValue) rows = rows.Where(x => x.CustomerId == query.CustomerId.Value).ToList();
        if (query.EmployeeUserId.HasValue) rows = rows.Where(x => x.EmployeeUserId == query.EmployeeUserId.Value).ToList();
        if (query.AccountId.HasValue) rows = rows.Where(x => x.AccountId == query.AccountId.Value).ToList();
        if (!string.IsNullOrWhiteSpace(query.Method))
            rows = rows.Where(x => string.Equals(x.Method, query.Method, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(query.Kind) && query.Kind != "all")
            rows = rows.Where(x => x.Kind == query.Kind).ToList();
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            rows = rows.Where(x => x.CustomerNameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.CustomerCode.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (x.OperatorReference?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                ).ToList();

        var dated = rows.Where(x => x.BusinessDate is { } date && date >= query.From && date <= query.To).ToList();
        var undated = rows.Where(x => x.IsUndated).ToList();
        var totals = new CustomerCollectionsTotals(
            dated.Count(x => x.Kind != "reversal"),
            dated.Count(x => x.Kind == "deposit"),
            dated.Count(x => x.Kind == "reversal"),
            dated.Where(x => x.Kind != "reversal").Sum(x => x.Amount),
            dated.Where(x => x.Kind == "reversal").Sum(x => Math.Abs(x.Amount)),
            dated.Sum(x => x.Amount),
            dated.Where(x => x.Kind == "deposit").Sum(x => x.Amount),
            dated.Sum(x => x.CreditCreatedAmount),
            undated.Count(x => x.Kind != "reversal"),
            undated.Sum(x => x.Amount));

        CustomerCollectionsGroup[] Groups(Func<CustomerCollectionRow, (string Key, string Label)> key) =>
            dated.GroupBy(key).Select(g => new CustomerCollectionsGroup(
                g.Key.Key, g.Key.Label, g.Count(x => x.Kind != "reversal"),
                g.Where(x => x.Kind != "reversal").Sum(x => x.Amount),
                g.Where(x => x.Kind == "reversal").Sum(x => Math.Abs(x.Amount)),
                g.Sum(x => x.Amount)))
            .OrderByDescending(x => x.NetAmount).ThenBy(x => x.LabelAr).ToArray();

        var visible = query.IncludeUndated ? dated.Concat(undated).ToList() : dated;
        IOrderedEnumerable<CustomerCollectionRow> ordered = sort switch
        {
            "amount" => descending ? visible.OrderByDescending(x => x.Amount) : visible.OrderBy(x => x.Amount),
            "customer" => descending ? visible.OrderByDescending(x => x.CustomerNameAr) : visible.OrderBy(x => x.CustomerNameAr),
            _ => descending ? visible.OrderByDescending(x => x.OccurredAtUtc) : visible.OrderBy(x => x.OccurredAtUtc),
        };
        var sorted = ordered.ThenByDescending(x => x.OccurredAtUtc).ThenBy(x => x.MovementId).ToList();
        var page = sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray();
        await CommitR10SnapshotAsync(snapshot, ct);
        return new(page, query.Page, query.PageSize, sorted.Count, totals,
            Groups(x => (x.Method, TypeLabelAr(Enum.TryParse<FinancialAccountType>(x.Method, out var type) ? type : FinancialAccountType.Other))),
            Groups(x => (x.AccountId.ToString(), x.AccountName)),
            Groups(x => (x.EmployeeUserId?.ToString() ?? "", x.EmployeeName ?? "بدون تسجيل موظف")));
    }
}
