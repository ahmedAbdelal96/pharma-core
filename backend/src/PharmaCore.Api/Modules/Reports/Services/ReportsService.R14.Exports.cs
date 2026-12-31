using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R14 exports: full filtered+sorted result from the same DTO rows
/// as the screen, under one snapshot, rejecting above 10,000 records
/// instead of truncating. Masked sides stay masked in export cells.</summary>
public sealed partial class ReportsService
{
    private async Task<List<T>> R14ExportRowsAsync<T>(
        Func<int, Task<(IReadOnlyList<T> Items, int TotalCount)>> readPage, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var rows = new List<T>();
        var total = 0;
        for (var page = 1; ; page++)
        {
            var (items, totalCount) = await readPage(page);
            total = totalCount;
            if (total > 10_000)
                throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفترة أو الفلاتر.");
            rows.AddRange(items);
            if (rows.Count >= total || items.Count == 0) break;
        }
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return rows;
    }

    private static string MaskedCell(string? value, bool include) =>
        include ? value ?? "—" : "محجوب بالصلاحية";

    // ---------- Cash position ----------

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        CashPositionExportRowsAsync(CashPositionRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await CashPositionAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await CashPositionAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var headers = new[] { "الحساب", "النوع", "المخزن", "العملة", "الحالة", "رصيد أول الفترة", "داخل خارجي (قبل العكس)", "خارج خارجي (قبل العكس)", "تحويلات داخلة", "تحويلات خارجة", "صافي التحويلات", "صافي العكس", "صافي رأس مال المالك", "رصيد آخر الفترة", "حركات بدون تاريخ عمل (صافي)", "حركات بعد الفترة (صافي)", "الرصيد الحالي الدفتري", "استثناءات" };
        string[] Cells(CashPositionRowDto row) =>
        [
            row.AccountName, row.AccountTypeLabelAr, row.StoreNameAr, row.Currency,
            row.IsActive ? "نشط" : "موقوف", row.OpeningText, row.ExternalInText, row.ExternalOutText,
            row.InternalInText, row.InternalOutText, row.InternalNetText, row.ReversalsNetText,
            MaskedCell(row.OwnerCapitalNetText, report.IncludeOwnerCapital),
            row.ClosingText, $"{row.UndatedNetText} ({row.UndatedCount})",
            row.FutureDatedNetText, row.CurrentBookText,
            row.ExceptionLabelsAr.Count == 0 ? "—" : string.Join(" · ", row.ExceptionLabelsAr),
        ];
        var egp = report.TotalsByCurrency.FirstOrDefault(x => x.Currency == "EGP");
        var totals = egp is null
            ? headers.Select(_ => "").ToArray()
            : new[]
            {
                "الإجمالي (كامل الفلتر · EGP)", $"{egp.AccountCount} حساب", "", "EGP", "",
                egp.OpeningText, egp.ExternalInText, egp.ExternalOutText,
                egp.InternalInText, egp.InternalOutText, egp.InternalNetText, egp.ReversalsNetText,
                MaskedCell(egp.OwnerCapitalNetText, report.IncludeOwnerCapital),
                egp.ClosingText, $"{egp.UndatedNetText} ({egp.UndatedCount})",
                egp.FutureDatedNetText, egp.CurrentBookText,
                string.Join(" · ", report.TotalsByCurrency.Where(x => x.Currency != "EGP")
                    .Select(x => $"{x.Currency}: آخر الفترة {x.ClosingText} · الحالي {x.CurrentBookText}")),
            };
        var filters = FilterSummary(("حساب محدد", request.AccountId), ("مخزن محدد", request.StoreId),
            ("نوع الحساب", request.AccountType), ("العملة", request.Currency),
            ("الحالة", request.Status), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "closing"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportCashPositionCsvAsync(
        CashPositionRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await CashPositionExportRowsAsync(request, permissions, ct);
        return R9Csv("مركز النقدية وتقفيل الحسابات", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportCashPositionPdfAsync(
        CashPositionRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await CashPositionExportRowsAsync(request, permissions, ct);
        return R9Pdf("مركز النقدية وتقفيل الحسابات", period, filters, total, headers, rows, totals,
            "أول الفترة + داخل خارجي − خارج خارجي + صافي التحويلات + صافي العكس + صافي رأس مال المالك = آخر الفترة لكل حساب وعملة");
    }

    // ---------- Cashflow ----------

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        CashflowExportRowsAsync(CashflowRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await CashflowAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await CashflowAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var expensesHeader = report.IncludeSalaries
            ? "مصروفات (من غير مرتبات)" : "مصروفات شاملة المرتبات (تفصيل المرتبات محجوب)";
        var headers = new[] { "الحساب", "النوع", "المخزن", "العملة", "تسوية بيع فورية (مش مبيعات)", "تحصيلات عملاء (مش مبيعات)", "إيراد آخر", "رد من موردين", "إيداعات", "مردودات لعملاء", "دفعات لموردين (مش مشتريات)", expensesHeader, "مرتبات مدفوعة نقدًا", "رسوم دفع", "سحوبات", "رصيد افتتاحي", "تسويات (صافي)", "صافي رأس مال المالك", "تحويلات داخلة", "تحويلات خارجة", "صافي التحويلات", "صافي التغير من غير رأس مال المالك", "صافي التغير الكلي" };
        string[] Cells(CashflowRowDto row) =>
        [
            row.AccountName, row.AccountTypeLabelAr, row.StoreNameAr, row.Currency,
            row.SaleTenderText, row.CollectionsText, row.OtherIncomeText,
            row.SupplierRefundsText, row.DepositsText, row.RefundsText,
            row.SupplierPaymentsText, row.ExpensesText,
            MaskedCell(row.SalariesPaidText, report.IncludeSalaries),
            row.PaymentFeesText, row.WithdrawalsText, row.OpeningBalanceText,
            row.AdjustmentsNetText, MaskedCell(row.OwnerCapitalNetText, report.IncludeOwnerCapital),
            row.TransfersInText, row.TransfersOutText, row.TransfersNetText,
            row.NetExcludingOwnerCapitalText,
            MaskedCell(row.NetChangeText, report.IncludeOwnerCapital),
        ];
        var egp = report.TotalsByCurrency.FirstOrDefault(x => x.Currency == "EGP");
        var totals = egp is null
            ? headers.Select(_ => "").ToArray()
            : new[]
            {
                "الإجمالي (كامل الفلتر · EGP)", $"{egp.AccountCount} حساب", "", "EGP",
                egp.SaleTenderText, egp.CollectionsText, egp.OtherIncomeText,
                egp.SupplierRefundsText, egp.DepositsText, egp.RefundsText,
                egp.SupplierPaymentsText, egp.ExpensesText,
                MaskedCell(egp.SalariesPaidText, report.IncludeSalaries),
                egp.PaymentFeesText, egp.WithdrawalsText, egp.OpeningBalanceText,
                egp.AdjustmentsNetText, MaskedCell(egp.OwnerCapitalNetText, report.IncludeOwnerCapital),
                egp.TransfersInText, egp.TransfersOutText, egp.TransfersNetText,
                egp.NetExcludingOwnerCapitalText,
                MaskedCell(egp.NetChangeText, report.IncludeOwnerCapital),
            };
        var filters = FilterSummary(("حساب محدد", request.AccountId), ("مخزن محدد", request.StoreId),
            ("نوع الحساب", request.AccountType), ("العملة", request.Currency),
            ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "net"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportCashflowCsvAsync(
        CashflowRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await CashflowExportRowsAsync(request, permissions, ct);
        return R9Csv("التدفق النقدي", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportCashflowPdfAsync(
        CashflowRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await CashflowExportRowsAsync(request, permissions, ct);
        return R9Pdf("التدفق النقدي", period, filters, total, headers, rows, totals,
            "كل بند صافي بعد عكسه في الفترة؛ التحصيل مش مبيعات والدفعة للمورد مش مشتريات والتحويلات الداخلية صافيها صفر مجمعة");
    }

    // ---------- Account statement ----------

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        AccountStatementExportRowsAsync(AccountStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await AccountStatementAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await AccountStatementAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var headers = new[] { "تاريخ العمل", "الحساب", "نوع الحساب", "العملة", "نوع الحركة", "البند", "المبلغ (موجب داخل / سالب خارج)", "رصيد الحساب بعد الحركة", "المصدر", "المستند", "السبب", "الموظف", "المطابقة الخارجية" };
        string[] Cells(AccountStatementRowDto row) =>
        [
            row.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "بدون تاريخ عمل",
            row.AccountName, row.AccountTypeLabelAr, row.Currency,
            row.MovementTypeLabelAr + (row.IsReversal ? " (عكس)" : ""), row.BucketLabelAr,
            row.AmountText, row.RunningBalanceText ?? "—",
            row.SourceLabelAr ?? row.SourceModule, row.SourceDocumentId,
            row.Reason ?? "—",
            IdentityCell(row.ActorName, report.IncludeEmployee, "غير مسجل"),
            row.ExternalReconciliationLabelAr,
        ];
        var totals = new[]
        {
            "الإجمالي (كامل الفلتر)", $"{report.Totals.MovementCount} حركة", "", "", "",
            $"داخل {report.Totals.InText} · خارج {report.Totals.OutText}",
            report.Totals.NetText, "", "", "", "", "", "",
        };
        var filters = FilterSummary(("حساب محدد", request.AccountId), ("مخزن محدد", request.StoreId),
            ("نوع الحساب", request.AccountType), ("نوع الحركة", request.MovementType),
            ("موظف محدد", request.EmployeeUserId), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "occurred"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportAccountStatementCsvAsync(
        AccountStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await AccountStatementExportRowsAsync(request, permissions, ct);
        return R9Csv("كشف حسابات النقدية", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportAccountStatementPdfAsync(
        AccountStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await AccountStatementExportRowsAsync(request, permissions, ct);
        return R9Pdf("كشف حسابات النقدية", period, filters, total, headers, rows, totals,
            "إجماليات الترويسة من نفس الحركات المفلترة؛ الرصيد الجاري محسوب زمنيًا لكل حساب لوحده");
    }

    // ---------- Expenses / other income ----------

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        ExpensesIncomeExportRowsAsync(ExpensesIncomeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await ExpensesIncomeAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await ExpensesIncomeAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var headers = new[] { "تاريخ العمل", "رقم المستند", "النوع", "التصنيف", "الحساب", "نوع الحساب", "العملة", "المبلغ", "الوصف", "المستفيد", "الموظف", "الحالة", "متكرر / مرة واحدة", "مستند مؤيد", "أثر نقدي في الفترة" };
        string[] Cells(ExpenseIncomeRowDto row) =>
        [
            row.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.DocumentNumber, row.KindLabelAr, row.CategoryNameAr, row.AccountName,
            row.AccountTypeLabelAr, row.Currency, row.AmountText, row.Description,
            row.Beneficiary ?? "—",
            IdentityCell(row.EmployeeName, report.IncludeEmployee, "—"),
            row.StatusLabelAr, row.RecurrenceLabelAr ?? "مرة واحدة",
            row.HasSupportingDocument ? row.SupportingDocumentReference ?? "موجود" : "من غير مستند مؤيد",
            row.PeriodCashEffectText,
        ];
        var totals = new[]
        {
            "الإجمالي (كامل الفلتر)", $"{report.Totals.DocumentCount} مستند", "",
            $"مصروف صافي {report.Totals.NetExpenseText} · إيراد آخر صافي {report.Totals.NetOtherIncomeText}",
            "", "", "", "", "", "", "", "", "", "",
            report.Totals.PeriodCashEffectText,
        };
        var filters = FilterSummary(("حساب محدد", request.AccountId), ("مخزن محدد", request.StoreId),
            ("نوع الحساب", request.AccountType), ("النوع", request.Kind),
            ("تصنيف محدد", request.CategoryId), ("موظف محدد", request.EmployeeId),
            ("الحالة", request.Status), ("التكرار", request.Recurrence),
            ("المستند المؤيد", request.Document), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "businessDate"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportExpensesIncomeCsvAsync(
        ExpensesIncomeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ExpensesIncomeExportRowsAsync(request, permissions, ct);
        return R9Csv("المصروفات والإيرادات الأخرى", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportExpensesIncomePdfAsync(
        ExpensesIncomeRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ExpensesIncomeExportRowsAsync(request, permissions, ct);
        return R9Pdf("المصروفات والإيرادات الأخرى", period, filters, total, headers, rows, totals,
            "المسودة ما بتأثرش على النقدية؛ الأثر النقدي في الفترة هو حركة الترحيل والعكس المؤرخة في الفترة");
    }

    // ---------- Salaries ----------

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SalariesExportRowsAsync(SalariesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await SalariesReportAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await SalariesReportAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var headers = new[] { "الموظف", "كود الموظف", "الشهر", "الحالة", "الاستحقاق المجهز (مصروف الشهر)", "المرتب الشهري المسجل حاليًا", "المدفوع نقدًا", "المدفوع في الفترة", "المتبقي", "عمر المتبقي بالأيام", "آخر دفعة", "دفعات من حسابات" };
        string[] Cells(SalaryReportRowDto row) =>
        [
            row.EmployeeName, row.EmployeeCode ?? "—", row.MonthLabelAr, row.StateLabelAr,
            row.AgreedAmountText ?? "غير مجهز / غير محسوم",
            row.CurrentMonthlySalaryText ?? "غير مسجل",
            row.PaidText, row.PaidInPeriodText,
            row.RemainingText ?? "غير محسوم",
            row.UnpaidAgeDays?.ToString(CultureInfo.InvariantCulture) ?? "—",
            row.LastPaymentDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—",
            row.Payments.Count == 0 ? "—"
                : string.Join(" · ", row.Payments.Select(p =>
                    $"{p.PaymentDate:yyyy-MM-dd}: {p.AmountText} من {p.AccountName} ({p.StatusLabelAr})")),
        ];
        var totals = new[]
        {
            "الإجمالي (كامل الفلتر)", "", $"{report.Totals.PreparedCount} شهر مجهز",
            $"غير مجهز {report.Totals.UnpreparedCount} · مرتب غير مسجل {report.Totals.UnknownSalaryCount}",
            report.Totals.ObligationText, "", report.Totals.PaidText,
            report.Totals.PaidInPeriodText, report.Totals.RemainingText, "", "", "",
        };
        var filters = FilterSummary(("موظف محدد", request.EmployeeId),
            ("حساب دفع محدد", request.AccountId), ("الحالة", request.Status),
            ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "month"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportSalariesCsvAsync(
        SalariesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await SalariesExportRowsAsync(request, permissions, ct);
        return R9Csv("المرتبات: استحقاق ومدفوع ومتبقي", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSalariesPdfAsync(
        SalariesReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await SalariesExportRowsAsync(request, permissions, ct);
        return R9Pdf("المرتبات: استحقاق ومدفوع ومتبقي", period, filters, total, headers, rows, totals,
            "الاستحقاق المجهز هو مصروف الشهر في نتيجة التشغيل مرة واحدة؛ المدفوع نقدًا في التدفق النقدي ومش بيتحسب مصروف تاني");
    }

    // ---------- Shifts ----------

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        ShiftsExportRowsAsync(ShiftsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var report = await ShiftsReportAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        var rows = await R14ExportRowsAsync(async page =>
        {
            var pageReport = page == 1 ? report
                : await ShiftsReportAsync(request with { Page = page, PageSize = 100 }, permissions, ct);
            return (pageReport.Items, pageReport.TotalCount);
        }, ct);
        var headers = new[] { "تاريخ العمل", "الدرج", "المخزن", "الكاشير", "الحالة", "الافتتاح الموجود", "صافي حركات الوردية", "المتوقع عند التقفيل", "المعدود / المتروك", "الفرق", "نوع الفرق", "الوردية اللي بعدها وجدت", "فرق التسليم", "سبب التقفيل", "ملحوظة المراجعة" };
        string[] Cells(ShiftReportRowDto row) =>
        [
            row.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.AccountName, row.StoreNameAr,
            IdentityCell(row.CashierName, report.IncludeEmployee, "غير مسجل"),
            row.StatusLabelAr + (row.ForgottenClose ? " · نسي يقفل" : ""),
            row.OpeningFoundText, row.MovementNetText,
            row.ExpectedClosingText ?? "غير محسوم",
            row.CountedLeftText ?? "اتقفلت من غير عدّ",
            row.VarianceText ?? "غير محسوم", row.VarianceLabelAr,
            row.NextOpeningFoundText ?? "—",
            row.HandoverDifferenceText ?? "—",
            row.CloseReason ?? "—", row.ReviewNote ?? "—",
        ];
        var totals = new[]
        {
            "الإجمالي (كامل الفلتر)", $"{report.Totals.ShiftCount} وردية", "", "",
            $"مفتوحة {report.Totals.OpenCount} · من غير عدّ {report.Totals.ClosedWithoutCountCount} · نسي يقفل {report.Totals.ForgottenCloseCount}",
            "", report.Totals.MovementNetText, report.Totals.ExpectedClosingTotalText,
            report.Totals.CountedLeftTotalText, report.Totals.NetVarianceText,
            $"عجز {report.Totals.ShortageTotalText} ({report.Totals.ShortageCount}) · زيادة {report.Totals.SurplusTotalText} ({report.Totals.SurplusCount})",
            "", $"{report.Totals.HandoverBreakCount} كسر تسليم", "", "",
        };
        var filters = FilterSummary(("درج محدد", request.AccountId), ("مخزن محدد", request.StoreId),
            ("موظف محدد", request.EmployeeUserId), ("الحالة", request.Status),
            ("فروق بس", request.DiscrepanciesOnly ? "نعم" : null), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "opened"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})",
            filters, report.TotalCount);
    }

    public async Task<string> ExportShiftsCsvAsync(
        ShiftsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ShiftsExportRowsAsync(request, permissions, ct);
        return R9Csv("ورديات الكاشير وفروق الدرج", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportShiftsPdfAsync(
        ShiftsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await ShiftsExportRowsAsync(request, permissions, ct);
        return R9Pdf("ورديات الكاشير وفروق الدرج", period, filters, total, headers, rows, totals,
            "العدّ والفرق ملاحظة للمالك؛ المراجعة ما بتعملش حركة تعديل على رصيد الدرج");
    }
}
