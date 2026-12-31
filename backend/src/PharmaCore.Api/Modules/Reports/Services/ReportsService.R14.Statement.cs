using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R14 account statement: every account, running balance computed
/// chronologically per account over all its dated movements (whatever the
/// row filters), and header totals computed from exactly the filtered rows
/// so the header can never disagree with the detail. Undated movements are
/// a separate labelled subtotal, never bucketed by insertion time. Owner
/// capital rows and totals are excluded entirely without
/// cash.owner-capital.manage.</summary>
public sealed partial class ReportsService
{
    private static (string? Label, string? Path) R14SourceLink(R14Movement row)
    {
        var movement = row.Movement;
        var documentId = movement.SourceDocumentId;
        if (documentId.StartsWith("FD:", StringComparison.Ordinal))
            return ("مستند مصروف/إيراد", "/reports/expenses-income?search="
                + Uri.EscapeDataString(documentId[3..]));
        if (documentId.StartsWith("CUSTOMER:", StringComparison.Ordinal))
            return ("عميل", "/reports/customer-statement?customerId="
                + Uri.EscapeDataString(documentId["CUSTOMER:".Length..]));
        if (documentId.StartsWith("SUPPLIER:", StringComparison.Ordinal))
            return ("مورد", "/reports/supplier-statement?supplierId="
                + Uri.EscapeDataString(documentId["SUPPLIER:".Length..]));
        if (documentId.StartsWith("OPENING:", StringComparison.Ordinal))
            return ("طلب رصيد افتتاحي", null);
        return row.EffectiveType switch
        {
            FinancialMovementType.SaleTender or FinancialMovementType.PaymentProcessingFee
                or FinancialMovementType.SaleRefund => ("فاتورة بيع", "/reports/sales-detail"),
            FinancialMovementType.InternalTransfer => ("تحويل داخلي", "/reports/cashflow"),
            FinancialMovementType.OwnerContribution or FinancialMovementType.OwnerWithdrawal
                => ("رأس مال المالك", "/reports/owner-capital"),
            _ => (movement.SourceModule, null),
        };
    }

    private static string ReconciliationLabelAr(ExternalReconciliationStatus status) => status switch
    {
        ExternalReconciliationStatus.NotApplicable => "مش محتاجة مطابقة خارجية",
        ExternalReconciliationStatus.OperatorAttested => "مسجلة من الموظف ولسه مش متطابقة خارجيًا",
        ExternalReconciliationStatus.ExternallyReconciled => "متطابقة خارجيًا",
        ExternalReconciliationStatus.Exception => "استثناء مطابقة محتاج مراجعة",
        _ => status.ToString(),
    };

    public async Task<AccountStatementResponse> AccountStatementAsync(
        AccountStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var includeOwner = CanOwnerCapital(permissions);
        var includeEmployee = CanEmployee(permissions);
        if (request.EmployeeUserId.HasValue && !includeEmployee)
            throw new PharmaCore.Api.Common.Exceptions.ApplicationBlockedException(
                "فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        FinancialMovementType? movementType = null;
        if (!string.IsNullOrWhiteSpace(request.MovementType))
        {
            if (!Enum.TryParse<FinancialMovementType>(request.MovementType, true, out var parsed))
                throw InvalidField("movementType", "نوع الحركة غير معروف.");
            movementType = parsed;
        }
        var accounts = await LoadR14AccountsAsync(request.StoreId, request.AccountId,
            request.AccountType, null, null, null, ct);
        var accountById = accounts.ToDictionary(x => x.Account.Id);
        var movements = await LoadR14MovementsAsync(accountById.Keys.ToArray(), ct);
        if (!includeOwner)
            movements = movements.Where(x => x.Bucket != "ownerCapital").ToList();

        // Opening per account: dated movements before the period, same
        // owner-capital scope as the rows, so opening + period = closing.
        var openingByAccount = accounts.ToDictionary(x => x.Account.Id, x =>
            Sum(movements.Where(m => m.Movement.AccountId == x.Account.Id
                && m.Movement.BusinessDate is { } d && d < from)));
        var periodAll = InPeriod(movements, from, to);

        // Running balance: chronological per account over every dated
        // movement of that account in the period, before row filters.
        var runningByMovement = new Dictionary<Guid, decimal>();
        foreach (var group in periodAll.GroupBy(x => x.Movement.AccountId))
        {
            var balance = openingByAccount.GetValueOrDefault(group.Key);
            foreach (var row in group.OrderBy(x => x.Movement.BusinessDate)
                         .ThenBy(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id))
            {
                balance += row.Amount;
                runningByMovement[row.Movement.Id] = balance;
            }
        }

        var actorNames = new Dictionary<Guid, string>();
        var actorIds = movements.Where(x => x.Movement.ActorUserId.HasValue)
            .Select(x => x.Movement.ActorUserId!.Value).Distinct().ToArray();
        if (includeEmployee && actorIds.Length > 0)
            actorNames = await db.UserAccounts.AsNoTracking()
                .Where(x => actorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);

        var needle = NormalizeSearch(request.Search);
        bool Matches(R14Movement row)
        {
            var movement = row.Movement;
            if (movementType.HasValue && row.EffectiveType != movementType.Value
                && movement.MovementType != movementType.Value) return false;
            if (request.EmployeeUserId.HasValue
                && movement.ActorUserId != request.EmployeeUserId.Value) return false;
            if (needle is null) return true;
            var account = accountById[movement.AccountId].Account;
            return account.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || movement.SourceModule.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || movement.SourceDocumentId.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (movement.ClassificationCode?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (movement.Reason?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (movement.OperatorReference?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || MovementTypeLabelAr(row.EffectiveType).Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (includeEmployee && movement.ActorUserId is Guid actor
                    && actorNames.TryGetValue(actor, out var name)
                    && name.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = periodAll.Where(Matches).ToList();
        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "occurred" : request.SortBy.Trim();
        var ordered = sortBy switch
        {
            "occurred" => descending
                ? filtered.OrderByDescending(x => x.Movement.BusinessDate)
                    .ThenByDescending(x => x.Movement.CreatedAtUtc).ThenByDescending(x => x.Movement.Id)
                : filtered.OrderBy(x => x.Movement.BusinessDate)
                    .ThenBy(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id),
            "amount" => descending
                ? filtered.OrderByDescending(x => x.Amount).ThenByDescending(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id)
                : filtered.OrderBy(x => x.Amount).ThenBy(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id),
            "account" => descending
                ? filtered.OrderByDescending(x => accountById[x.Movement.AccountId].Account.Name, StringComparer.Ordinal)
                    .ThenByDescending(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id)
                : filtered.OrderBy(x => accountById[x.Movement.AccountId].Account.Name, StringComparer.Ordinal)
                    .ThenBy(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id),
            "movementType" => descending
                ? filtered.OrderByDescending(x => x.EffectiveType.ToString(), StringComparer.Ordinal)
                    .ThenByDescending(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id)
                : filtered.OrderBy(x => x.EffectiveType.ToString(), StringComparer.Ordinal)
                    .ThenBy(x => x.Movement.CreatedAtUtc).ThenBy(x => x.Movement.Id),
            _ => throw InvalidField("sortBy", "ترتيب كشف الحساب غير معروف."),
        };
        var sorted = ordered.ToList();

        AccountStatementRowDto Map(R14Movement row)
        {
            var movement = row.Movement;
            var account = accountById[movement.AccountId].Account;
            var (label, path) = R14SourceLink(row);
            return new AccountStatementRowDto(
                movement.Id, movement.BusinessDate, movement.CreatedAtUtc,
                account.Id, account.Name, account.Type.ToString(), AccountTypeLabelAr(account.Type),
                account.Currency, row.EffectiveType.ToString(), MovementTypeLabelAr(row.EffectiveType),
                row.Bucket, BucketLabelAr(row.Bucket), row.IsReversal, movement.ReversesMovementId,
                movement.TransferGroupId, Fmt(movement.Amount),
                movement.Amount > 0m ? "in" : movement.Amount < 0m ? "out" : "zero",
                runningByMovement.TryGetValue(movement.Id, out var running) ? Fmt(running) : null,
                movement.ClassificationCode, movement.SourceModule, movement.SourceDocumentId,
                label, path, movement.Reason, movement.OperatorReference,
                includeEmployee ? movement.ActorUserId : null,
                includeEmployee && movement.ActorUserId is Guid actor
                    && actorNames.TryGetValue(actor, out var name) ? name : null,
                movement.CashierShiftId,
                movement.ExternalReconciliationStatus.ToString(),
                ReconciliationLabelAr(movement.ExternalReconciliationStatus));
        }

        // Header totals from exactly the filtered rows.
        var undated = movements.Where(x => x.Movement.BusinessDate is null && Matches(x)).ToList();
        var totals = new AccountStatementTotalsDto(
            filtered.Count, Fmt(SumPositive(filtered)), Fmt(SumNegativeMagnitude(filtered)),
            Fmt(Sum(filtered)),
            filtered.Count(x => x.IsReversal), Fmt(Sum(filtered.Where(x => x.IsReversal))),
            filtered.Count(x => x.Bucket == "transfers"),
            Fmt(SumPositive(filtered.Where(x => x.Bucket == "transfers"))),
            Fmt(SumNegativeMagnitude(filtered.Where(x => x.Bucket == "transfers"))),
            Fmt(Sum(filtered.Where(x => x.Bucket == "transfers"))),
            undated.Count, Fmt(SumPositive(undated)), Fmt(SumNegativeMagnitude(undated)),
            Fmt(Sum(undated)));

        var summaries = accounts.Select(entry =>
        {
            var account = entry.Account;
            var period = periodAll.Where(x => x.Movement.AccountId == account.Id).ToList();
            var accountFiltered = filtered.Where(x => x.Movement.AccountId == account.Id).ToList();
            var opening = openingByAccount[account.Id];
            return new AccountStatementAccountSummaryDto(
                account.Id, account.Name, AccountTypeLabelAr(account.Type), account.Currency,
                account.IsActive, Fmt(opening), Fmt(SumPositive(period)),
                Fmt(SumNegativeMagnitude(period)), Fmt(Sum(period)),
                Fmt(opening + Sum(period)), accountFiltered.Count,
                Fmt(SumPositive(accountFiltered)), Fmt(SumNegativeMagnitude(accountFiltered)),
                Fmt(Sum(accountFiltered)));
        }).OrderBy(x => x.Currency, StringComparer.Ordinal)
          .ThenBy(x => x.AccountName, StringComparer.Ordinal).ToArray();

        return new AccountStatementResponse(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(Map).ToArray(),
            request.Page, request.PageSize, sorted.Count, totals, summaries,
            includeOwner, includeEmployee, clock.UtcNow);
    }
}
