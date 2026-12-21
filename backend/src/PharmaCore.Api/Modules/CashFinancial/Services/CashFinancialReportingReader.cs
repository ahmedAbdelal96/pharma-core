using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class CashFinancialReportingReader(PharmaCoreDbContext db, IPharmacyCalendar calendar) : ICashFinancialReportingReader
{
    public async Task<CashierShiftReportResult> ReadCashierShiftsAsync(CashierShiftReportQuery query, CancellationToken cancellationToken = default)
    {
        if (query.From > query.To) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        var page = new PageRequest(query.Page, query.PageSize);
        var shifts = from shift in db.CashierShifts.AsNoTracking()
                     join account in db.FinancialAccounts.AsNoTracking() on shift.AccountId equals account.Id
                     join cashier in db.UserAccounts.AsNoTracking() on shift.CashierUserId equals cashier.Id
                     where shift.BusinessDate >= query.From && shift.BusinessDate <= query.To
                     select new { shift, account, cashier };
        if (query.AccountId.HasValue) shifts = shifts.Where(x => x.account.Id == query.AccountId.Value);
        if (query.StoreLocationId.HasValue) shifts = shifts.Where(x => x.account.StoreLocationId == query.StoreLocationId.Value);
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<CashierShiftStatus>(query.Status, true, out var status))
                throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة الوردية غير صالحة."] });
            shifts = shifts.Where(x => x.shift.Status == status);
        }
        if (query.DiscrepanciesOnly) shifts = shifts.Where(x => x.shift.Variance.HasValue && x.shift.Variance.Value != 0m);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search)) shifts = shifts.Where(x => x.account.Name.Contains(search) || x.cashier.DisplayName.Contains(search)
            || (x.shift.CloseReason != null && x.shift.CloseReason.Contains(search)) || (x.shift.ReviewNote != null && x.shift.ReviewNote.Contains(search)));

        var total = await shifts.CountAsync(cancellationToken);
        var totals = await shifts.GroupBy(_ => 1).Select(group => new
        {
            Closed = group.Count(x => x.shift.Status != CashierShiftStatus.Open),
            NeedsReview = group.Count(x => x.shift.Status == CashierShiftStatus.NeedsReview),
            ShortageCount = group.Count(x => x.shift.Variance < 0m),
            SurplusCount = group.Count(x => x.shift.Variance > 0m),
            Expected = group.Sum(x => x.shift.ExpectedClosing ?? 0m),
            Counted = group.Sum(x => x.shift.CountedClosing ?? 0m),
            Shortage = group.Sum(x => x.shift.Variance < 0m ? -(x.shift.Variance ?? 0m) : 0m),
            Surplus = group.Sum(x => x.shift.Variance > 0m ? x.shift.Variance ?? 0m : 0m),
        }).SingleOrDefaultAsync(cancellationToken);
        var rows = await shifts.OrderByDescending(x => x.shift.BusinessDate).ThenByDescending(x => x.shift.OpenedAtUtc).ThenBy(x => x.shift.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(x => new CashierShiftReportItem(x.shift.Id, x.shift.BusinessDate, x.account.Id, x.account.Name, x.cashier.Id, x.cashier.DisplayName,
                x.shift.Status.ToString(), x.shift.OpeningCountText, x.shift.ExpectedClosingText, x.shift.CountedClosingText, x.shift.VarianceText,
                x.shift.CloseReason, x.shift.ReviewNote, x.shift.OpenedAtUtc, x.shift.ClosedAtUtc))
            .ToListAsync(cancellationToken);
        return new(query.From, query.To, query.StoreLocationId, query.AccountId, query.DiscrepanciesOnly, total,
            totals?.Closed ?? 0, totals?.NeedsReview ?? 0, totals?.ShortageCount ?? 0, totals?.SurplusCount ?? 0,
            Format(totals?.Expected ?? 0m), Format(totals?.Counted ?? 0m), Format(totals?.Shortage ?? 0m), Format(totals?.Surplus ?? 0m), total,
            rows, page.Page, page.PageSize, (int)Math.Ceiling(total / (double)page.PageSize));
    }

    public async Task<FinancialCategoryActivityResult> ReadCategoryActivityAsync(FinancialCategoryActivityQuery query, CancellationToken cancellationToken = default)
    {
        if (query.From > query.To) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        var page = new PageRequest(query.Page, query.PageSize);
        var docs = db.FinancialDocuments.AsNoTracking().Where(x => (x.Status == FinancialDocumentStatus.Posted || x.Status == FinancialDocumentStatus.Reversed)
            && x.BusinessDate >= query.From && x.BusinessDate <= query.To);
        if (query.AccountId.HasValue) docs = docs.Where(x => x.AccountId == query.AccountId.Value);
        if (query.StoreLocationId.HasValue) docs = docs.Where(x => db.FinancialAccounts.Any(a => a.Id == x.AccountId && a.StoreLocationId == query.StoreLocationId.Value));
        FinancialDocumentKind? kind = null;
        if (!string.IsNullOrWhiteSpace(query.Kind) && Enum.TryParse<FinancialDocumentKind>(query.Kind, true, out var parsedKind))
        { kind = parsedKind; docs = docs.Where(x => x.Kind == parsedKind); }
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search)) docs = docs.Where(x => x.DocumentNumber.Contains(search) || x.Description.Contains(search)
            || db.FinancialCategories.Any(c => c.Id == x.CategoryId && (c.NameAr.Contains(search) || c.Code.Contains(search))));

        var grouped = from document in docs
                      join category in db.FinancialCategories.AsNoTracking() on document.CategoryId equals category.Id
                      join reversalRow in db.AccountMovements.AsNoTracking() on document.ReversalMovementId equals reversalRow.Id into reversalRows
                      from reversal in reversalRows.DefaultIfEmpty()
                      group new { document, reversal } by new { category.Id, category.NameAr, category.Kind } into groupRows
                      select new
                      {
                          groupRows.Key.Id, groupRows.Key.NameAr, groupRows.Key.Kind,
                          DocumentCount = groupRows.Count(),
                          ReversedDocumentCount = groupRows.Count(x => x.document.Status == FinancialDocumentStatus.Reversed),
                          OriginalAmount = groupRows.Sum(x => x.document.Amount),
                          ReversalAmount = groupRows.Sum(x => x.reversal == null ? 0m : Math.Abs(x.reversal.Amount)),
                      };
        var totalCategories = await grouped.CountAsync(cancellationToken);
        var originalTotal = await grouped.SumAsync(x => (decimal?)x.OriginalAmount, cancellationToken) ?? 0m;
        var reversalTotal = await (from document in docs
                                   join reversal in db.AccountMovements.AsNoTracking() on document.ReversalMovementId equals reversal.Id
                                   select (decimal?)Math.Abs(reversal.Amount)).SumAsync(cancellationToken) ?? 0m;
        var documentCount = await docs.CountAsync(cancellationToken);
        var reversedDocumentCount = await docs.CountAsync(x => x.Status == FinancialDocumentStatus.Reversed, cancellationToken);
        var rows = await grouped.OrderBy(x => x.NameAr).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new(query.From, query.To, query.StoreLocationId, query.AccountId, kind?.ToString(), documentCount, reversedDocumentCount,
            Format(originalTotal), Format(reversalTotal), Format(originalTotal - reversalTotal), totalCategories,
            rows.Select(x => new FinancialCategoryActivityItem(x.Id, x.NameAr, x.Kind.ToString(), x.DocumentCount,
                x.ReversedDocumentCount, Format(x.OriginalAmount), Format(x.ReversalAmount), Format(x.OriginalAmount - x.ReversalAmount))).ToArray(),
            page.Page, page.PageSize, (int)Math.Ceiling(totalCategories / (double)page.PageSize));
    }

    public async Task<CashFinancialActivityResult> ReadActivityAsync(CashFinancialActivityQuery query, CancellationToken cancellationToken = default)
    {
        if (query.From > query.To) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        var page = new PageRequest(query.Page, query.PageSize);
        var start = calendar.GetStartOfBusinessDateUtc(query.From);
        var until = calendar.GetStartOfBusinessDateUtc(query.To.AddDays(1));
        var movements = db.AccountMovements.AsNoTracking().Where(x => x.BusinessDate.HasValue
            ? x.BusinessDate.Value >= query.From && x.BusinessDate.Value <= query.To
            : x.CreatedAtUtc >= start && x.CreatedAtUtc < until);
        if (query.AccountId.HasValue) movements = movements.Where(x => x.AccountId == query.AccountId.Value);
        if (!query.IncludeOwnerCapital)
            movements = movements.Where(x => x.MovementType != FinancialMovementType.OwnerContribution && x.MovementType != FinancialMovementType.OwnerWithdrawal);
        var accounts = db.FinancialAccounts.AsNoTracking();
        if (query.StoreLocationId.HasValue) accounts = accounts.Where(x => x.StoreLocationId == query.StoreLocationId.Value);
        movements = movements.Where(x => accounts.Any(a => a.Id == x.AccountId));
        if (string.Equals(query.MovementType, "OwnerCapital", StringComparison.OrdinalIgnoreCase))
            movements = movements.Where(x => x.MovementType == FinancialMovementType.OwnerContribution || x.MovementType == FinancialMovementType.OwnerWithdrawal);
        else if (!string.IsNullOrWhiteSpace(query.MovementType) && Enum.TryParse<FinancialMovementType>(query.MovementType, true, out var movementType))
            movements = movements.Where(x => x.MovementType == movementType);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search)) movements = movements.Where(x => x.SourceModule.Contains(search) || x.SourceDocumentId.Contains(search) || (x.ClassificationCode != null && x.ClassificationCode.Contains(search)) || (x.Reason != null && x.Reason.Contains(search)) || db.FinancialAccounts.Any(a => a.Id == x.AccountId && a.Name.Contains(search)));

        var movementCount = await movements.CountAsync(cancellationToken);
        var incoming = await movements.Where(x => x.Amount > 0).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var outgoing = await movements.Where(x => x.Amount < 0).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var expense = await movements.Where(x => x.MovementType == FinancialMovementType.Expense && !db.AccountMovements.Any(r => r.ReversesMovementId == x.Id)).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var income = await movements.Where(x => x.MovementType == FinancialMovementType.OtherIncome && !db.AccountMovements.Any(r => r.ReversesMovementId == x.Id) && db.FinancialDocuments.Any(d => d.MovementId == x.Id && d.Kind == FinancialDocumentKind.OtherIncome && d.Status == FinancialDocumentStatus.Posted && db.FinancialCategories.Any(c => c.Id == d.CategoryId && c.IsOperatingResult))).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var fees = await movements.Where(x => x.MovementType == FinancialMovementType.PaymentProcessingFee).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var ownerContributions = await movements.Where(x => x.MovementType == FinancialMovementType.OwnerContribution && !db.AccountMovements.Any(r => r.ReversesMovementId == x.Id)).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var ownerWithdrawals = await movements.Where(x => x.MovementType == FinancialMovementType.OwnerWithdrawal && !db.AccountMovements.Any(r => r.ReversesMovementId == x.Id)).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var total = await movements.CountAsync(cancellationToken);
        var undated = movements.Where(x => x.BusinessDate == null);
        var undatedCount = await undated.CountAsync(cancellationToken);
        var undatedIncoming = await undated.Where(x => x.Amount > 0m).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var undatedOutgoing = await undated.Where(x => x.Amount < 0m).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var dailyFlows = await movements.Where(x => x.BusinessDate != null)
            .GroupBy(x => x.BusinessDate!.Value)
            .Select(group => new
            {
                BusinessDate = group.Key,
                Incoming = group.Sum(x => x.Amount > 0m ? x.Amount : 0m),
                Outgoing = group.Sum(x => x.Amount < 0m ? -x.Amount : 0m),
                OperatingExpense = group.Sum(x => x.MovementType == FinancialMovementType.Expense && !db.AccountMovements.Any(r => r.ReversesMovementId == x.Id) ? -x.Amount : 0m),
                OperatingIncome = group.Sum(x => x.MovementType == FinancialMovementType.OtherIncome && !db.AccountMovements.Any(r => r.ReversesMovementId == x.Id) && db.FinancialDocuments.Any(d => d.MovementId == x.Id && d.Kind == FinancialDocumentKind.OtherIncome && d.Status == FinancialDocumentStatus.Posted && db.FinancialCategories.Any(c => c.Id == d.CategoryId && c.IsOperatingResult)) ? x.Amount : 0m),
                MovementCount = group.Count(),
            })
            .OrderBy(x => x.BusinessDate)
            .ToListAsync(cancellationToken);
        var rows = await movements.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(page.Skip).Take(page.PageSize)
            .Join(accounts, movement => movement.AccountId, account => account.Id, (movement, account) => new { movement, account })
            .Select(x => new { MovementId = x.movement.Id, BusinessDate = x.movement.BusinessDate, x.movement.CreatedAtUtc, AccountId = x.account.Id, AccountName = x.account.Name, Type = x.movement.MovementType.ToString(), x.movement.AmountText, x.movement.ClassificationCode, x.movement.SourceModule, x.movement.SourceDocumentId, x.movement.Reason, x.movement.ActorUserId, x.movement.CashierShiftId })
            .ToListAsync(cancellationToken);
        var actors = rows.Select(x => x.ActorUserId).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var names = actors.Length == 0 ? new Dictionary<Guid, string>() : await db.UserAccounts.AsNoTracking().Where(x => actors.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
        var items = rows.Select(x => new CashFinancialActivityItem(x.MovementId, x.BusinessDate ?? calendar.GetBusinessDate(x.CreatedAtUtc), x.AccountId, x.AccountName, x.Type, x.AmountText, x.ClassificationCode, x.SourceModule, x.SourceDocumentId, x.Reason, x.ActorUserId is Guid actor && names.TryGetValue(actor, out var name) ? name : null, x.CashierShiftId)).ToList();
        var daily = dailyFlows.Select(x => new CashFinancialDailyFlowItem(x.BusinessDate, Format(x.Incoming), Format(x.Outgoing), Format(x.OperatingExpense), Format(x.OperatingIncome), x.MovementCount)).ToArray();
        return new(query.From, query.To, query.StoreLocationId, query.AccountId, Format(incoming), Format(outgoing), Format(expense), Format(income), Format(fees), Format(ownerContributions), Format(ownerWithdrawals), movementCount, total, undatedCount, Format(undatedIncoming), Format(undatedOutgoing), daily, items, page.Page, page.PageSize, (int)Math.Ceiling(total / (double)page.PageSize));
    }

    private static string Format(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
