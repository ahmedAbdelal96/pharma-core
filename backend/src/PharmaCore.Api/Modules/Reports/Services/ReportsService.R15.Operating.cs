using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R15 operating result for any period + profit-to-cash bridge
/// (dictionary §15). One builder for day/week/custom/month; a calendar month
/// is exactly the previous monthly definition. Salary expense is the
/// prepared monthly obligation counted once, accrued by calendar days when
/// the period cuts a month; payout is cash only. The bridge reconciles to
/// the R14 cashflow/position EGP change and always shows the unexplained
/// residual. Cost/salary/owner-capital sides are masked without their
/// permission in rows, totals and exports.</summary>
public sealed partial class ReportsService
{
    private static bool CanCost(ISet<string> permissions) =>
        permissions.Contains("reports.cost.view");

    private sealed record OperatingFacts(
        DateOnly From, DateOnly To, bool IsCompleteCalendarMonth,
        int InvoiceCount, int SaleLineCount,
        decimal GrossProduct, decimal Discounts, decimal ReturnsCommercial,
        int ReturnsUnknown, decimal ProductNet, decimal ServiceIncome,
        decimal KnownNetCogs, decimal? GrossProfit, decimal? MarginPercent,
        decimal ClassifiedExpenses, decimal PharmacyFees, decimal TotalExpenses,
        decimal SalaryAccrued, decimal SalaryPaidInPeriod, decimal SalaryUnpaid,
        int SalaryObligationCount, decimal KnownLosses, int UnknownLossCost,
        decimal OtherOperatingIncome, decimal? OperatingResult,
        bool GrossComplete, bool OperatingComplete, IReadOnlyList<string> Reasons);

    private async Task<OperatingFacts> BuildOperatingFactsAsync(
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var sales = await salesReportingReader.ReadOperatingActivityAsync(fromUtc, untilUtc, ct);
        var costCoverage = await salesReportingReader.ReadCostCoverageAsync(fromUtc, untilUtc, null, ct);
        var costActivity = await inventoryReportingReader.ReadCostPeriodActivityAsync(fromUtc, untilUtc, null, ct);
        var losses = await inventoryReportingReader.ReadLossesAsync(new(fromUtc, untilUtc, null, null, 1, 1), ct);
        var categories = await cashFinancialReportingReader.ReadOperatingCategoriesAsync(from, to, 1, 1, ct);

        // Salary: prepared monthly obligation, accrued by calendar days for
        // the overlap of each month with the period. A full month accrues
        // exactly the obligation, so month = previous monthly definition.
        decimal salaryAccrued = 0m, salaryUnpaid = 0m;
        var salaryObligations = 0;
        var unknownSalary = 0;
        var unpreparedSalary = 0;
        for (var monthStart = new DateOnly(from.Year, from.Month, 1);
             monthStart <= to; monthStart = monthStart.AddMonths(1))
        {
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var overlapStart = from > monthStart ? from : monthStart;
            var overlapEnd = to < monthEnd ? to : monthEnd;
            var overlapDays = overlapEnd.DayNumber - overlapStart.DayNumber + 1;
            var daysInMonth = monthEnd.Day;
            var salary = await employeeReportingReader.ReadMonthlySalaryTotalsAsync(
                monthStart.Year, monthStart.Month, ct);
            salaryObligations += salary.ObligationCount;
            unknownSalary = Math.Max(unknownSalary, salary.ActiveEmployeesWithUnknownSalary);
            unpreparedSalary = Math.Max(unpreparedSalary, salary.ActiveEmployeesWithoutPreparedObligation);
            salaryAccrued += overlapDays == daysInMonth
                ? salary.ObligationAmount
                : Math.Round(salary.ObligationAmount * overlapDays / daysInMonth, 4,
                    MidpointRounding.AwayFromZero);
            salaryUnpaid += salary.OutstandingAmount;
        }
        var salaryPaidInPeriod = await SalaryPaidInPeriodAsync(from, to, ct);

        var productNet = sales.GrossSales - sales.Discounts - sales.CommercialReturns;
        var netCogs = costActivity.ReleasedCost - costActivity.SalesReturnReversal;
        var unknownOrPartial = costCoverage.UnknownCostLineCount + costCoverage.PartialCostLineCount;
        var reasons = new List<string>();
        if (unknownOrPartial > 0)
            reasons.Add($"تكلفة {unknownOrPartial} سطر بيع جزئية أو غير محسومة");
        if (costActivity.UnresolvedCostMovements > 0)
            reasons.Add($"{costActivity.UnresolvedCostMovements} حركة تكلفة غير محسومة");
        if (sales.UnresolvedReturnCount > 0)
            reasons.Add($"{sales.UnresolvedReturnCount} سطر مرتجع بدون ربط بسطر البيع الأصلي");
        var grossComplete = reasons.Count == 0;
        var grossProfit = grossComplete ? productNet - netCogs : (decimal?)null;
        var margin = grossProfit.HasValue && productNet > 0m
            ? grossProfit.Value * 100m / productNet : (decimal?)null;
        if (losses.UnknownCostCount > 0)
            reasons.Add($"{losses.UnknownCostCount} حركة هالك بدون تكلفة معروفة");
        if (unknownSalary > 0)
            reasons.Add($"راتب {unknownSalary} موظف نشط غير مسجل");
        if (unpreparedSalary > 0)
            reasons.Add($"استحقاق مرتبات {unpreparedSalary} موظف غير مجهز لشهر داخل الفترة");
        var operatingComplete = grossComplete && losses.UnknownCostCount == 0
            && unknownSalary == 0 && unpreparedSalary == 0;
        var totalExpenses = categories.OperatingExpenseTotal + sales.PharmacyPaymentFees;
        var operatingResult = operatingComplete
            ? grossProfit!.Value + sales.ServiceIncome - totalExpenses
              - salaryAccrued - losses.KnownLossValue + categories.OtherOperatingIncomeTotal
            : (decimal?)null;
        var isMonth = from.Day == 1 && to == from.AddMonths(1).AddDays(-1);
        return new(from, to, isMonth && to < pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            sales.InvoiceCount, sales.SaleLineCount,
            sales.GrossSales, sales.Discounts, sales.CommercialReturns,
            sales.UnresolvedReturnCount, productNet, sales.ServiceIncome,
            netCogs, grossProfit, margin,
            categories.OperatingExpenseTotal, sales.PharmacyPaymentFees, totalExpenses,
            salaryAccrued, salaryPaidInPeriod, salaryUnpaid, salaryObligations,
            losses.KnownLossValue, losses.UnknownCostCount,
            categories.OtherOperatingIncomeTotal, operatingResult,
            grossComplete, operatingComplete, reasons);
    }

    /// <summary>Cash actually paid for salaries in the period: the same
    /// movements R14 classifies into its salaries bucket (SALARIES documents
    /// and their reversals), by persisted business date. Cash only — the
    /// expense is the obligation accrual, never this payout.</summary>
    private async Task<decimal> SalaryPaidInPeriodAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var salaryMovementIds = await SalaryMovementIdsAsync(ct);
        var rows = await db.AccountMovements.AsNoTracking()
            .Where(x => x.BusinessDate != null && x.BusinessDate >= from && x.BusinessDate <= to
                && (salaryMovementIds.Contains(x.Id) || x.ClassificationCode == "SALARIES"))
            .Select(x => x.Amount).ToListAsync(ct);
        return -rows.Sum();
    }

    private OperatingPeriodTotalsDto MapOperatingTotals(
        OperatingFacts facts, ISet<string> permissions)
    {
        var includeCost = CanCost(permissions);
        var includeSalaries = CanSalaries(permissions);
        return new(facts.From, facts.To, facts.IsCompleteCalendarMonth,
            facts.InvoiceCount, facts.SaleLineCount,
            Fmt(facts.GrossProduct), Fmt(facts.Discounts), Fmt(facts.ReturnsCommercial),
            facts.ReturnsUnknown, Fmt(facts.ProductNet), Fmt(facts.ServiceIncome),
            includeCost ? Fmt(facts.KnownNetCogs) : null,
            includeCost && facts.GrossProfit.HasValue ? Fmt(facts.GrossProfit.Value) : null,
            includeCost && facts.MarginPercent.HasValue ? Fmt(facts.MarginPercent.Value) : null,
            Fmt(facts.ClassifiedExpenses), Fmt(facts.PharmacyFees), Fmt(facts.TotalExpenses),
            includeSalaries ? Fmt(facts.SalaryAccrued) : null,
            includeSalaries ? Fmt(facts.SalaryPaidInPeriod) : null,
            includeSalaries ? Fmt(facts.SalaryUnpaid) : null,
            facts.SalaryObligationCount,
            includeCost ? Fmt(facts.KnownLosses) : null, facts.UnknownLossCost,
            Fmt(facts.OtherOperatingIncome),
            includeCost && includeSalaries && facts.OperatingResult.HasValue
                ? Fmt(facts.OperatingResult.Value) : null,
            facts.GrossComplete, facts.OperatingComplete, facts.Reasons);
    }

    private static (DateOnly From, DateOnly To, string LabelAr) PreviousEquivalentPeriod(
        DateOnly from, DateOnly to)
    {
        if (from.Day == 1 && to == from.AddMonths(1).AddDays(-1))
        {
            var prevFrom = from.AddMonths(-1);
            return (prevFrom, prevFrom.AddMonths(1).AddDays(-1), "الشهر السابق");
        }
        var days = to.DayNumber - from.DayNumber + 1;
        return (from.AddDays(-days), from.AddDays(-1),
            days == 1 ? "اليوم السابق" : days == 7 ? "الأسبوع السابق (7 أيام)" : $"الفترة السابقة المكافئة ({days} يوم)");
    }

    private static string OperatingPeriodLabelAr(DateOnly from, DateOnly to)
    {
        var days = to.DayNumber - from.DayNumber + 1;
        if (from.Day == 1 && to == from.AddMonths(1).AddDays(-1)) return "شهر تقويمي";
        return days switch
        {
            1 => "يوم واحد",
            7 => "أسبوع (7 أيام)",
            _ => $"فترة مخصصة ({days} يوم)",
        };
    }

    public async Task<OperatingPeriodResponse> OperatingPeriodAsync(
        OperatingPeriodRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var search = NormalizeSearch(request.Search);
        var descending = R14Descending(request.SortDirection, defaultDescending: false);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "kind" : request.SortBy.Trim();
        if (sortBy is not ("kind" or "category" or "amount" or "documents"))
            throw InvalidField("sortBy", "ترتيب بنود نتيجة التشغيل غير معروف.");
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var current = await BuildOperatingFactsAsync(from, to, ct);
        var (prevFrom, prevTo, prevLabel) = PreviousEquivalentPeriod(from, to);
        var previous = await BuildOperatingFactsAsync(prevFrom, prevTo, ct);
        var categoriesPage = await cashFinancialReportingReader.ReadOperatingCategoriesAsync(
            from, to, 1, 100, ct);
        var allCategories = categoriesPage.Items.ToList();
        for (var page = 2; (page - 1) * 100 < categoriesPage.TotalCategoryCount; page++)
            allCategories.AddRange((await cashFinancialReportingReader
                .ReadOperatingCategoriesAsync(from, to, page, 100, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);

        var filtered = allCategories
            .Where(x => search is null || x.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.Code.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();
        IEnumerable<OperatingFinancialCategory> ordered = sortBy switch
        {
            "amount" => descending
                ? filtered.OrderByDescending(x => x.NetAmount).ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId)
                : filtered.OrderBy(x => x.NetAmount).ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId),
            "documents" => descending
                ? filtered.OrderByDescending(x => x.DocumentCount).ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId)
                : filtered.OrderBy(x => x.DocumentCount).ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId),
            "category" => descending
                ? filtered.OrderByDescending(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId)
                : filtered.OrderBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId),
            _ => filtered.OrderBy(x => x.Kind, StringComparer.Ordinal)
                .ThenBy(x => x.NameAr, StringComparer.Ordinal).ThenBy(x => x.CategoryId),
        };
        var sorted = ordered.ToList();
        var includeCost = CanCost(permissions);
        var includeSalaries = CanSalaries(permissions);
        string? Masked(decimal value, bool include) => include ? Fmt(value) : null;
        var components = new List<OperatingComponentDto>
        {
            new("productNet", "صافي مبيعات الأصناف بعد الخصم ومرتجعات الفترة",
                Fmt(current.ProductNet),
                "أساس فترة الحدوث: بيع الفترة ناقص مرتجعات حدثت في الفترة",
                "derived", current.ReturnsUnknown > 0
                    ? $"{current.ReturnsUnknown} سطر مرتجع غير مرتبط؛ الصافي لا يشمل قيمته" : null,
                $"/reports/sales-detail?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("serviceIncome", "إيراد الخدمات الإضافية (منفصل عن الأصناف)",
                Fmt(current.ServiceIncome), "خدمات على فواتير مرحلة في الفترة",
                "fact", null, $"/reports/sales-detail?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("cogs", "صافي تكلفة البضاعة المباعة المعروفة",
                Masked(current.KnownNetCogs, includeCost),
                "حركات تكلفة حدثت في الفترة: صرف بيع وتصحيحات ناقص عكس مرتجعات",
                "derived", includeCost ? null : "محجوب بالصلاحية",
                $"/reports/profitability?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&basis=event"),
            new("grossProfit", "مجمل ربح الأصناف",
                includeCost && current.GrossProfit.HasValue ? Fmt(current.GrossProfit.Value) : null,
                "صافي الأصناف ناقص صافي التكلفة، من غير الخدمات والمصاريف",
                "derived",
                !includeCost ? "محجوب بالصلاحية"
                    : current.GrossProfit.HasValue ? null
                    : "محجوب لعدم اكتمال التكلفة أو المرتجعات",
                $"/reports/profitability?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&basis=event"),
            new("expenses", "مصروفات تشغيلية مصنفة (من غير مرتبات)",
                Fmt(current.ClassifiedExpenses),
                "مستندات مرحلة بتاريخ عملها، والعكس في فترة حدوثه",
                "fact", null,
                $"/reports/expenses-income?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("fees", "رسوم دفع على الصيدلية (ضمن المصروفات مرة واحدة)",
                Fmt(current.PharmacyFees), "لقطة رسوم توزيعات دفع فواتير الفترة",
                "fact", null, $"/reports/payment-mix?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("salary", "مرتبات مستحقة موزعة على أيام الفترة",
                Masked(current.SalaryAccrued, includeSalaries),
                "استحقاق الشهر المجهز مرة واحدة؛ المدفوع نقدًا مش مصروف تاني",
                "derived", includeSalaries ? null : "محجوب بالصلاحية",
                $"/reports/salaries?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("losses", "تكلفة هالك مخزون مسجل",
                Masked(current.KnownLosses, includeCost),
                "هالك مرحل بسبب صريح، وتصحيحات الجرد مش هالك",
                "derived",
                !includeCost ? "محجوب بالصلاحية"
                    : current.UnknownLossCost > 0
                        ? $"{current.UnknownLossCost} حركة هالك بدون تكلفة معروفة" : null,
                $"/reports/inventory-losses?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("otherIncome", "إيرادات تشغيلية أخرى مصنفة",
                Fmt(current.OtherOperatingIncome),
                "من غير رأس مال المالك والتحويلات والتحصيلات",
                "fact", null,
                $"/reports/expenses-income?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            new("operatingResult", "نتيجة تشغيل الفترة",
                includeCost && includeSalaries && current.OperatingResult.HasValue
                    ? Fmt(current.OperatingResult.Value) : null,
                "مجمل الربح + خدمات − مصروفات ورسوم − مرتبات مستحقة − هالك + دخل آخر",
                "derived",
                !includeCost || !includeSalaries ? "محجوب بالصلاحية"
                    : current.OperatingResult.HasValue ? null
                    : "محجوبة لعدم اكتمال بيانات الفترة",
                $"/reports/profit-cash-bridge?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
        };
        return new(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            OperatingPeriodLabelAr(from, to),
            MapOperatingTotals(current, permissions),
            MapOperatingTotals(previous, permissions), prevLabel, components,
            sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
                .Select(x => new OperatingCategoryRowDto(x.CategoryId, x.Code, x.NameAr, x.Kind,
                    x.Kind == "Expense" ? "مصروف تشغيلي" : "دخل تشغيلي",
                    Fmt(x.NetAmount), x.DocumentCount, x.EntryCount,
                    [new R15ActionDto("documents", "المستندات",
                        $"/reports/expenses-income?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&categoryId={x.CategoryId}")]))
                .ToArray(),
            request.Page, request.PageSize, sorted.Count,
            includeCost, includeSalaries, clock.UtcNow);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        OperatingPeriodExportRowsAsync(OperatingPeriodRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await OperatingPeriodAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await OperatingPeriodAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Categories, pageReport.TotalCategoryCount);
        }, ct);
        var headers = new[] { "البند", "النوع", "صافي المبلغ", "المستندات", "الحركات" };
        string[] Cells(OperatingCategoryRowDto row) =>
            [row.NameAr, row.KindLabelAr, row.NetAmountText,
             row.DocumentCount.ToString(CultureInfo.InvariantCulture),
             row.EntryCount.ToString(CultureInfo.InvariantCulture)];
        var componentRows = report.Components.Select(c => new[]
        {
            c.LabelAr, c.Classification switch { "fact" => "حقيقة مسجلة", "derived" => "مشتق", _ => "غير متاح" },
            c.AmountText ?? c.UnavailableReasonAr ?? "غير مكتمل", "", c.BasisLabelAr,
        }).ToList();
        var totals = new[]
        {
            "نتيجة تشغيل الفترة", report.PeriodLabelAr,
            report.Current.OperatingResultText ?? "غير مكتملة",
            report.Current.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            string.Join(" · ", report.Current.IncompleteReasonsAr),
        };
        var filters = FilterSummary(("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "kind"} {request.SortDirection ?? "asc"}"),
            ("الفترة السابقة المكافئة", report.PreviousLabelAr));
        return (headers, componentRows.Concat(rows.Select(Cells)).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCategoryCount);
    }

    public async Task<string> ExportOperatingPeriodCsvAsync(
        OperatingPeriodRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await OperatingPeriodExportRowsAsync(request, permissions, ct);
        return R9Csv("نتيجة تشغيل الفترة", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportOperatingPeriodPdfAsync(
        OperatingPeriodRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await OperatingPeriodExportRowsAsync(request, permissions, ct);
        return R9Pdf("نتيجة تشغيل الفترة", period, filters, total, headers, rows, totals,
            "صافي الأصناف + خدمات − تكلفة − مصروفات ورسوم − مرتبات مستحقة − هالك + دخل آخر");
    }

    // ---------- Profit-to-cash bridge ----------

    private static string BridgeClassificationLabelAr(string classification) => classification switch
    {
        "fact" => "حقيقة مسجلة",
        "derived" => "مشتق من حقائق مسجلة",
        _ => "غير متاح",
    };

    private static BridgeLineDto BridgeLine(string key, string label, decimal? amount,
        string classification, string explanation, string? drillPath = null) =>
        new(key, label, amount.HasValue ? Fmt(amount.Value) : null, classification,
            BridgeClassificationLabelAr(classification), explanation, drillPath);

    private static decimal ParseMoney(string? text) =>
        text is null ? 0m : decimal.Parse(text, CultureInfo.InvariantCulture);

    public async Task<ProfitCashBridgeResponse> ProfitCashBridgeAsync(
        ProfitCashBridgeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (from, to) = R9Period(request.From, request.To);
        var includeOwner = CanOwnerCapital(permissions);
        var includeSalaries = CanSalaries(permissions);
        var includeCost = CanCost(permissions);
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var operating = await BuildOperatingFactsAsync(from, to, ct);
        var cashflow = await CashflowAsync(
            new CashflowRequest(from, to, null, null, null, "EGP", null, null, null, 1, 100),
            permissions, ct);
        var position = await CashPositionAsync(
            new CashPositionRequest(from, to, null, null, null, "EGP", null, null, null, null, 1, 100),
            permissions, ct);
        var customersEnd = await CustomerReader.ReadCustomersReportAsync(
            new CustomersReportQuery(to, to, null, null, null, null, null, null, null, 1, 1), ct);
        var customersStart = await CustomerReader.ReadCustomersReportAsync(
            new CustomersReportQuery(from.AddDays(-1), from.AddDays(-1), null, null, null, null, null, null, null, 1, 1), ct);
        var suppliersEnd = await R11Reader.ReadSuppliersReportAsync(
            new SuppliersReportQuery(to, to, null, null, null, null, null, null, 1, 1), ct);
        var suppliersStart = await R11Reader.ReadSuppliersReportAsync(
            new SuppliersReportQuery(from.AddDays(-1), from.AddDays(-1), null, null, null, null, null, null, 1, 1), ct);
        var inventoryEnd = await inventoryReportingReader.ReadCostLayersAsync(
            new InventoryCostLayerQuery(null, null, null, 1, 1, to), ct);
        var inventoryStart = await inventoryReportingReader.ReadCostLayersAsync(
            new InventoryCostLayerQuery(null, null, null, 1, 1, from.AddDays(-1)), ct);
        // Internal reconciliation only: the owner-inclusive change is never
        // exposed to a caller without the owner-capital permission.
        var fullPermissions = new HashSet<string>(permissions, StringComparer.Ordinal)
            { "cash.owner-capital.manage" };
        var fullCashflow = includeOwner ? cashflow : await CashflowAsync(
            new CashflowRequest(from, to, null, null, null, "EGP", null, null, null, 1, 100),
            fullPermissions, ct);
        if (snapshot is not null) await snapshot.CommitAsync(ct);

        var egpFlow = cashflow.TotalsByCurrency.FirstOrDefault(x => x.Currency == "EGP");
        var egpPosition = position.TotalsByCurrency.FirstOrDefault(x => x.Currency == "EGP");
        var cashOpening = ParseMoney(egpPosition?.OpeningText);
        var cashClosing = ParseMoney(egpPosition?.ClosingText);
        var positionChange = cashClosing - cashOpening;
        var cashChange = includeOwner
            ? ParseMoney(egpFlow?.NetChangeText)
            : ParseMoney(egpFlow?.NetExcludingOwnerCapitalText);
        var deltaCustomers = customersEnd.Totals.NetTotal - customersStart.Totals.NetTotal;
        var deltaSuppliers = suppliersEnd.Totals.NetTotal - suppliersStart.Totals.NetTotal;
        var inventoryTrustworthy = inventoryStart.HistoricalAvailable && inventoryEnd.HistoricalAvailable
            && inventoryStart.UnknownLayerCount == 0 && inventoryEnd.UnknownLayerCount == 0;
        var deltaInventory = inventoryTrustworthy
            ? inventoryEnd.KnownValue - inventoryStart.KnownValue : (decimal?)null;
        var cashFeesPaid = ParseMoney(egpFlow?.PaymentFeesText);
        var deposits = ParseMoney(egpFlow?.DepositsText);
        var withdrawals = ParseMoney(egpFlow?.WithdrawalsText);
        var openingMovements = ParseMoney(egpFlow?.OpeningBalanceText);
        var adjustments = ParseMoney(egpFlow?.AdjustmentsNetText);
        var ownerNet = includeOwner ? ParseMoney(egpFlow?.OwnerCapitalNetText) : (decimal?)null;

        var lines = new List<BridgeLineDto>
        {
            BridgeLine("operatingResult", "نتيجة تشغيل الفترة",
                includeCost && includeSalaries ? operating.OperatingResult : null,
                operating.OperatingResult.HasValue ? "derived" : "unavailable",
                !includeCost || !includeSalaries ? "محجوب بالصلاحية"
                    : operating.OperatingResult.HasValue
                        ? "نفس رقم تقرير نتيجة التشغيل لنفس الفترة"
                        : "محجوبة لعدم اكتمال بيانات الفترة: " + string.Join(" · ", operating.Reasons),
                $"/reports/operating-result?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("deltaCustomers", "تغير أرصدة العملاء (عليه − له)",
                permissions.Contains("customers.financial.view") ? -deltaCustomers : null,
                permissions.Contains("customers.financial.view") ? "derived" : "unavailable",
                permissions.Contains("customers.financial.view")
                    ? "زيادة عليه بتقلل النقدية وزيادة له بتزودها؛ نفس تعريف تقرير العملاء كما في نهاية الفترة"
                    : "محجوب بالصلاحية",
                $"/reports/customers?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("deltaSuppliers", "تغير أرصدة الموردين (علينا − لنا)",
                permissions.Contains("purchases.financial.view") ? deltaSuppliers : null,
                permissions.Contains("purchases.financial.view") ? "derived" : "unavailable",
                permissions.Contains("purchases.financial.view")
                    ? "زيادة علينا بتزود النقدية مؤقتًا وسدادها بيقللها؛ نفس تعريف تقرير الموردين"
                    : "محجوب بالصلاحية",
                $"/reports/suppliers?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("deltaInventory", "تغير قيمة المخزون بالتكلفة المعروفة",
                deltaInventory.HasValue ? -deltaInventory.Value : null,
                deltaInventory.HasValue ? "derived" : "unavailable",
                deltaInventory.HasValue
                    ? "شراء بضاعة بيزود المخزون وبيقلل النقدية؛ أثر الهالك والتكلفة داخل التغير ده ومش بيتحسب تاني"
                    : "غير متاح: طبقات تكلفة غير محسومة أو تاريخ قبل بداية تتبع التقييم؛ أثره ظاهر في الفرق غير المفسر",
                "/reports/inventory-valuation"),
            BridgeLine("salaryTiming", "فرق توقيت المرتبات (استحقاق − مدفوع نقدًا)",
                includeSalaries ? operating.SalaryAccrued - operating.SalaryPaidInPeriod : null,
                includeSalaries ? "derived" : "unavailable",
                includeSalaries
                    ? "المصروف هو الاستحقاق مرة واحدة، والنقدية بتتحرك وقت الدفع"
                    : "محجوب بالصلاحية",
                $"/reports/salaries?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("feeTiming", "فرق توقيت رسوم الدفع (رسوم الفواتير − مدفوع نقدًا)",
                operating.PharmacyFees - cashFeesPaid, "derived",
                "رسوم توزيعات دفع الفترة مقابل حركات رسوم مؤرخة في الفترة",
                $"/reports/cashflow?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("depositsWithdrawals", "إيداعات وسحوبات نقدية أخرى",
                deposits - withdrawals, "fact",
                "حركات إيداع وسحب مش تشغيلية ومش رأس مال مالك",
                $"/reports/cashflow?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("openingAdjustments", "أرصدة افتتاحية معتمدة وتسويات",
                openingMovements + adjustments, "fact",
                "حركات مؤرخة في الفترة مش داخلة في نتيجة التشغيل",
                $"/reports/cash-position?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("ownerCapital", "صافي رأس مال المالك (مساهمات − سحوبات)",
                ownerNet, includeOwner ? "fact" : "unavailable",
                includeOwner
                    ? "بره التشغيل، وبيفسر جزء من تغير النقدية"
                    : "محجوب بالصلاحية؛ تغير النقدية المعروض من غير رأس مال المالك",
                $"/reports/cashflow?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
        };
        var explained = lines
            .Where(x => x.AmountText is not null)
            .Sum(x => ParseMoney(x.AmountText));
        var hasUnavailable = lines.Any(x => x.AmountText is null);
        var residual = cashChange - explained;
        var cashFacts = new List<BridgeLineDto>
        {
            BridgeLine("collections", "تحصيلات عملاء مستلمة (نقدية، مش مبيعات)",
                ParseMoney(egpFlow?.CollectionsText), "fact",
                "نفس رقم التدفق النقدي ولوحة المالك؛ أثرها داخل تغير أرصدة العملاء فوق",
                $"/reports/customer-collections?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("supplierPayments", "دفعات لموردين (نقدية، مش مشتريات)",
                ParseMoney(egpFlow?.SupplierPaymentsText), "fact",
                "أثرها داخل تغير أرصدة الموردين فوق",
                $"/reports/cashflow?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("saleTender", "تسوية بيع فورية (نقدية، مش إيراد)",
                ParseMoney(egpFlow?.SaleTenderText), "fact",
                "نقدي ودفع فوري اتسوى وقت البيع",
                $"/reports/cashflow?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("transfers", "تحويلات داخلية بين الحسابات (إجمالي)",
                ParseMoney(egpFlow?.TransfersGrossText), "fact",
                $"صافيها {egpFlow?.TransfersNetText ?? "0"} مجمعة؛ مش بتغير إجمالي النقدية",
                $"/reports/cashflow?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            BridgeLine("capex", "مصروفات رأسمالية (أجهزة وتجهيزات)",
                null, "unavailable",
                "مفيش تصنيف رأسمالي مسجل في النظام؛ أي شراء جهاز اتسجل كمصروف داخل المصروفات، ومش بنخترع رقم"),
        };
        return new(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            includeCost && includeSalaries && operating.OperatingResult.HasValue
                ? Fmt(operating.OperatingResult.Value) : null,
            operating.OperatingComplete, operating.Reasons, lines, cashFacts,
            Fmt(explained), Fmt(cashOpening), Fmt(cashClosing), Fmt(cashChange),
            includeOwner
                ? "تغير النقدية الكلي بالجنيه (كل الحسابات)"
                : "تغير النقدية بالجنيه من غير رأس مال المالك (محجوب)",
            Fmt(residual), !hasUnavailable && residual == 0m,
            Fmt(positionChange),
            positionChange == ParseMoney(fullCashflow.TotalsByCurrency
                .FirstOrDefault(x => x.Currency == "EGP")?.NetChangeText),
            egpFlow?.UndatedCount ?? 0, egpFlow?.UndatedNetText ?? "0",
            includeOwner, includeSalaries, includeCost, clock.UtcNow);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        ProfitCashBridgeExportRowsAsync(ProfitCashBridgeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await ProfitCashBridgeAsync(request, permissions, ct);
        var headers = new[] { "البند", "المبلغ", "التصنيف", "التوضيح" };
        string[] Cells(BridgeLineDto line) =>
            [line.LabelAr, line.AmountText ?? "غير متاح", line.ClassificationLabelAr, line.ExplanationAr];
        var rows = report.Lines.Select(Cells)
            .Concat(report.CashFacts.Select(Cells)).ToList();
        var totals = new[]
        {
            report.CashChangeLabelAr, report.CashChangeText,
            $"فرق غير مفسر: {report.UnexplainedResidualText}",
            $"أول الفترة {report.CashOpeningText} · آخر الفترة {report.CashClosingText} · مفسر {report.ExplainedChangeText}",
        };
        return (headers, rows, totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            "كل الحسابات بالجنيه · حركات مؤرخة بتاريخ عمل",
            report.Lines.Count + report.CashFacts.Count);
    }

    public async Task<string> ExportProfitCashBridgeCsvAsync(
        ProfitCashBridgeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ProfitCashBridgeExportRowsAsync(request, permissions, ct);
        return R9Csv("من نتيجة التشغيل إلى النقدية", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportProfitCashBridgePdfAsync(
        ProfitCashBridgeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ProfitCashBridgeExportRowsAsync(request, permissions, ct);
        return R9Pdf("من نتيجة التشغيل إلى النقدية", period, filters, total, headers, rows, totals,
            "الفرق غير المفسر ظاهر دايمًا ومش بيتصفر بالعافية");
    }
}
