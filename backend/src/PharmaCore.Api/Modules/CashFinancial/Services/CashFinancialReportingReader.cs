using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed partial class CashFinancialReportingReader(PharmaCoreDbContext db, IPharmacyCalendar calendar) : ICashFinancialReportingReader
{
    private sealed class OperatingCategorySqlRow
    {
        public Guid? CategoryId { get; set; }
        public string? Code { get; set; }
        public string? NameAr { get; set; }
        public string? Kind { get; set; }
        public decimal? NetAmount { get; set; }
        public int? DocumentCount { get; set; }
        public int? EntryCount { get; set; }
        public int TotalCategoryCount { get; set; }
        public decimal OperatingExpenseTotal { get; set; }
        public decimal OtherOperatingIncomeTotal { get; set; }
    }

    private sealed class OperatingDetailSqlRow
    {
        public Guid EntryId { get; set; }
        public Guid FinancialDocumentId { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly BusinessDate { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryNameAr { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string EntryKind { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string SourceReference { get; set; } = string.Empty;
        public int TotalCount { get; set; }
    }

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

    public async Task<OperatingFinancialCategoriesPage> ReadOperatingCategoriesAsync(DateOnly from, DateOnly to, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (from > to) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        var page = new PageRequest(pageNumber, pageSize);
        var rows = await db.Database.SqlQuery<OperatingCategorySqlRow>($"""
            WITH operating_entries AS (
                SELECT document.id AS financial_document_id, category.id AS category_id, category.code AS category_code,
                       category.name_ar AS category_name_ar, document.kind::text AS document_kind,
                       movement.amount, movement.id AS entry_id
                FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.movement_id
                WHERE document.status IN ('Posted', 'Reversed') AND document.kind = 'Expense' AND category.code <> 'SALARIES'
                  AND movement.business_date BETWEEN {from} AND {to}
                UNION ALL
                SELECT document.id, category.id, category.code, category.name_ar, document.kind::text,
                       movement.amount, movement.id
                FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.reversal_movement_id
                WHERE document.status IN ('Posted', 'Reversed') AND document.kind = 'Expense' AND category.code <> 'SALARIES'
                  AND movement.business_date BETWEEN {from} AND {to}
                UNION ALL
                SELECT document.id, category.id, category.code, category.name_ar, document.kind::text,
                       movement.amount, movement.id
                FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.movement_id
                WHERE document.status IN ('Posted', 'Reversed') AND document.kind = 'OtherIncome' AND category.is_operating_result
                  AND movement.business_date BETWEEN {from} AND {to}
                UNION ALL
                SELECT document.id, category.id, category.code, category.name_ar, document.kind::text,
                       movement.amount, movement.id
                FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.reversal_movement_id
                WHERE document.status IN ('Posted', 'Reversed') AND document.kind = 'OtherIncome' AND category.is_operating_result
                  AND movement.business_date BETWEEN {from} AND {to}
            ), grouped AS (
                SELECT category_id, category_code, category_name_ar,
                       CASE WHEN document_kind = 'Expense' THEN 'Expense' ELSE 'OtherIncome' END AS kind,
                       sum(CASE WHEN document_kind = 'Expense' THEN -amount ELSE amount END)::numeric AS net_amount,
                       count(DISTINCT financial_document_id)::int AS document_count, count(*)::int AS entry_count
                FROM operating_entries
                GROUP BY category_id, category_code, category_name_ar, document_kind
            )
            SELECT category_id AS "CategoryId", category_code AS "Code", category_name_ar AS "NameAr", kind AS "Kind",
                   net_amount AS "NetAmount", document_count AS "DocumentCount", entry_count AS "EntryCount",
                   (SELECT count(*)::int FROM grouped) AS "TotalCategoryCount",
                   (SELECT coalesce(sum(net_amount) FILTER (WHERE kind = 'Expense'), 0)::numeric FROM grouped) AS "OperatingExpenseTotal",
                   (SELECT coalesce(sum(net_amount) FILTER (WHERE kind = 'OtherIncome'), 0)::numeric FROM grouped) AS "OtherOperatingIncomeTotal"
            FROM (SELECT * FROM grouped ORDER BY kind, category_name_ar, category_id OFFSET {page.Skip} LIMIT {page.PageSize}) page
            RIGHT JOIN (SELECT 1) totals ON true
            """).ToListAsync(cancellationToken);
        var totalCount = rows.FirstOrDefault()?.TotalCategoryCount ?? 0;
        return new(rows.Where(x => x.CategoryId.HasValue).Select(x => new OperatingFinancialCategory(x.CategoryId!.Value, x.Code!, x.NameAr!, x.Kind!, x.NetAmount ?? 0m, x.DocumentCount ?? 0, x.EntryCount ?? 0)).ToArray(),
            rows.FirstOrDefault()?.OperatingExpenseTotal ?? 0m, rows.FirstOrDefault()?.OtherOperatingIncomeTotal ?? 0m, totalCount, page.Page, page.PageSize);
    }

    public async Task<OperatingFinancialDetailsPage> ReadOperatingCategoryDetailsAsync(DateOnly from, DateOnly to, Guid categoryId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (from > to) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        var page = new PageRequest(pageNumber, pageSize);
        var total = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM (
                SELECT movement.id FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.movement_id
                WHERE document.status IN ('Posted', 'Reversed') AND category.id = {categoryId}
                  AND ((document.kind = 'Expense' AND category.code <> 'SALARIES') OR (document.kind = 'OtherIncome' AND category.is_operating_result))
                  AND movement.business_date BETWEEN {from} AND {to}
                UNION ALL
                SELECT movement.id FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.reversal_movement_id
                WHERE document.status IN ('Posted', 'Reversed') AND category.id = {categoryId}
                  AND ((document.kind = 'Expense' AND category.code <> 'SALARIES') OR (document.kind = 'OtherIncome' AND category.is_operating_result))
                  AND movement.business_date BETWEEN {from} AND {to}
            ) entries
            """).SingleAsync(cancellationToken);
        var rows = await db.Database.SqlQuery<OperatingDetailSqlRow>($"""
            WITH operating_entries AS (
                SELECT document.id AS financial_document_id, document.document_number, movement.business_date,
                       category.code AS category_code, category.name_ar AS category_name_ar, document.kind::text AS document_kind,
                       document.description, 'Original'::text AS entry_kind, movement.amount, movement.id AS entry_id,
                       coalesce(document.supporting_document_reference, document.document_number) AS source_reference, category.id AS category_id
                FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.movement_id
                WHERE document.status IN ('Posted', 'Reversed')
                  AND ((document.kind = 'Expense' AND category.code <> 'SALARIES') OR (document.kind = 'OtherIncome' AND category.is_operating_result))
                  AND movement.business_date BETWEEN {from} AND {to}
                UNION ALL
                SELECT document.id, document.document_number, movement.business_date, category.code, category.name_ar, document.kind::text,
                       document.description, 'Reversal'::text, movement.amount, movement.id,
                       coalesce(document.supporting_document_reference, document.document_number), category.id
                FROM financial_documents document
                JOIN financial_categories category ON category.id = document.category_id
                JOIN account_movements movement ON movement.id = document.reversal_movement_id
                WHERE document.status IN ('Posted', 'Reversed')
                  AND ((document.kind = 'Expense' AND category.code <> 'SALARIES') OR (document.kind = 'OtherIncome' AND category.is_operating_result))
                  AND movement.business_date BETWEEN {from} AND {to}
            )
            SELECT entry_id AS "EntryId", financial_document_id AS "FinancialDocumentId", document_number AS "DocumentNumber",
                   business_date AS "BusinessDate", category_code AS "CategoryCode", category_name_ar AS "CategoryNameAr",
                   CASE WHEN document_kind = 'Expense' THEN 'Expense' ELSE 'OtherIncome' END AS "Kind",
                   description AS "Description", entry_kind AS "EntryKind",
                   CASE WHEN document_kind = 'Expense' THEN -amount ELSE amount END::numeric AS "Amount",
                   source_reference AS "SourceReference", count(*) OVER()::int AS "TotalCount"
            FROM operating_entries WHERE category_id = {categoryId}
            ORDER BY business_date DESC, document_number DESC, entry_kind, entry_id OFFSET {page.Skip} LIMIT {page.PageSize}
            """).ToListAsync(cancellationToken);
        return new(rows.Select(x => new OperatingFinancialDetail(x.EntryId, x.FinancialDocumentId, x.DocumentNumber, x.BusinessDate,
            x.CategoryCode, x.CategoryNameAr, x.Kind, x.Description, x.EntryKind, x.Amount, x.SourceReference)).ToArray(), total, page.Page, page.PageSize);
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


    public async Task<CashOwnerDashboardFinance> ReadOwnerDashboardFinanceAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (from > to) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken) : null;

        var collectionMovements = db.AccountMovements.AsNoTracking().Where(movement =>
            movement.MovementType == FinancialMovementType.CustomerCollection
            || (movement.MovementType == FinancialMovementType.Reversal && movement.ReversesMovementId != null
                && db.AccountMovements.Any(original => original.Id == movement.ReversesMovementId
                    && original.MovementType == FinancialMovementType.CustomerCollection)));
        var dated = collectionMovements.Where(movement => movement.BusinessDate >= from && movement.BusinessDate <= to);
        var collections = await dated.SumAsync(movement => (decimal?)movement.Amount, cancellationToken) ?? 0m;
        var collectionCount = await dated.CountAsync(movement => movement.MovementType == FinancialMovementType.CustomerCollection, cancellationToken);
        var undated = collectionMovements.Where(movement => movement.BusinessDate == null);
        var undatedCount = await undated.CountAsync(movement => movement.MovementType == FinancialMovementType.CustomerCollection, cancellationToken);
        var undatedAmount = await undated.SumAsync(movement => (decimal?)movement.Amount, cancellationToken) ?? 0m;

        var accountBalances = await db.FinancialAccounts.AsNoTracking()
            .Select(account => new
            {
                account.Type, account.Currency, account.IsActive,
                Balance = db.AccountMovements.Where(movement => movement.AccountId == account.Id)
                    .Sum(movement => (decimal?)movement.Amount) ?? 0m,
            }).ToListAsync(cancellationToken);
        var slices = accountBalances
            .GroupBy(account => new { account.Type, account.Currency, account.IsActive })
            .Select(group => new CashPositionSlice(group.Key.Type.ToString(), TypeLabelAr(group.Key.Type),
                group.Key.Currency, group.Key.IsActive, group.Count(), group.Sum(account => account.Balance)))
            .OrderBy(slice => slice.Currency).ThenByDescending(slice => slice.IsActive).ThenBy(slice => slice.Type)
            .ToArray();

        var receivableByCustomer = await db.CustomerReceivables.AsNoTracking()
            .GroupBy(row => row.CustomerId)
            .Select(group => new { CustomerId = group.Key, Amount = group.Sum(row => row.OutstandingAmount) })
            .ToListAsync(cancellationToken);
        var creditByCustomer = await db.CustomerCreditEntries.AsNoTracking()
            .GroupBy(row => row.CustomerId)
            .Select(group => new { CustomerId = group.Key, Amount = group.Sum(row => row.RemainingAmount) })
            .ToListAsync(cancellationToken);
        var customerSigned = receivableByCustomer.ToDictionary(row => row.CustomerId, row => row.Amount);
        foreach (var credit in creditByCustomer)
            customerSigned[credit.CustomerId] = customerSigned.GetValueOrDefault(credit.CustomerId) - credit.Amount;
        var customers = SummarizeParties(customerSigned.Values);

        var supplierSigned = await db.SupplierPayables.AsNoTracking()
            .GroupBy(row => row.SupplierId)
            .Select(group => group.Sum(row => row.OutstandingAmount))
            .ToListAsync(cancellationToken);
        var suppliers = SummarizeParties(supplierSigned);

        var pending = await db.FinancialOpeningBalances.AsNoTracking()
            .CountAsync(row => row.Status == FinancialOpeningBalanceStatus.PendingApproval, cancellationToken);
        var exceptions = await db.CashBalanceReconciliations.AsNoTracking()
            .CountAsync(row => row.Variance != 0, cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        var inactiveEgp = accountBalances.Where(account => !account.IsActive && account.Currency == "EGP").ToArray();
        return new(collections, collectionCount, undatedCount, undatedAmount, slices, customers, suppliers, pending, exceptions,
            inactiveEgp.Count(account => account.Balance != 0m), inactiveEgp.Sum(account => account.Balance));
    }

    // Positive signed = due FROM the party side that owes the pharmacy in this
    // summary's frame; callers label customer/supplier directions explicitly.
    private static PartyBalanceSummary SummarizeParties(IEnumerable<decimal> signedBalances)
    {
        var values = signedBalances.ToArray();
        var dueFrom = values.Where(value => value > 0m).Sum();
        var dueTo = values.Where(value => value < 0m).Sum(value => -value);
        return new(dueFrom, values.Count(value => value > 0m), dueTo, values.Count(value => value < 0m), dueFrom - dueTo);
    }

    private static string TypeLabelAr(FinancialAccountType type) => type switch
    {
        FinancialAccountType.CashDrawer => "درج النقدية",
        FinancialAccountType.Safe => "الخزنة",
        FinancialAccountType.InstaPay => "إنستاباي",
        FinancialAccountType.VodafoneCash => "فودافون كاش",
        FinancialAccountType.Wallet => "محفظة إلكترونية",
        FinancialAccountType.BankAccount => "حساب بنكي",
        FinancialAccountType.CardSettlement => "تسوية بطاقات",
        _ => "أخرى",
    };

    public async Task<CashFinancialActivityResult> ReadActivityAsync(CashFinancialActivityQuery query, CancellationToken cancellationToken = default)
    {
        if (query.From > query.To) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["from"] = ["بداية الفترة يجب أن تسبق نهايتها."] });
        var page = new PageRequest(query.Page, query.PageSize);
        // R14: period rows are dated movements only. Undated movements keep
        // the same filters in a separate subtotal and are never bucketed by
        // insertion/UTC time; header totals come from the filtered rows.
        var movements = db.AccountMovements.AsNoTracking();
        if (query.AccountId.HasValue) movements = movements.Where(x => x.AccountId == query.AccountId.Value);
        if (!query.IncludeOwnerCapital)
            movements = movements.Where(x => x.MovementType != FinancialMovementType.OwnerContribution && x.MovementType != FinancialMovementType.OwnerWithdrawal);
        var accounts = db.FinancialAccounts.AsNoTracking();
        if (query.StoreLocationId.HasValue) accounts = accounts.Where(x => x.StoreLocationId == query.StoreLocationId.Value);
        movements = movements.Where(x => accounts.Any(a => a.Id == x.AccountId));
        if (string.Equals(query.MovementType, "CustomerCollectionsNet", StringComparison.OrdinalIgnoreCase))
            // Drilldown contract for the owner-dashboard collections KPI: dated
            // customer collections net of their reversals, nothing undated.
            movements = movements.Where(x => x.BusinessDate != null
                && (x.MovementType == FinancialMovementType.CustomerCollection
                    || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null
                        && db.AccountMovements.Any(original => original.Id == x.ReversesMovementId
                            && original.MovementType == FinancialMovementType.CustomerCollection))));
        else if (string.Equals(query.MovementType, "OwnerCapital", StringComparison.OrdinalIgnoreCase))
            movements = movements.Where(x => x.MovementType == FinancialMovementType.OwnerContribution || x.MovementType == FinancialMovementType.OwnerWithdrawal);
        else if (!string.IsNullOrWhiteSpace(query.MovementType) && Enum.TryParse<FinancialMovementType>(query.MovementType, true, out var movementType))
            movements = movements.Where(x => x.MovementType == movementType);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search)) movements = movements.Where(x => x.SourceModule.Contains(search) || x.SourceDocumentId.Contains(search) || (x.ClassificationCode != null && x.ClassificationCode.Contains(search)) || (x.Reason != null && x.Reason.Contains(search)) || db.FinancialAccounts.Any(a => a.Id == x.AccountId && a.Name.Contains(search)));

        var undatedMovements = movements.Where(x => x.BusinessDate == null);
        movements = movements.Where(x => x.BusinessDate != null
            && x.BusinessDate.Value >= query.From && x.BusinessDate.Value <= query.To);
        var movementCount = await movements.CountAsync(cancellationToken);
        var incoming = await movements.Where(x => x.Amount > 0).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var outgoing = await movements.Where(x => x.Amount < 0).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var expense = -(await movements.Where(x => (x.MovementType == FinancialMovementType.Expense && x.ClassificationCode != "SALARIES") || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.Expense && o.ClassificationCode != "SALARIES"))).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m);
        var income = await movements.Where(x => (x.MovementType == FinancialMovementType.OtherIncome && db.FinancialDocuments.Any(d => d.MovementId == x.Id && d.Kind == FinancialDocumentKind.OtherIncome && db.FinancialCategories.Any(c => c.Id == d.CategoryId && c.IsOperatingResult))) || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.OtherIncome && db.FinancialDocuments.Any(d => d.MovementId == o.Id && d.Kind == FinancialDocumentKind.OtherIncome && db.FinancialCategories.Any(c => c.Id == d.CategoryId && c.IsOperatingResult))))).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var fees = -(await movements.Where(x => x.MovementType == FinancialMovementType.PaymentProcessingFee || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.PaymentProcessingFee))).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m);
        var ownerContributions = await movements.Where(x => x.MovementType == FinancialMovementType.OwnerContribution || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.OwnerContribution))).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var ownerWithdrawals = -(await movements.Where(x => x.MovementType == FinancialMovementType.OwnerWithdrawal || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.OwnerWithdrawal))).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m);
        var total = await movements.CountAsync(cancellationToken);
        var undated = undatedMovements;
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
                OperatingExpense = group.Sum(x => (x.MovementType == FinancialMovementType.Expense && x.ClassificationCode != "SALARIES") || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.Expense && o.ClassificationCode != "SALARIES")) ? -x.Amount : 0m),
                OperatingIncome = group.Sum(x => (x.MovementType == FinancialMovementType.OtherIncome && db.FinancialDocuments.Any(d => d.MovementId == x.Id && d.Kind == FinancialDocumentKind.OtherIncome && db.FinancialCategories.Any(c => c.Id == d.CategoryId && c.IsOperatingResult))) || (x.MovementType == FinancialMovementType.Reversal && x.ReversesMovementId != null && db.AccountMovements.Any(o => o.Id == x.ReversesMovementId && o.MovementType == FinancialMovementType.OtherIncome && db.FinancialDocuments.Any(d => d.MovementId == o.Id && d.Kind == FinancialDocumentKind.OtherIncome && db.FinancialCategories.Any(c => c.Id == d.CategoryId && c.IsOperatingResult)))) ? x.Amount : 0m),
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
