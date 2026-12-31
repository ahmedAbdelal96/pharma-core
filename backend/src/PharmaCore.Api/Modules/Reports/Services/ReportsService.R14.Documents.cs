using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R14 expense / other-income documents and salaries. A document's
/// period cash effect is its posted movement dated in the period plus its
/// reversal movement dated in the period (the cashflow definition); draft
/// documents never touch cash. Salary documents are excluded without
/// employees.salary.view. Recurring due items come only from recorded
/// recurring definitions/occurrences — no schedule is invented. Salary
/// obligation (prepared month) is the operating-result expense; salary
/// payout is cash paid in the cashflow; unprepared/unknown salary is
/// disclosed, never zero.</summary>
public sealed partial class ReportsService
{
    private static string DocumentStatusLabelAr(FinancialDocumentStatus status) => status switch
    {
        FinancialDocumentStatus.Draft => "مسودة (لسه ما أثرتش على النقدية)",
        FinancialDocumentStatus.Posted => "مرحلة",
        FinancialDocumentStatus.Reversed => "معكوسة",
        _ => status.ToString(),
    };

    public async Task<ExpensesIncomeResponse> ExpensesIncomeAsync(
        ExpensesIncomeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var includeSalaries = CanSalaries(permissions);
        var includeEmployee = CanEmployee(permissions);
        if (request.EmployeeId.HasValue && !includeEmployee)
            throw new PharmaCore.Api.Common.Exceptions.ApplicationBlockedException(
                "فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        FinancialDocumentKind? kind = null;
        if (!string.IsNullOrWhiteSpace(request.Kind))
        {
            if (!Enum.TryParse<FinancialDocumentKind>(request.Kind, true, out var parsedKind))
                throw InvalidField("kind", "اختار مصروف أو إيراد آخر.");
            kind = parsedKind;
        }
        FinancialDocumentStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<FinancialDocumentStatus>(request.Status, true, out var parsedStatus))
                throw InvalidField("status", "حالة المستند غير معروفة.");
            status = parsedStatus;
        }
        var recurrence = request.Recurrence?.Trim().ToLowerInvariant();
        if (recurrence is not (null or "" or "recurring" or "oneoff"))
            throw InvalidField("recurrence", "اختار متكرر أو مرة واحدة.");
        var documentFilter = request.Document?.Trim().ToLowerInvariant();
        if (documentFilter is not (null or "" or "with" or "without"))
            throw InvalidField("document", "اختار بمستند مؤيد أو من غيره.");

        var accounts = await LoadR14AccountsAsync(request.StoreId, request.AccountId,
            request.AccountType, null, null, null, ct);
        var accountById = accounts.ToDictionary(x => x.Account.Id);
        var categories = await db.FinancialCategories.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, ct);

        var query = db.FinancialDocuments.AsNoTracking()
            .Where(x => x.BusinessDate >= from && x.BusinessDate <= to
                && accountById.Keys.Contains(x.AccountId));
        if (kind.HasValue) query = query.Where(x => x.Kind == kind.Value);
        if (request.CategoryId.HasValue) query = query.Where(x => x.CategoryId == request.CategoryId.Value);
        if (request.EmployeeId.HasValue) query = query.Where(x => x.EmployeeId == request.EmployeeId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        var documents = await query.ToListAsync(ct);
        if (!includeSalaries)
            documents = documents.Where(x => categories.GetValueOrDefault(x.CategoryId)?.Code != "SALARIES").ToList();
        if (documents.Count > 50_000)
            throw ExportLimit("مستندات المصروفات والإيرادات أكبر من الحد الآمن (50,000). ضيّق الفترة أو الفلاتر.");

        var occurrences = await db.RecurringExpenseOccurrences.AsNoTracking()
            .Where(x => x.FinancialDocumentId.HasValue)
            .ToListAsync(ct);
        var occurrenceByDocument = occurrences
            .GroupBy(x => x.FinancialDocumentId!.Value)
            .ToDictionary(g => g.Key, g => g.First());
        var definitions = await db.RecurringExpenseDefinitions.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, ct);

        var movementIds = documents.SelectMany(x => new[] { x.MovementId, x.ReversalMovementId })
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var movementsById = movementIds.Length == 0
            ? new Dictionary<Guid, AccountMovement>()
            : await db.AccountMovements.AsNoTracking()
                .Where(x => movementIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);

        var employeeIds = documents.Where(x => x.EmployeeId.HasValue)
            .Select(x => x.EmployeeId!.Value).Distinct().ToArray();
        var employeeNames = includeEmployee && employeeIds.Length > 0
            ? await db.Employees.AsNoTracking().Where(x => employeeIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.NameAr, ct)
            : new Dictionary<Guid, string>();
        var creatorIds = documents.Select(x => x.CreatedByUserId).Distinct().ToArray();
        var creatorNames = includeEmployee && creatorIds.Length > 0
            ? await db.UserAccounts.AsNoTracking().Where(x => creatorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct)
            : new Dictionary<Guid, string>();

        decimal PeriodCashEffect(FinancialDocument document)
        {
            var effect = 0m;
            if (document.MovementId is Guid movementId
                && movementsById.TryGetValue(movementId, out var movement)
                && movement.BusinessDate is { } movementDate
                && movementDate >= from && movementDate <= to)
                effect += movement.Amount;
            if (document.ReversalMovementId is Guid reversalId
                && movementsById.TryGetValue(reversalId, out var reversal)
                && reversal.BusinessDate is { } reversalDate
                && reversalDate >= from && reversalDate <= to)
                effect += reversal.Amount;
            return effect;
        }

        var needle = NormalizeSearch(request.Search);
        bool Matches(FinancialDocument document)
        {
            var isRecurring = occurrenceByDocument.ContainsKey(document.Id);
            if (recurrence == "recurring" && !isRecurring) return false;
            if (recurrence == "oneoff" && isRecurring) return false;
            var hasDocument = !string.IsNullOrWhiteSpace(document.SupportingDocumentReference);
            if (documentFilter == "with" && !hasDocument) return false;
            if (documentFilter == "without" && hasDocument) return false;
            if (needle is null) return true;
            var category = categories.GetValueOrDefault(document.CategoryId);
            return document.DocumentNumber.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || document.Description.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (document.Beneficiary?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (category?.NameAr.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (category?.Code.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || accountById[document.AccountId].Account.Name
                    .Contains(needle, StringComparison.OrdinalIgnoreCase);
        }
        var filtered = documents.Where(Matches).ToList();

        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "businessDate" : request.SortBy.Trim();
        var ordered = sortBy switch
        {
            "businessDate" => descending
                ? filtered.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id),
            "amount" => descending
                ? filtered.OrderByDescending(x => x.Amount).ThenByDescending(x => x.BusinessDate).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.Amount).ThenBy(x => x.BusinessDate).ThenBy(x => x.Id),
            "category" => descending
                ? filtered.OrderByDescending(x => categories.GetValueOrDefault(x.CategoryId)?.NameAr ?? "", StringComparer.Ordinal)
                    .ThenByDescending(x => x.BusinessDate).ThenBy(x => x.Id)
                : filtered.OrderBy(x => categories.GetValueOrDefault(x.CategoryId)?.NameAr ?? "", StringComparer.Ordinal)
                    .ThenBy(x => x.BusinessDate).ThenBy(x => x.Id),
            "account" => descending
                ? filtered.OrderByDescending(x => accountById[x.AccountId].Account.Name, StringComparer.Ordinal)
                    .ThenByDescending(x => x.BusinessDate).ThenBy(x => x.Id)
                : filtered.OrderBy(x => accountById[x.AccountId].Account.Name, StringComparer.Ordinal)
                    .ThenBy(x => x.BusinessDate).ThenBy(x => x.Id),
            "status" => descending
                ? filtered.OrderByDescending(x => x.Status.ToString(), StringComparer.Ordinal)
                    .ThenByDescending(x => x.BusinessDate).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.Status.ToString(), StringComparer.Ordinal)
                    .ThenBy(x => x.BusinessDate).ThenBy(x => x.Id),
            _ => throw InvalidField("sortBy", "ترتيب المصروفات والإيرادات غير معروف."),
        };
        var sorted = ordered.ToList();

        ExpenseIncomeRowDto Map(FinancialDocument document)
        {
            var category = categories.GetValueOrDefault(document.CategoryId);
            var account = accountById[document.AccountId].Account;
            var occurrence = occurrenceByDocument.GetValueOrDefault(document.Id);
            var definition = occurrence is null ? null
                : definitions.GetValueOrDefault(occurrence.DefinitionId);
            return new ExpenseIncomeRowDto(
                document.Id, document.DocumentNumber, document.Kind.ToString(),
                document.Kind == FinancialDocumentKind.Expense ? "مصروف" : "إيراد آخر",
                document.CategoryId, category?.Code ?? "", category?.NameAr ?? "تصنيف غير مسجل",
                category?.IsOperatingResult ?? false,
                account.Id, account.Name, account.Type.ToString(), AccountTypeLabelAr(account.Type),
                account.Currency, document.BusinessDate, Fmt(document.Amount),
                document.Description, document.Beneficiary,
                includeEmployee ? document.EmployeeId : null,
                includeEmployee && document.EmployeeId is Guid employeeId
                    && employeeNames.TryGetValue(employeeId, out var employeeName) ? employeeName : null,
                document.Status.ToString(), DocumentStatusLabelAr(document.Status),
                occurrence is not null, definition?.Name,
                occurrence is null ? "مرة واحدة"
                    : $"متكرر · استحقاق {occurrence.DueDate:yyyy-MM-dd}",
                !string.IsNullOrWhiteSpace(document.SupportingDocumentReference),
                document.SupportingDocumentReference,
                document.MovementId is Guid mid && movementsById.TryGetValue(mid, out var mv)
                    ? mv.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                document.ReversalMovementId is Guid rid && movementsById.TryGetValue(rid, out var rv)
                    ? rv.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                Fmt(PeriodCashEffect(document)),
                includeEmployee ? document.CreatedByUserId : null,
                includeEmployee && creatorNames.TryGetValue(document.CreatedByUserId, out var creator)
                    ? creator : null,
                document.CreatedAtUtc,
                [new R14ActionDto("statement", "كشف الحساب",
                    $"/reports/account-statement?accountId={account.Id}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")]);
        }

        decimal AmountOf(IEnumerable<FinancialDocument> rows) => rows.Sum(x => x.Amount);
        var expenses = filtered.Where(x => x.Kind == FinancialDocumentKind.Expense).ToList();
        var incomes = filtered.Where(x => x.Kind == FinancialDocumentKind.OtherIncome).ToList();
        decimal NetOf(List<FinancialDocument> rows) =>
            AmountOf(rows.Where(x => x.Status != FinancialDocumentStatus.Draft))
            - AmountOf(rows.Where(x => x.Status == FinancialDocumentStatus.Reversed));

        // Due recurring: recorded occurrences only, due on/before period end
        // and still Due (overdue ones before the period stay visible).
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var dueOccurrences = await db.RecurringExpenseOccurrences.AsNoTracking()
            .Where(x => x.Status == RecurringExpenseOccurrenceStatus.Due && x.DueDate <= to)
            .OrderBy(x => x.DueDate).ThenBy(x => x.Id).Take(500).ToListAsync(ct);
        var dueRows = dueOccurrences
            .Select(occurrence =>
            {
                var definition = definitions.GetValueOrDefault(occurrence.DefinitionId);
                if (definition is null) return null;
                if (request.CategoryId.HasValue && definition.CategoryId != request.CategoryId.Value)
                    return null;
                var category = categories.GetValueOrDefault(definition.CategoryId);
                if (!includeSalaries && category?.Code == "SALARIES") return null;
                return new RecurringDueDto(
                    occurrence.Id, definition.Id, definition.Name,
                    category?.NameAr ?? "تصنيف غير مسجل",
                    definition.SuggestedAccountId is Guid suggested
                        && accountById.TryGetValue(suggested, out var suggestedAccount)
                        ? suggestedAccount.Account.Name : null,
                    occurrence.DueDate,
                    Math.Max(0, businessDate.DayNumber - occurrence.DueDate.DayNumber),
                    occurrence.DueDate < businessDate,
                    definition.ExpectedAmount.HasValue ? Fmt(definition.ExpectedAmount.Value) : null,
                    definition.Cadence == RecurringExpenseCadence.Monthly
                        ? $"شهري · يوم {definition.DueDay}" : $"أسبوعي · يوم {definition.DueDay}",
                    occurrence.Status.ToString(), "مستحق ولسه ما اتعملش مستند",
                    occurrence.FinancialDocumentId);
            })
            .Where(x => x is not null).Select(x => x!).ToArray();

        var totals = new ExpensesIncomeTotalsDto(
            filtered.Count,
            filtered.Count(x => x.Status == FinancialDocumentStatus.Draft),
            filtered.Count(x => x.Status == FinancialDocumentStatus.Posted),
            filtered.Count(x => x.Status == FinancialDocumentStatus.Reversed),
            Fmt(AmountOf(expenses.Where(x => x.Status == FinancialDocumentStatus.Draft))),
            Fmt(AmountOf(incomes.Where(x => x.Status == FinancialDocumentStatus.Draft))),
            Fmt(AmountOf(expenses.Where(x => x.Status != FinancialDocumentStatus.Draft))),
            Fmt(AmountOf(incomes.Where(x => x.Status != FinancialDocumentStatus.Draft))),
            Fmt(AmountOf(expenses.Where(x => x.Status == FinancialDocumentStatus.Reversed))),
            Fmt(AmountOf(incomes.Where(x => x.Status == FinancialDocumentStatus.Reversed))),
            Fmt(NetOf(expenses)), Fmt(NetOf(incomes)),
            Fmt(filtered.Sum(PeriodCashEffect)),
            filtered.Count(x => occurrenceByDocument.ContainsKey(x.Id)),
            filtered.Count(x => !occurrenceByDocument.ContainsKey(x.Id)),
            filtered.Count(x => !string.IsNullOrWhiteSpace(x.SupportingDocumentReference)),
            filtered.Count(x => string.IsNullOrWhiteSpace(x.SupportingDocumentReference)),
            dueRows.Length, dueRows.Count(x => x.IsOverdue),
            dueRows.Any(x => x.ExpectedAmountText is not null)
                ? Fmt(dueRows.Where(x => x.ExpectedAmountText is not null)
                    .Sum(x => decimal.Parse(x.ExpectedAmountText!, CultureInfo.InvariantCulture)))
                : null,
            dueRows.Count(x => x.ExpectedAmountText is null));

        var byCategory = filtered
            .GroupBy(x => new { x.CategoryId, x.Kind })
            .Select(g =>
            {
                var category = categories.GetValueOrDefault(g.Key.CategoryId);
                var rows = g.ToList();
                return new ExpenseIncomeCategoryTotalDto(
                    g.Key.CategoryId, category?.Code ?? "", category?.NameAr ?? "تصنيف غير مسجل",
                    g.Key.Kind.ToString(),
                    g.Key.Kind == FinancialDocumentKind.Expense ? "مصروف" : "إيراد آخر",
                    rows.Count,
                    rows.Count(x => x.Status == FinancialDocumentStatus.Draft),
                    rows.Count(x => x.Status == FinancialDocumentStatus.Posted),
                    rows.Count(x => x.Status == FinancialDocumentStatus.Reversed),
                    Fmt(AmountOf(rows.Where(x => x.Status == FinancialDocumentStatus.Draft))),
                    Fmt(AmountOf(rows.Where(x => x.Status != FinancialDocumentStatus.Draft))),
                    Fmt(AmountOf(rows.Where(x => x.Status == FinancialDocumentStatus.Reversed))),
                    Fmt(NetOf(rows)), Fmt(rows.Sum(PeriodCashEffect)));
            })
            .OrderBy(x => x.Kind, StringComparer.Ordinal)
            .ThenBy(x => x.CategoryNameAr, StringComparer.Ordinal).ToArray();

        var byAccountType = filtered
            .GroupBy(x => new
            {
                accountById[x.AccountId].Account.Type,
                accountById[x.AccountId].Account.Currency,
            })
            .Select(g =>
            {
                var rows = g.ToList();
                return new ExpenseIncomeAccountTypeTotalDto(
                    g.Key.Type.ToString(), AccountTypeLabelAr(g.Key.Type), g.Key.Currency,
                    rows.Count,
                    Fmt(NetOf(rows.Where(x => x.Kind == FinancialDocumentKind.Expense).ToList())),
                    Fmt(NetOf(rows.Where(x => x.Kind == FinancialDocumentKind.OtherIncome).ToList())),
                    Fmt(rows.Sum(PeriodCashEffect)));
            })
            .OrderBy(x => x.Currency, StringComparer.Ordinal)
            .ThenBy(x => x.AccountType, StringComparer.Ordinal).ToArray();

        return new ExpensesIncomeResponse(from, to, pharmacyCalendar.TimeZoneId, businessDate,
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(Map).ToArray(),
            request.Page, request.PageSize, sorted.Count, totals, byCategory, byAccountType,
            dueRows, includeSalaries, includeEmployee, clock.UtcNow);
    }

    // ---------- Salaries ----------

    private static readonly string[] ArabicMonths =
        ["", "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو",
         "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];

    public async Task<SalariesReportResponse> SalariesReportAsync(
        SalariesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var months = new List<(int Year, int Month)>();
        for (var cursor = new DateOnly(from.Year, from.Month, 1);
             cursor <= new DateOnly(to.Year, to.Month, 1); cursor = cursor.AddMonths(1))
            months.Add((cursor.Year, cursor.Month));

        var employees = await db.Employees.AsNoTracking()
            .Where(x => !request.EmployeeId.HasValue || x.Id == request.EmployeeId.Value)
            .ToListAsync(ct);
        var obligations = await db.MonthlySalaryObligations.AsNoTracking()
            .Where(x => months.Select(m => m.Year).Contains(x.Year))
            .ToListAsync(ct);
        obligations = obligations.Where(x => months.Contains((x.Year, x.Month))).ToList();
        var obligationByKey = obligations.ToDictionary(x => (x.EmployeeId, x.Year, x.Month));

        var obligationIds = obligations.Select(x => x.Id).ToArray();
        var payments = obligationIds.Length == 0 ? []
            : await (from payment in db.SalaryPayments.AsNoTracking()
                     join document in db.FinancialDocuments.AsNoTracking()
                         on payment.FinancialDocumentId equals document.Id
                     where obligationIds.Contains(payment.ObligationId)
                     select new { Payment = payment, Document = document }).ToListAsync(ct);
        var accountNames = await db.FinancialAccounts.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x, ct);

        var needle = NormalizeSearch(request.Search);
        var rows = new List<(SalaryReportRowDto Dto, decimal Remaining, decimal Paid, int Age)>();
        foreach (var employee in employees)
        {
            if (needle is not null
                && !employee.NameAr.Contains(needle, StringComparison.OrdinalIgnoreCase)
                && !(employee.EmployeeCode?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false))
                continue;
            foreach (var (year, month) in months)
            {
                var obligation = obligationByKey.GetValueOrDefault((employee.Id, year, month));
                // Rows exist for prepared obligations, plus active employees
                // whose month is unprepared or whose salary is unknown —
                // disclosed states, never silently zero.
                if (obligation is null && employee.Status != EmploymentStatus.Active) continue;
                var employeePayments = obligation is null ? []
                    : payments.Where(x => x.Payment.ObligationId == obligation.Id)
                        .OrderBy(x => x.Payment.PaymentDate).ThenBy(x => x.Payment.CreatedAtUtc)
                        .ToList();
                if (request.AccountId.HasValue && obligation is not null
                    && !employeePayments.Any(x => x.Document.AccountId == request.AccountId.Value))
                    continue;
                var paid = employeePayments
                    .Where(x => x.Document.Status == FinancialDocumentStatus.Posted)
                    .Sum(x => x.Payment.Amount);
                var paidInPeriod = employeePayments
                    .Where(x => x.Document.Status == FinancialDocumentStatus.Posted
                        && x.Payment.PaymentDate >= from && x.Payment.PaymentDate <= to)
                    .Sum(x => x.Payment.Amount);
                string state, stateLabel;
                decimal? remaining = null;
                int? unpaidAge = null;
                if (obligation is null && employee.MonthlySalary is null)
                {
                    state = "unknown"; stateLabel = "المرتب مش متسجل (غير محسوم، مش صفر)";
                }
                else if (obligation is null)
                {
                    state = "unprepared"; stateLabel = "الشهر لسه ما اتجهزش";
                }
                else
                {
                    remaining = obligation.AgreedAmount - paid;
                    if (remaining.Value == 0m) { state = "paid"; stateLabel = "مدفوع بالكامل"; }
                    else if (paid == 0m) { state = "unpaid"; stateLabel = "لسه ما اتدفعش"; }
                    else { state = "partial"; stateLabel = "مدفوع جزء ولسه باقي"; }
                    if (remaining.Value > 0m)
                    {
                        var monthEnd = new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
                        unpaidAge = Math.Max(0, businessDate.DayNumber - monthEnd.DayNumber);
                    }
                }
                if (!string.IsNullOrWhiteSpace(request.Status)
                    && !string.Equals(state, request.Status.Trim(), StringComparison.OrdinalIgnoreCase))
                    continue;
                var dto = new SalaryReportRowDto(
                    $"{employee.Id:N}-{year:D4}-{month:D2}", employee.Id, employee.NameAr,
                    employee.EmployeeCode, employee.Status.ToString(),
                    employee.Status switch
                    {
                        EmploymentStatus.Active => "نشط",
                        EmploymentStatus.Suspended => "موقوف مؤقتًا",
                        EmploymentStatus.Retired => "متقاعد",
                        _ => "غير نشط",
                    },
                    year, month, $"{ArabicMonths[month]} {year}",
                    state, stateLabel,
                    obligation is null ? null : Fmt(obligation.AgreedAmount),
                    employee.MonthlySalary.HasValue ? Fmt(employee.MonthlySalary.Value) : null,
                    Fmt(paid), Fmt(paidInPeriod),
                    remaining.HasValue ? Fmt(remaining.Value) : null,
                    unpaidAge,
                    employeePayments.Where(x => x.Document.Status == FinancialDocumentStatus.Posted)
                        .Select(x => (DateOnly?)x.Payment.PaymentDate).Max(),
                    employeePayments.Select(x =>
                    {
                        var account = accountNames.GetValueOrDefault(x.Document.AccountId);
                        return new SalaryPaymentLineDto(
                            x.Payment.Id, x.Document.Id, Fmt(x.Payment.Amount),
                            x.Payment.PaymentDate, x.Document.AccountId,
                            account?.Name ?? "حساب غير مسجل",
                            account is null ? "أخرى" : AccountTypeLabelAr(account.Type),
                            x.Document.Status.ToString(), DocumentStatusLabelAr(x.Document.Status));
                    }).ToArray(),
                    [new R14ActionDto("expenses", "مستندات المرتبات",
                        "/reports/expenses-income?kind=Expense&search="
                        + Uri.EscapeDataString(employee.NameAr))]);
                rows.Add((dto, remaining ?? 0m, paid, unpaidAge ?? 0));
            }
        }

        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "month" : request.SortBy.Trim();
        var ordered = sortBy switch
        {
            "month" => descending
                ? rows.OrderByDescending(x => x.Dto.Year).ThenByDescending(x => x.Dto.Month)
                    .ThenBy(x => x.Dto.EmployeeName, StringComparer.Ordinal).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Dto.Year).ThenBy(x => x.Dto.Month)
                    .ThenBy(x => x.Dto.EmployeeName, StringComparer.Ordinal).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal),
            "remaining" => descending
                ? rows.OrderByDescending(x => x.Remaining).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Remaining).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal),
            "paid" => descending
                ? rows.OrderByDescending(x => x.Paid).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Paid).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal),
            "age" => descending
                ? rows.OrderByDescending(x => x.Age).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Age).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal),
            "employee" => descending
                ? rows.OrderByDescending(x => x.Dto.EmployeeName, StringComparer.Ordinal).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal)
                : rows.OrderBy(x => x.Dto.EmployeeName, StringComparer.Ordinal).ThenBy(x => x.Dto.RowKey, StringComparer.Ordinal),
            _ => throw InvalidField("sortBy", "ترتيب المرتبات غير معروف."),
        };
        var sorted = ordered.ToList();
        var prepared = rows.Where(x => x.Dto.AgreedAmountText is not null).ToList();
        var totals = new SalariesReportTotalsDto(
            rows.Count, prepared.Count,
            rows.Count(x => x.Dto.State == "unprepared"),
            rows.Count(x => x.Dto.State == "unknown"),
            rows.Count(x => x.Dto.State == "paid"),
            rows.Count(x => x.Dto.State == "partial"),
            rows.Count(x => x.Dto.State == "unpaid"),
            Fmt(prepared.Sum(x => decimal.Parse(x.Dto.AgreedAmountText!, CultureInfo.InvariantCulture))),
            Fmt(rows.Sum(x => x.Paid)),
            Fmt(rows.Sum(x => decimal.Parse(x.Dto.PaidInPeriodText, CultureInfo.InvariantCulture))),
            Fmt(prepared.Sum(x => x.Remaining)),
            rows.Select(x => x.Age).DefaultIfEmpty(0).Max());

        return new SalariesReportResponse(from, to, pharmacyCalendar.TimeZoneId, businessDate,
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(x => x.Dto).ToArray(),
            request.Page, request.PageSize, sorted.Count, totals, clock.UtcNow);
    }
}
