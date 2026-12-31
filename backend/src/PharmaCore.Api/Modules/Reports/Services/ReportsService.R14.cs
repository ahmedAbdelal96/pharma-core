using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R14 accounts / cashflow / expenses / salaries / shifts. One
/// backend definition per number (dictionary §14): posted account movements
/// on the persisted Africa/Cairo business date; a reversal is classified by
/// its original movement and nets against it; internal transfers are gross
/// in/out with net zero consolidated; currencies are never summed together;
/// undated movements are disclosed separately and never bucketed by UTC or
/// insertion time; owner capital requires cash.owner-capital.manage and
/// salary amounts employees.salary.view, masked (null) in rows, totals and
/// exports otherwise. Collections are cash received, not sales; supplier
/// payments are cash paid, not purchases; salary payout is cash paid, the
/// salary expense is the prepared obligation (operating result). Screen,
/// print, CSV, XLSX and PDF consume these same DTO rows.</summary>
public sealed partial class ReportsService
{
    private const int R14MovementCap = 100_000;

    private static bool CanOwnerCapital(ISet<string> permissions) =>
        permissions.Contains("cash.owner-capital.manage");
    private static bool CanSalaries(ISet<string> permissions) =>
        permissions.Contains("employees.salary.view");

    private static string AccountTypeLabelAr(FinancialAccountType type) => type switch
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

    private static string MovementTypeLabelAr(FinancialMovementType type) => type switch
    {
        FinancialMovementType.SaleTender => "تسوية بيع (نقدي/دفع فوري)",
        FinancialMovementType.PaymentProcessingFee => "رسوم معالجة دفع",
        FinancialMovementType.CustomerCollection => "تحصيل / توريد عميل",
        FinancialMovementType.SaleRefund => "مردود نقدي لعميل (مرتجع بيع)",
        FinancialMovementType.SupplierPurchase => "شراء نقدي من مورد",
        FinancialMovementType.SupplierPayment => "دفعة لمورد",
        FinancialMovementType.SupplierReturn => "مرتجع مشتريات",
        FinancialMovementType.SupplierRefund => "رد نقدي من مورد",
        FinancialMovementType.CashDeposit => "إيداع نقدي",
        FinancialMovementType.CashWithdrawal => "سحب نقدي",
        FinancialMovementType.OwnerContribution => "مساهمة مالك",
        FinancialMovementType.OwnerWithdrawal => "سحب مالك",
        FinancialMovementType.Expense => "مصروف",
        FinancialMovementType.OtherIncome => "إيراد آخر",
        FinancialMovementType.InternalTransfer => "تحويل داخلي بين الحسابات",
        FinancialMovementType.Adjustment => "تسوية",
        FinancialMovementType.OpeningBalance => "رصيد افتتاحي معتمد",
        FinancialMovementType.Reversal => "عكس حركة",
        _ => type.ToString(),
    };

    private static string BucketLabelAr(string bucket) => bucket switch
    {
        "saleTender" => "تسوية بيع فورية (مش مبيعات)",
        "collections" => "تحصيلات وتوريدات عملاء (مش مبيعات)",
        "otherIncome" => "إيراد آخر",
        "supplierRefunds" => "رد نقدي من موردين",
        "deposits" => "إيداعات نقدية",
        "refunds" => "مردودات نقدية لعملاء",
        "supplierPayments" => "دفعات لموردين (مش مشتريات ولا مصروف)",
        "expenses" => "مصروفات (من غير مرتبات)",
        "salaries" => "مرتبات مدفوعة نقدًا (المصروف هو الاستحقاق)",
        "fees" => "رسوم معالجة دفع على الصيدلية",
        "withdrawals" => "سحوبات نقدية",
        "opening" => "رصيد افتتاحي معتمد",
        "adjustments" => "تسويات",
        "ownerCapital" => "رأس مال المالك (مساهمات وسحوبات)",
        "transfers" => "تحويلات داخلية (صافيها صفر مجمعة)",
        _ => "أخرى",
    };

    private sealed record R14Movement(
        AccountMovement Movement, FinancialMovementType EffectiveType, bool IsSalary)
    {
        public string Bucket => EffectiveType switch
        {
            FinancialMovementType.SaleTender => "saleTender",
            FinancialMovementType.CustomerCollection => "collections",
            FinancialMovementType.OtherIncome => "otherIncome",
            FinancialMovementType.SupplierRefund or FinancialMovementType.SupplierReturn => "supplierRefunds",
            FinancialMovementType.CashDeposit => "deposits",
            FinancialMovementType.SaleRefund => "refunds",
            FinancialMovementType.SupplierPayment or FinancialMovementType.SupplierPurchase => "supplierPayments",
            FinancialMovementType.Expense => IsSalary ? "salaries" : "expenses",
            FinancialMovementType.PaymentProcessingFee => "fees",
            FinancialMovementType.CashWithdrawal => "withdrawals",
            FinancialMovementType.OpeningBalance => "opening",
            FinancialMovementType.Adjustment => "adjustments",
            FinancialMovementType.OwnerContribution or FinancialMovementType.OwnerWithdrawal => "ownerCapital",
            FinancialMovementType.InternalTransfer => "transfers",
            _ => "other",
        };
        public bool IsReversal => Movement.MovementType == FinancialMovementType.Reversal;
        public decimal Amount => Movement.Amount;
    }

    private sealed record R14Account(FinancialAccount Account, string StoreNameAr);

    private void R14Page(int page, int pageSize)
    {
        if (page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        R9PageSize(pageSize);
    }

    private static bool R14Descending(string? direction, bool defaultDescending = true) =>
        string.IsNullOrWhiteSpace(direction) ? defaultDescending
        : string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? true
        : string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase) ? false
        : throw InvalidField("sortDirection", "اتجاه الترتيب لازم يكون تصاعدي أو تنازلي.");

    private async Task<List<R14Account>> LoadR14AccountsAsync(
        Guid? storeId, Guid? accountId, string? accountType, string? currency,
        string? status, string? search, CancellationToken ct)
    {
        FinancialAccountType? type = null;
        if (!string.IsNullOrWhiteSpace(accountType))
        {
            if (!Enum.TryParse<FinancialAccountType>(accountType, true, out var parsed))
                throw InvalidField("accountType", "نوع الحساب غير معروف.");
            type = parsed;
        }
        bool? active = status?.Trim().ToLowerInvariant() switch
        {
            null or "" or "all" => null,
            "active" => true,
            "inactive" => false,
            _ => throw InvalidField("status", "حالة الحساب لازم تكون نشط أو موقوف أو الكل."),
        };
        var query = from account in db.FinancialAccounts.AsNoTracking()
                    join store in db.StoreLocations.AsNoTracking()
                        on account.StoreLocationId equals store.Id
                    select new { Account = account, StoreNameAr = store.NameAr };
        if (storeId.HasValue) query = query.Where(x => x.Account.StoreLocationId == storeId.Value);
        if (accountId.HasValue) query = query.Where(x => x.Account.Id == accountId.Value);
        if (type.HasValue) query = query.Where(x => x.Account.Type == type.Value);
        if (!string.IsNullOrWhiteSpace(currency))
        {
            var code = currency.Trim().ToUpperInvariant();
            query = query.Where(x => x.Account.Currency == code);
        }
        if (active.HasValue) query = query.Where(x => x.Account.IsActive == active.Value);
        var needle = NormalizeSearch(search);
        if (needle is not null)
            query = query.Where(x => x.Account.Name.Contains(needle) || x.StoreNameAr.Contains(needle));
        var rows = await query.ToListAsync(ct);
        return rows.Select(x => new R14Account(x.Account, x.StoreNameAr)).ToList();
    }

    /// <summary>All movements of the given accounts, classified once: a
    /// reversal takes its original movement's type (and salary flag), so
    /// every R14 report nets reversals in the same bucket.</summary>
    private async Task<List<R14Movement>> LoadR14MovementsAsync(
        IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
    {
        if (accountIds.Count == 0) return [];
        var count = await db.AccountMovements.AsNoTracking()
            .CountAsync(x => accountIds.Contains(x.AccountId), ct);
        if (count > R14MovementCap)
            throw ExportLimit("حركات الحسابات أكبر من الحد الآمن للتقرير (100,000 حركة). اختار حسابًا أو مخزنًا محددًا.");
        var movements = await db.AccountMovements.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId))
            .OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .ToListAsync(ct);
        var originalIds = movements.Where(x => x.ReversesMovementId.HasValue)
            .Select(x => x.ReversesMovementId!.Value).Distinct().ToArray();
        var originals = originalIds.Length == 0
            ? new Dictionary<Guid, AccountMovement>()
            : await db.AccountMovements.AsNoTracking()
                .Where(x => originalIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
        var salaryMovementIds = await SalaryMovementIdsAsync(ct);
        return movements.Select(movement =>
        {
            var original = movement.ReversesMovementId is Guid id
                ? originals.GetValueOrDefault(id) : null;
            var effective = movement.MovementType == FinancialMovementType.Reversal && original is not null
                ? original.MovementType : movement.MovementType;
            var isSalary = salaryMovementIds.Contains(movement.Id)
                || (original is not null && salaryMovementIds.Contains(original.Id))
                || movement.ClassificationCode == "SALARIES"
                || original?.ClassificationCode == "SALARIES";
            return new R14Movement(movement, effective, isSalary);
        }).ToList();
    }

    private async Task<HashSet<Guid>> SalaryMovementIdsAsync(CancellationToken ct)
    {
        var ids = await (from document in db.FinancialDocuments.AsNoTracking()
                         join category in db.FinancialCategories.AsNoTracking()
                             on document.CategoryId equals category.Id
                         where category.Code == "SALARIES"
                         select new { document.MovementId, document.ReversalMovementId })
            .ToListAsync(ct);
        var set = new HashSet<Guid>();
        foreach (var row in ids)
        {
            if (row.MovementId.HasValue) set.Add(row.MovementId.Value);
            if (row.ReversalMovementId.HasValue) set.Add(row.ReversalMovementId.Value);
        }
        return set;
    }

    private static decimal Sum(IEnumerable<R14Movement> rows) => rows.Sum(x => x.Amount);
    private static decimal SumPositive(IEnumerable<R14Movement> rows) =>
        rows.Where(x => x.Amount > 0m).Sum(x => x.Amount);
    private static decimal SumNegativeMagnitude(IEnumerable<R14Movement> rows) =>
        rows.Where(x => x.Amount < 0m).Sum(x => -x.Amount);

    private static List<R14Movement> InPeriod(IEnumerable<R14Movement> rows, DateOnly from, DateOnly to) =>
        rows.Where(x => x.Movement.BusinessDate is { } date && date >= from && date <= to).ToList();

    // ---------- Cash position / close ----------

    public async Task<CashPositionResponse> CashPositionAsync(
        CashPositionRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var includeOwner = CanOwnerCapital(permissions);
        var accounts = await LoadR14AccountsAsync(request.StoreId, request.AccountId,
            request.AccountType, request.Currency, request.Status, request.Search, ct);
        var movements = await LoadR14MovementsAsync(accounts.Select(x => x.Account.Id).ToArray(), ct);
        var byAccount = movements.GroupBy(x => x.Movement.AccountId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var accountIds = accounts.Select(x => x.Account.Id).ToArray();
        var reconciliations = accountIds.Length == 0 ? []
            : await db.CashBalanceReconciliations.AsNoTracking()
                .Where(x => accountIds.Contains(x.AccountId))
                .OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc)
                .ToListAsync(ct);

        var computed = accounts.Select(entry =>
        {
            var account = entry.Account;
            var rows = byAccount.GetValueOrDefault(account.Id) ?? [];
            var opening = Sum(rows.Where(x => x.Movement.BusinessDate is { } d && d < from));
            var period = InPeriod(rows, from, to);
            var external = period.Where(x => !x.IsReversal
                && x.Bucket is not ("transfers" or "ownerCapital")).ToList();
            var transfers = period.Where(x => !x.IsReversal && x.Bucket == "transfers").ToList();
            var reversals = period.Where(x => x.IsReversal && x.Bucket != "ownerCapital").ToList();
            var owner = period.Where(x => x.Bucket == "ownerCapital").ToList();
            var closing = opening + Sum(period);
            var undated = rows.Where(x => x.Movement.BusinessDate is null).ToList();
            var future = rows.Where(x => x.Movement.BusinessDate is { } d && d > to).ToList();
            var current = Sum(rows);
            var unreconciled = period.Count(x => x.Movement.ExternalReconciliationStatus
                is ExternalReconciliationStatus.OperatorAttested or ExternalReconciliationStatus.Exception);
            var accountReconciliations = reconciliations.Where(x => x.AccountId == account.Id).ToList();
            var exceptions = new List<string>();
            if (closing < 0m) exceptions.Add("رصيد آخر الفترة بالسالب");
            if (current < 0m && closing >= 0m) exceptions.Add("الرصيد الحالي بالسالب");
            if (!account.IsActive && current != 0m) exceptions.Add("حساب موقوف ولسه فيه رصيد");
            if (undated.Count > 0) exceptions.Add($"{undated.Count} حركة بدون تاريخ عمل");
            if (unreconciled > 0) exceptions.Add($"{unreconciled} حركة لسه مش متطابقة خارجيًا");
            if (accountReconciliations.Any(x => x.Variance != 0m))
                exceptions.Add("في فرق عدّ نقدية مسجل محتاج مراجعة");
            var dto = new CashPositionRowDto(
                account.Id, account.Name, account.Type.ToString(), AccountTypeLabelAr(account.Type),
                account.StoreLocationId, entry.StoreNameAr, account.Currency,
                account.IsActive, account.IsDefault,
                Fmt(opening), Fmt(SumPositive(external)), Fmt(SumNegativeMagnitude(external)),
                Fmt(SumPositive(transfers)), Fmt(SumNegativeMagnitude(transfers)), Fmt(Sum(transfers)),
                Fmt(Sum(reversals)), includeOwner ? Fmt(Sum(owner)) : null,
                Fmt(closing), Fmt(Sum(undated)), undated.Count,
                Fmt(Sum(future)), Fmt(current),
                period.Count, closing < 0m, !account.IsActive && current != 0m,
                unreconciled, accountReconciliations.Count(x => x.Variance != 0m),
                accountReconciliations.FirstOrDefault()?.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                accountReconciliations.FirstOrDefault() is { } last ? Fmt(last.Variance) : null,
                exceptions,
                [new R14ActionDto("statement", "كشف الحساب",
                    $"/reports/account-statement?accountId={account.Id}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")]);
            return (Entry: entry, Dto: dto, Opening: opening,
                ExternalIn: SumPositive(external), ExternalOut: SumNegativeMagnitude(external),
                InternalIn: SumPositive(transfers), InternalOut: SumNegativeMagnitude(transfers),
                InternalNet: Sum(transfers), ReversalsNet: Sum(reversals),
                OwnerNet: Sum(owner), Closing: closing, UndatedNet: Sum(undated),
                UndatedCount: undated.Count, FutureNet: Sum(future), Current: current,
                Unreconciled: unreconciled);
        }).ToList();

        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "closing" : request.SortBy.Trim();
        IOrderedEnumerable<(R14Account Entry, CashPositionRowDto Dto, decimal Opening, decimal ExternalIn, decimal ExternalOut, decimal InternalIn, decimal InternalOut, decimal InternalNet, decimal ReversalsNet, decimal OwnerNet, decimal Closing, decimal UndatedNet, int UndatedCount, decimal FutureNet, decimal Current, int Unreconciled)> ordered = sortBy switch
        {
            "closing" => descending ? computed.OrderByDescending(x => x.Closing) : computed.OrderBy(x => x.Closing),
            "current" => descending ? computed.OrderByDescending(x => x.Current) : computed.OrderBy(x => x.Current),
            "opening" => descending ? computed.OrderByDescending(x => x.Opening) : computed.OrderBy(x => x.Opening),
            "externalIn" => descending ? computed.OrderByDescending(x => x.ExternalIn) : computed.OrderBy(x => x.ExternalIn),
            "externalOut" => descending ? computed.OrderByDescending(x => x.ExternalOut) : computed.OrderBy(x => x.ExternalOut),
            "account" => descending
                ? computed.OrderByDescending(x => x.Entry.Account.Name, StringComparer.Ordinal)
                : computed.OrderBy(x => x.Entry.Account.Name, StringComparer.Ordinal),
            "type" => descending
                ? computed.OrderByDescending(x => x.Entry.Account.Type.ToString(), StringComparer.Ordinal)
                : computed.OrderBy(x => x.Entry.Account.Type.ToString(), StringComparer.Ordinal),
            _ => throw InvalidField("sortBy", "ترتيب مركز النقدية غير معروف."),
        };
        var sorted = ordered.ThenBy(x => x.Entry.Account.Currency, StringComparer.Ordinal)
            .ThenBy(x => x.Entry.Account.Name, StringComparer.Ordinal)
            .ThenBy(x => x.Entry.Account.Id).ToList();

        var totals = computed.GroupBy(x => x.Entry.Account.Currency)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CashPositionCurrencyTotalDto(
                g.Key, g.Count(), g.Count(x => x.Entry.Account.IsActive),
                Fmt(g.Sum(x => x.Opening)), Fmt(g.Sum(x => x.ExternalIn)), Fmt(g.Sum(x => x.ExternalOut)),
                Fmt(g.Sum(x => x.InternalIn)), Fmt(g.Sum(x => x.InternalOut)), Fmt(g.Sum(x => x.InternalNet)),
                Fmt(g.Sum(x => x.ReversalsNet)), includeOwner ? Fmt(g.Sum(x => x.OwnerNet)) : null,
                Fmt(g.Sum(x => x.Closing)), Fmt(g.Sum(x => x.UndatedNet)), g.Sum(x => x.UndatedCount),
                Fmt(g.Sum(x => x.FutureNet)), Fmt(g.Sum(x => x.Current)),
                g.Count(x => x.Closing < 0m),
                g.Count(x => !x.Entry.Account.IsActive && x.Current != 0m),
                g.Sum(x => x.Unreconciled)))
            .ToArray();
        var byType = computed
            .GroupBy(x => new { x.Entry.Account.Type, x.Entry.Account.Currency, x.Entry.Account.IsActive })
            .OrderBy(g => g.Key.Currency, StringComparer.Ordinal)
            .ThenByDescending(g => g.Key.IsActive).ThenBy(g => g.Key.Type.ToString(), StringComparer.Ordinal)
            .Select(g => new CashPositionTypeSliceDto(
                g.Key.Type.ToString(), AccountTypeLabelAr(g.Key.Type), g.Key.Currency, g.Key.IsActive,
                g.Count(), Fmt(g.Sum(x => x.Opening)), Fmt(g.Sum(x => x.ExternalIn)),
                Fmt(g.Sum(x => x.ExternalOut)), Fmt(g.Sum(x => x.InternalNet)),
                Fmt(g.Sum(x => x.ReversalsNet)), includeOwner ? Fmt(g.Sum(x => x.OwnerNet)) : null,
                Fmt(g.Sum(x => x.Closing)), Fmt(g.Sum(x => x.UndatedNet)), Fmt(g.Sum(x => x.Current))))
            .ToArray();

        return new CashPositionResponse(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(x => x.Dto).ToArray(),
            request.Page, request.PageSize, sorted.Count, totals, byType,
            includeOwner, clock.UtcNow);
    }

    // ---------- Cashflow ----------

    public async Task<CashflowResponse> CashflowAsync(
        CashflowRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var includeOwner = CanOwnerCapital(permissions);
        var includeSalaries = CanSalaries(permissions);
        var accounts = await LoadR14AccountsAsync(request.StoreId, request.AccountId,
            request.AccountType, request.Currency, null, request.Search, ct);
        var movements = await LoadR14MovementsAsync(accounts.Select(x => x.Account.Id).ToArray(), ct);
        var byAccount = movements.GroupBy(x => x.Movement.AccountId)
            .ToDictionary(g => g.Key, g => g.ToList());

        decimal Bucket(List<R14Movement> rows, string bucket) =>
            Sum(rows.Where(x => x.Bucket == bucket));

        var computed = accounts.Select(entry =>
        {
            var account = entry.Account;
            var rows = byAccount.GetValueOrDefault(account.Id) ?? [];
            var period = InPeriod(rows, from, to);
            var expenses = Bucket(period, "expenses");
            var salaries = Bucket(period, "salaries");
            // Without salary permission the salary payout stays inside the
            // expenses bucket (labelled شامل المرتبات) instead of leaking
            // its split; the total cash effect is unchanged.
            var shownExpenses = includeSalaries ? expenses : expenses + salaries;
            var ownerNet = Bucket(period, "ownerCapital");
            var transfersIn = SumPositive(period.Where(x => x.Bucket == "transfers"));
            var transfersOut = SumNegativeMagnitude(period.Where(x => x.Bucket == "transfers"));
            var externalRows = period.Where(x => x.Bucket is not ("transfers" or "ownerCapital")).ToList();
            var externalIn = SumPositive(externalRows);
            var externalOut = SumNegativeMagnitude(externalRows);
            var netExcludingOwner = Sum(period.Where(x => x.Bucket != "ownerCapital"));
            var dto = new CashflowRowDto(
                account.Id, account.Name, account.Type.ToString(), AccountTypeLabelAr(account.Type),
                account.StoreLocationId, entry.StoreNameAr, account.Currency, account.IsActive,
                Fmt(Bucket(period, "saleTender")), Fmt(Bucket(period, "collections")),
                Fmt(Bucket(period, "otherIncome")), Fmt(Bucket(period, "supplierRefunds")),
                Fmt(Bucket(period, "deposits")),
                Fmt(-Bucket(period, "refunds")), Fmt(-Bucket(period, "supplierPayments")),
                Fmt(-shownExpenses), includeSalaries ? Fmt(-salaries) : null,
                Fmt(-Bucket(period, "fees")), Fmt(-Bucket(period, "withdrawals")),
                Fmt(Bucket(period, "opening")), Fmt(Bucket(period, "adjustments")),
                includeOwner ? Fmt(ownerNet) : null,
                Fmt(transfersIn), Fmt(transfersOut), Fmt(transfersIn - transfersOut),
                Fmt(externalIn), Fmt(externalOut),
                Fmt(netExcludingOwner), includeOwner ? Fmt(netExcludingOwner + ownerNet) : null,
                period.Count,
                [new R14ActionDto("statement", "كشف الحساب",
                    $"/reports/account-statement?accountId={account.Id}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")]);
            return (Entry: entry, Dto: dto, Period: period, Rows: rows,
                NetExcludingOwner: netExcludingOwner, OwnerNet: ownerNet,
                ExternalIn: externalIn, ExternalOut: externalOut);
        }).ToList();

        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "net" : request.SortBy.Trim();
        var ordered = sortBy switch
        {
            "net" => descending ? computed.OrderByDescending(x => x.NetExcludingOwner) : computed.OrderBy(x => x.NetExcludingOwner),
            "externalIn" => descending ? computed.OrderByDescending(x => x.ExternalIn) : computed.OrderBy(x => x.ExternalIn),
            "externalOut" => descending ? computed.OrderByDescending(x => x.ExternalOut) : computed.OrderBy(x => x.ExternalOut),
            "account" => descending
                ? computed.OrderByDescending(x => x.Entry.Account.Name, StringComparer.Ordinal)
                : computed.OrderBy(x => x.Entry.Account.Name, StringComparer.Ordinal),
            "type" => descending
                ? computed.OrderByDescending(x => x.Entry.Account.Type.ToString(), StringComparer.Ordinal)
                : computed.OrderBy(x => x.Entry.Account.Type.ToString(), StringComparer.Ordinal),
            _ => throw InvalidField("sortBy", "ترتيب التدفق النقدي غير معروف."),
        };
        var sorted = ordered.ThenBy(x => x.Entry.Account.Currency, StringComparer.Ordinal)
            .ThenBy(x => x.Entry.Account.Name, StringComparer.Ordinal)
            .ThenBy(x => x.Entry.Account.Id).ToList();

        var totals = computed.GroupBy(x => x.Entry.Account.Currency)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var period = g.SelectMany(x => x.Period).ToList();
                var undated = g.SelectMany(x => x.Rows)
                    .Where(x => x.Movement.BusinessDate is null).ToList();
                var expenses = Bucket(period, "expenses");
                var salaries = Bucket(period, "salaries");
                var shownExpenses = includeSalaries ? expenses : expenses + salaries;
                var ownerNet = Bucket(period, "ownerCapital");
                var transfersIn = SumPositive(period.Where(x => x.Bucket == "transfers"));
                var transfersOut = SumNegativeMagnitude(period.Where(x => x.Bucket == "transfers"));
                var externalRows = period.Where(x => x.Bucket is not ("transfers" or "ownerCapital")).ToList();
                var netExcludingOwner = Sum(period.Where(x => x.Bucket != "ownerCapital"));
                return new CashflowCurrencyTotalDto(
                    g.Key, g.Count(),
                    Fmt(Bucket(period, "saleTender")), Fmt(Bucket(period, "collections")),
                    period.Count(x => x.EffectiveType == FinancialMovementType.CustomerCollection
                        && !x.IsReversal),
                    Fmt(Bucket(period, "otherIncome")), Fmt(Bucket(period, "supplierRefunds")),
                    Fmt(Bucket(period, "deposits")),
                    Fmt(-Bucket(period, "refunds")), Fmt(-Bucket(period, "supplierPayments")),
                    Fmt(-shownExpenses), includeSalaries ? Fmt(-salaries) : null,
                    Fmt(-Bucket(period, "fees")), Fmt(-Bucket(period, "withdrawals")),
                    Fmt(Bucket(period, "opening")), Fmt(Bucket(period, "adjustments")),
                    includeOwner ? Fmt(ownerNet) : null,
                    Fmt(transfersIn), Fmt(transfersOut), Fmt(transfersIn - transfersOut),
                    Fmt(Math.Min(transfersIn, transfersOut)),
                    Fmt(SumPositive(externalRows)), Fmt(SumNegativeMagnitude(externalRows)),
                    Fmt(netExcludingOwner), includeOwner ? Fmt(netExcludingOwner + ownerNet) : null,
                    period.Count, undated.Count, Fmt(SumPositive(undated)),
                    Fmt(SumNegativeMagnitude(undated)), Fmt(Sum(undated)));
            }).ToArray();

        var daily = computed
            .SelectMany(x => x.Period.Select(m => (x.Entry.Account.Currency, Movement: m)))
            .GroupBy(x => new { Date = x.Movement.Movement.BusinessDate!.Value, x.Currency })
            .OrderBy(g => g.Key.Date).ThenBy(g => g.Key.Currency, StringComparer.Ordinal)
            .Select(g =>
            {
                var rows = g.Select(x => x.Movement).ToList();
                var external = rows.Where(x => x.Bucket is not ("transfers" or "ownerCapital")).ToList();
                return new CashflowDailyDto(g.Key.Date, g.Key.Currency,
                    Fmt(SumPositive(external)), Fmt(SumNegativeMagnitude(external)),
                    Fmt(Sum(rows.Where(x => x.Bucket == "transfers"))),
                    Fmt(Sum(rows.Where(x => x.Bucket != "ownerCapital"))), rows.Count);
            }).ToArray();

        return new CashflowResponse(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(x => x.Dto).ToArray(),
            request.Page, request.PageSize, sorted.Count, totals, daily,
            includeOwner, includeSalaries, clock.UtcNow);
    }
}

public sealed partial class ReportsService
{
    /// <summary>Searchable account combobox options, inactive accounts
    /// included so their balances stay reachable in R14 reports.</summary>
    public async Task<IReadOnlyList<ReportAccountOptionDto>> AccountOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct)
    {
        var accounts = await LoadR14AccountsAsync(null, null, null, null, null, search, ct);
        return accounts
            .OrderByDescending(x => selectedId.HasValue && x.Account.Id == selectedId.Value)
            .ThenByDescending(x => x.Account.IsActive)
            .ThenBy(x => x.Account.Name, StringComparer.Ordinal)
            .Take(Math.Clamp(limit, 1, 100))
            .Select(x => new ReportAccountOptionDto(x.Account.Id, x.Account.Name,
                x.Account.Type.ToString(), AccountTypeLabelAr(x.Account.Type),
                x.Account.Currency, x.Account.IsActive, x.Account.StoreLocationId,
                x.StoreNameAr))
            .ToArray();
    }

    public async Task<IReadOnlyList<ReportEmployeeEntityOptionDto>> EmployeeEntityOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct)
    {
        var needle = NormalizeSearch(search);
        var query = db.Employees.AsNoTracking();
        if (needle is not null)
            query = query.Where(x => x.NameAr.Contains(needle)
                || (x.EmployeeCode != null && x.EmployeeCode.Contains(needle))
                || (selectedId.HasValue && x.Id == selectedId.Value));
        var rows = await query.OrderBy(x => x.NameAr).Take(Math.Clamp(limit, 1, 100)).ToListAsync(ct);
        return rows.Select(x => new ReportEmployeeEntityOptionDto(x.Id, x.NameAr, x.EmployeeCode,
            x.Status.ToString(), x.Status switch
            {
                PharmaCore.Api.Modules.Employees.Entities.EmploymentStatus.Active => "نشط",
                PharmaCore.Api.Modules.Employees.Entities.EmploymentStatus.Suspended => "موقوف مؤقتًا",
                PharmaCore.Api.Modules.Employees.Entities.EmploymentStatus.Retired => "متقاعد",
                _ => "غير نشط",
            })).ToArray();
    }

    public async Task<IReadOnlyList<ReportFinancialCategoryOptionDto>> FinancialCategoryOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct)
    {
        var needle = NormalizeSearch(search);
        var query = db.FinancialCategories.AsNoTracking();
        if (needle is not null)
            query = query.Where(x => x.NameAr.Contains(needle) || x.Code.Contains(needle)
                || (selectedId.HasValue && x.Id == selectedId.Value));
        var rows = await query.OrderBy(x => x.Kind).ThenBy(x => x.SortOrder).ThenBy(x => x.NameAr)
            .Take(Math.Clamp(limit, 1, 100)).ToListAsync(ct);
        return rows.Select(x => new ReportFinancialCategoryOptionDto(x.Id, x.Code, x.NameAr,
            x.Kind.ToString(), x.Kind == FinancialCategoryKind.Expense ? "مصروف" : "إيراد آخر",
            x.IsActive)).ToArray();
    }
}
