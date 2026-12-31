using System.Globalization;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R10 customers/statement/aging/collections. Screen, print, CSV,
/// XLSX and PDF consume these same DTO rows; contact, balance/limit and
/// collections sides are masked (null, never zero) without their permission
/// in rows, totals and exports alike.</summary>
public sealed partial class ReportsService
{
    private static bool CanContact(ISet<string> permissions) => permissions.Contains("customers.contact.view");
    private static bool CanBalance(ISet<string> permissions) => permissions.Contains("customers.financial.view");
    private static bool CanCollections(ISet<string> permissions) =>
        permissions.Contains("reports.financial.view") && permissions.Contains("cash.summary.view");

    private static string DirectionLabelAr(string direction) => direction switch
    {
        "dueFrom" => "عليه",
        "dueTo" => "له عند الصيدلية",
        _ => "خالص",
    };

    private static string LimitStateLabelAr(string state) => state switch
    {
        "open" => "بدون حد (مفتوح)",
        "over" => "عدّى الحد",
        "near" => "قرب من الحد (80% أو أكتر)",
        _ => "داخل الحد",
    };

    private static string? Money(decimal value, bool include) => include ? Fmt(value) : null;
    private static string? Money(decimal? value, bool include) =>
        include && value.HasValue ? Fmt(value.Value) : null;

    private void GuardBalanceFilters(ISet<string> permissions, string? direction, string? limitState, string? sortBy)
    {
        if (CanBalance(permissions)) return;
        var balanceSort = sortBy?.ToLowerInvariant() is "balance" or "duefrom" or "dueto" or "utilization" or "oldestage";
        if (!string.IsNullOrWhiteSpace(direction) && direction != "all"
            || !string.IsNullOrWhiteSpace(limitState) && limitState != "all" || balanceSort)
            throw new ApplicationBlockedException(
                "فلتر أو ترتيب الرصيد والحد يحتاج صلاحية البيانات المالية للعملاء.",
                ["REPORT_PERMISSION_REQUIRED"]);
    }

    // ---------- Customers report ----------

    public async Task<CustomersReportResponse> CustomersReportAsync(
        CustomersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardBalanceFilters(permissions, request.Direction, request.LimitState, request.SortBy);
        if (request.SortBy?.ToLowerInvariant() == "periodcollections" && !CanCollections(permissions))
            throw new ApplicationBlockedException(
                "ترتيب التحصيلات يحتاج صلاحية التقارير المالية وملخص النقدية.", ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await CustomerReader.ReadCustomersReportAsync(new CustomersReportQuery(
            from, to, NormalizeSearch(request.Search), request.Status, request.Direction,
            request.LimitState, request.Activity, request.SortBy, request.SortDirection,
            request.Page, request.PageSize, CanContact(permissions)), ct);
        var contact = CanContact(permissions);
        var balance = CanBalance(permissions);
        var collections = CanCollections(permissions);
        var t = result.Totals;
        return new(from, to, pharmacyCalendar.TimeZoneId, to,
            result.Items.Select(row => new CustomerReportRowDto(
                row.Id, row.Code, row.NameAr, row.NameEn, row.IsActive, row.CreditEligible,
                contact ? row.Phone : null, contact ? row.Mobile : null, contact ? row.Address : null,
                row.CreatedAtUtc,
                Money(row.SignedBalance, balance), Money(row.DueFrom, balance), Money(row.DueTo, balance),
                balance ? row.Direction : null, balance ? DirectionLabelAr(row.Direction) : null,
                Money(row.CreditLimit, balance), balance ? row.LimitState : null,
                balance ? LimitStateLabelAr(row.LimitState) : null,
                Money(row.UtilizationPercent, balance),
                balance ? row.OldestBalanceAgeDays : null, balance ? row.OldestBalanceDate : null,
                row.LastPurchaseAtUtc, collections ? row.LastCollectionAtUtc : null,
                collections ? row.LastDepositAtUtc : null, row.LastReturnAtUtc, row.LastActivityAtUtc,
                row.PeriodInvoiceCount, Fmt(row.PeriodSales),
                row.PeriodAverageInvoice.HasValue ? Fmt(row.PeriodAverageInvoice.Value) : null,
                Fmt(row.PeriodReturnsCommercial), row.PeriodUnknownReturnLines, Fmt(row.PeriodDiscounts),
                Money(row.PeriodCollections, collections), Money(row.PeriodDeposits, collections),
                Money(row.PeriodCreditCreated, collections), Money(row.PeriodCreditConsumption, balance),
                row.IsNew, row.IsDormant, row.DaysSinceLastPurchase)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(t.CustomerCount, t.ActiveCount, t.InactiveCount,
                balance ? t.DueFromCount : null, balance ? t.DueToCount : null,
                balance ? t.SettledCount : null,
                Money(t.DueFromTotal, balance), Money(t.DueToTotal, balance), Money(t.NetTotal, balance),
                balance ? t.OverLimitCount : null, balance ? t.NearLimitCount : null,
                balance ? t.OpenLimitCount : null, balance ? t.WithLimitCount : null,
                t.NewCount, t.DormantCount, t.PeriodInvoiceCount, Fmt(t.PeriodSales),
                Fmt(t.PeriodReturnsCommercial), t.PeriodUnknownReturnLines, Fmt(t.PeriodDiscounts),
                Money(t.PeriodCollections, collections), Money(t.PeriodDeposits, collections),
                Money(t.PeriodCreditCreated, collections), Money(t.PeriodCreditConsumption, balance)),
            balance ? result.TopDebtors.Select(x => new CustomerTopEntryDto(x.Id, x.NameAr, x.Code, Fmt(x.Amount))).ToArray() : null,
            result.TopBuyers.Select(x => new CustomerTopEntryDto(x.Id, x.NameAr, x.Code, Fmt(x.Amount))).ToArray(),
            contact, balance, collections, clock.UtcNow);
    }

    // ---------- Statement ----------

    public async Task<CustomerStatementResponse> CustomerStatementAsync(
        CustomerStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        if (request.SortBy?.ToLowerInvariant() is "effect" or "runningbalance" && !CanBalance(permissions))
            throw new ApplicationBlockedException(
                "ترتيب أثر الحركة أو الرصيد الجاري يحتاج صلاحية البيانات المالية للعملاء.",
                ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await CustomerReader.ReadCustomerStatementAsync(new CustomerStatementQuery(
            request.CustomerId, from, to, request.Kind, NormalizeSearch(request.Search),
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var contact = CanContact(permissions);
        var balance = CanBalance(permissions);
        var collections = CanCollections(permissions);
        var employee = CanEmployee(permissions);
        string? RowMoney(CustomerStatementRow row, decimal? value)
        {
            var isCollection = row.Kind is "collection" or "deposit" or "collectionWithCredit" or "reversal";
            return Money(value, balance && (!isCollection || collections));
        }
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.CustomerId, result.CustomerCode, result.CustomerNameAr, result.IsActive,
            contact ? result.Phone : null, contact ? result.Mobile : null,
            Money(result.CreditLimit, balance), balance ? LimitStateLabelAr(result.LimitState) : null,
            Money(result.OpeningBalance, balance), Money(result.PeriodEffect, balance),
            Money(result.ClosingBalance, balance),
            balance ? DirectionLabelAr(result.ClosingBalance > 0m ? "dueFrom" : result.ClosingBalance < 0m ? "dueTo" : "settled") : null,
            Money(result.PeriodDebit, balance), Money(result.PeriodCredit, balance),
            result.PeriodEventCount,
            result.Items.Select(row => new CustomerStatementRowDto(
                row.Id, row.Kind, row.LabelAr, row.OccurredAtUtc, row.BusinessDate, row.IsUndated,
                row.DocumentId, row.DocumentNumber, RowMoney(row, row.DocumentTotal),
                RowMoney(row, row.Effect), Money(row.RunningBalance, balance),
                balance ? DirectionLabelAr(row.RunningBalance > 0m ? "dueFrom" : row.RunningBalance < 0m ? "dueTo" : "settled") : null,
                collections || row.Kind is "sale" or "return" or "returnCredit" ? row.Method : null,
                row.Method is null ? null : PaymentMethodLabelAr(row.Method),
                collections ? row.AccountName : null,
                employee ? row.EmployeeUserId : null, employee ? row.EmployeeName : null,
                balance ? row.DetailAr : null)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            contact, balance, collections, employee, clock.UtcNow);
    }

    // ---------- Aging ----------

    public async Task<CustomerAgingResponse> CustomerAgingAsync(
        CustomerAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardBalanceFilters(permissions, request.Direction, null, request.SortBy);
        var asOf = request.AsOf ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var result = await CustomerReader.ReadCustomerAgingAsync(new CustomerAgingQuery(
            asOf, NormalizeSearch(request.Search), request.Status, request.Direction,
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var balance = CanBalance(permissions);
        return new(asOf, pharmacyCalendar.TimeZoneId,
            result.Buckets.Select(bucket => new CustomerAgingBucketDto(
                bucket.Key, bucket.LabelAr, Money(bucket.DueFromAmount, balance),
                balance ? bucket.DueFromCustomerCount : null,
                Money(bucket.DueToAmount, balance),
                balance ? bucket.DueToCustomerCount : null)).ToArray(),
            Money(result.DueFromTotal, balance), balance ? result.DueFromCustomerCount : null,
            Money(result.DueToTotal, balance), balance ? result.DueToCustomerCount : null,
            Money(result.NetTotal, balance),
            result.Items.Select(row => new CustomerAgingRowDto(
                row.Id, row.Code, row.NameAr, row.IsActive,
                balance ? row.Direction : null, balance ? DirectionLabelAr(row.Direction) : null,
                Money(row.SignedBalance, balance), Money(row.DueFrom, balance), Money(row.DueTo, balance),
                row.DueFromBuckets.Select(x => Money(x, balance)).ToArray(),
                row.DueToBuckets.Select(x => Money(x, balance)).ToArray(),
                balance ? row.OldestBalanceAgeDays : null, balance ? row.OldestBalanceDate : null)).ToArray(),
            result.Page, result.PageSize, result.TotalCount, balance, clock.UtcNow);
    }

    // ---------- Collections / deposits ----------

    public async Task<CustomerCollectionsResponse> CustomerCollectionsAsync(
        CustomerCollectionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        if ((request.AccountId.HasValue || request.Method is not null) && !CanCollections(permissions))
            throw new ApplicationBlockedException(
                "فلتر الحساب أو الطريقة يحتاج صلاحية التقارير المالية وملخص النقدية.",
                ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await CustomerReader.ReadCustomerCollectionsAsync(new CustomerCollectionsQuery(
            from, to, request.CustomerId, request.EmployeeUserId, request.AccountId,
            request.Method, request.Kind, NormalizeSearch(request.Search), request.IncludeUndated,
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var collections = CanCollections(permissions);
        var employee = CanEmployee(permissions);
        var t = result.Totals;
        CustomerCollectionsGroupDto[] Groups(IReadOnlyList<CustomerCollectionsGroup> groups) =>
            groups.Select(g => new CustomerCollectionsGroupDto(g.Key, g.LabelAr, g.Count,
                Money(g.GrossAmount, collections), Money(g.ReversalAmount, collections),
                Money(g.NetAmount, collections))).ToArray();
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row => new CustomerCollectionRowDto(
                row.MovementId, row.Kind, row.LabelAr, row.OccurredAtUtc, row.BusinessDate, row.IsUndated,
                row.CustomerId, row.CustomerNameAr, row.CustomerCode,
                Money(row.Amount, collections), Money(row.AllocatedAmount, collections),
                Money(row.CreditCreatedAmount, collections),
                row.Method, PaymentMethodLabelAr(row.Method), row.AccountId,
                collections ? row.AccountName : "محجوب بالصلاحية",
                employee ? row.EmployeeUserId : null, employee ? row.EmployeeName : null,
                collections ? row.OperatorReference : null)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(t.CollectionCount, t.DepositCount, t.ReversalCount,
                Money(t.GrossCollections, collections), Money(t.Reversals, collections),
                Money(t.NetCollections, collections), Money(t.Deposits, collections),
                Money(t.CreditCreated, collections), t.UndatedCount, Money(t.UndatedAmount, collections)),
            Groups(result.ByMethod), Groups(result.ByAccount),
            employee ? Groups(result.ByEmployee) : [],
            collections, employee, clock.UtcNow);
    }

    // ---------- Exports: same rows, full filtered result, cap rejected ----------

    private static string Cell(string? value) => value ?? "محجوب بالصلاحية";
    private static string DateCell(DateTimeOffset? value) =>
        value?.ToString("O", CultureInfo.InvariantCulture) ?? "";

    public async Task<string> ExportCustomersReportCsvAsync(CustomersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await CustomersExportRowsAsync(request, permissions, ct);
        return R9Csv("العملاء وأرصدتهم", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportCustomersReportPdfAsync(CustomersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await CustomersExportRowsAsync(request, permissions, ct);
        return R9Pdf("العملاء وأرصدتهم", period, filters, total, headers, rows, totals,
            $"عليه {totals[6]} ج.م · له {totals[7]} ج.م · الصافي {totals[8]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        CustomersExportRowsAsync(CustomersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        CustomersReportResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await CustomersReportAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<CustomerReportRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "كود العميل", "العميل", "الحالة", "الهاتف", "الموبايل", "العنوان",
            "عليه (رصيد موجب)", "له عند الصيدلية", "الصافي بإشارة", "اتجاه الرصيد",
            "الحد الأقصى", "حالة الحد", "نسبة استخدام الحد %", "عمر أقدم رصيد بالأيام",
            "آخر شراء", "آخر تحصيل", "آخر توريد", "آخر مرتجع",
            "فواتير الفترة", "مبيعات الفترة شامل الخدمات", "متوسط الفاتورة",
            "مرتجعات تجارية في الفترة", "سطور مرتجع غير محسومة", "خصومات الفترة",
            "تحصيلات الفترة", "توريدات الفترة", "رصيد دائن اتكوّن من التحصيل",
            "دفع من رصيد العميل في الفترة", "جديد في الفترة", "خامل (اشترى قبل الفترة ومشتراش فيها)",
        };
        string[] Cells(CustomerReportRowDto row) =>
        [
            row.Code, row.NameAr, row.IsActive ? "نشط" : "غير نشط",
            Cell(row.Phone), Cell(row.Mobile), Cell(row.Address),
            Cell(row.DueFromText), Cell(row.DueToText), Cell(row.SignedBalanceText),
            Cell(row.DirectionLabelAr), Cell(row.CreditLimitText), Cell(row.LimitStateLabelAr),
            Cell(row.UtilizationPercentText),
            row.OldestBalanceAgeDays?.ToString(CultureInfo.InvariantCulture) ?? Cell(null),
            DateCell(row.LastPurchaseAtUtc), DateCell(row.LastCollectionAtUtc),
            DateCell(row.LastDepositAtUtc), DateCell(row.LastReturnAtUtc),
            row.PeriodInvoiceCount.ToString(CultureInfo.InvariantCulture), row.PeriodSalesText,
            row.PeriodAverageInvoiceText ?? "", row.PeriodReturnsCommercialText,
            row.PeriodUnknownReturnLines.ToString(CultureInfo.InvariantCulture), row.PeriodDiscountsText,
            Cell(row.PeriodCollectionsText), Cell(row.PeriodDepositsText),
            Cell(row.PeriodCreditCreatedText), Cell(row.PeriodCreditConsumptionText),
            row.IsNew ? "نعم" : "لا", row.IsDormant ? "نعم" : "لا",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", $"{t.CustomerCount} عميل", "", "", "", "",
            Cell(t.DueFromTotalText), Cell(t.DueToTotalText), Cell(t.NetTotalText), "", "", "", "", "",
            "", "", "", "", t.PeriodInvoiceCount.ToString(CultureInfo.InvariantCulture),
            t.PeriodSalesText, "", t.PeriodReturnsCommercialText,
            t.PeriodUnknownReturnLines.ToString(CultureInfo.InvariantCulture), t.PeriodDiscountsText,
            Cell(t.PeriodCollectionsText), Cell(t.PeriodDepositsText), Cell(t.PeriodCreditCreatedText),
            Cell(t.PeriodCreditConsumptionText), t.NewCount.ToString(CultureInfo.InvariantCulture),
            t.DormantCount.ToString(CultureInfo.InvariantCulture),
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} · الرصيد كما في نهاية {first.BalanceAsOf:yyyy-MM-dd}",
            FilterSummary(("الحالة", request.Status), ("اتجاه الرصيد", request.Direction),
                ("حالة الحد", request.LimitState), ("النشاط", request.Activity),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "lastActivity"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportCustomerStatementCsvAsync(CustomerStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await StatementExportRowsAsync(request, permissions, ct);
        return R9Csv("كشف حساب عميل", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportCustomerStatementPdfAsync(CustomerStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await StatementExportRowsAsync(request, permissions, ct);
        return R9Pdf("كشف حساب عميل", period, filters, total, headers, rows, totals,
            $"أثر حركات الفترة {totals[5]} · رصيد آخر الفترة {totals[6]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        StatementExportRowsAsync(CustomerStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        CustomerStatementResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await CustomerStatementAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<CustomerStatementRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "وقت الحركة UTC", "يوم العمل", "نوع الحركة", "رقم المستند", "قيمة المستند",
            "أثر الحركة على الرصيد", "الرصيد الجاري بإشارة", "اتجاه الرصيد",
            "الطريقة", "الحساب", "الموظف", "التفاصيل",
        };
        string[] Cells(CustomerStatementRowDto row) =>
        [
            row.OccurredAtUtc.ToString("O", CultureInfo.InvariantCulture),
            row.IsUndated ? "بدون تاريخ عمل مثبت" : row.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
            row.LabelAr, row.DocumentNumber?.ToString(CultureInfo.InvariantCulture) ?? "",
            Cell(row.DocumentTotalText), Cell(row.EffectText), Cell(row.RunningBalanceText),
            Cell(row.RunningDirectionLabelAr), row.MethodLabelAr ?? "",
            Cell(row.AccountName), Cell(row.EmployeeName), Cell(row.DetailAr),
        ];
        var totals = new[]
        {
            "أول الفترة / آخر الفترة", "", $"{first!.CustomerNameAr} ({first.CustomerCode})", "", "",
            Cell(first.PeriodEffectText), Cell(first.ClosingBalanceText),
            Cell(first.ClosingDirectionLabelAr), "", "", "",
            $"رصيد أول الفترة {Cell(first.OpeningBalanceText)} · حركات الفترة {first.PeriodEventCount}",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("العميل", first.CustomerNameAr), ("نوع الحركة", request.Kind),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "occurred"} {request.SortDirection ?? "desc"} · الرصيد الجاري محسوب زمنيًا تصاعديًا")),
            total);
    }

    public async Task<string> ExportCustomerAgingCsvAsync(CustomerAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await AgingExportRowsAsync(request, permissions, ct);
        return R9Csv("أعمار أرصدة العملاء", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportCustomerAgingPdfAsync(CustomerAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await AgingExportRowsAsync(request, permissions, ct);
        return R9Pdf("أعمار أرصدة العملاء", period, filters, total, headers, rows, totals,
            $"عليه {totals[3]} ج.م · له {totals[4]} ج.م · الصافي {totals[5]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        AgingExportRowsAsync(CustomerAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        CustomerAgingResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await CustomerAgingAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<CustomerAgingRowDto>)result.Items, result.TotalCount);
        }, ct);
        var bucketLabels = first!.Buckets.Select(x => x.LabelAr).ToArray();
        var headers = new[] { "كود العميل", "العميل", "اتجاه الرصيد", "عليه", "له عند الصيدلية", "الصافي بإشارة", "عمر أقدم رصيد بالأيام" }
            .Concat(bucketLabels.Select(x => $"عليه {x}"))
            .Concat(bucketLabels.Select(x => $"له {x}")).ToArray();
        string[] Cells(CustomerAgingRowDto row) => new[]
            {
                row.Code, row.NameAr, Cell(row.DirectionLabelAr), Cell(row.DueFromText),
                Cell(row.DueToText), Cell(row.SignedBalanceText),
                row.OldestBalanceAgeDays?.ToString(CultureInfo.InvariantCulture) ?? Cell(null),
            }.Concat(row.DueFromBucketsText.Select(Cell))
             .Concat(row.DueToBucketsText.Select(Cell)).ToArray();
        var totals = new[]
            {
                "إجمالي النتائج المطابقة", "", "", Cell(first.DueFromTotalText), Cell(first.DueToTotalText),
                Cell(first.NetTotalText), "",
            }.Concat(first.Buckets.Select(x => Cell(x.DueFromAmountText)))
             .Concat(first.Buckets.Select(x => Cell(x.DueToAmountText))).ToArray();
        return (headers, rows.Select(Cells).ToList(), totals,
            $"كما في {first.AsOf:yyyy-MM-dd} · العمر من تاريخ ترحيل الرصيد، مش تاريخ استحقاق",
            FilterSummary(("الحالة", request.Status), ("اتجاه الرصيد", request.Direction),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "oldestAge"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportCustomerCollectionsCsvAsync(CustomerCollectionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await CollectionsExportRowsAsync(request, permissions, ct);
        return R9Csv("تحصيلات وتوريدات العملاء", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportCustomerCollectionsPdfAsync(CustomerCollectionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await CollectionsExportRowsAsync(request, permissions, ct);
        return R9Pdf("تحصيلات وتوريدات العملاء", period, filters, total, headers, rows, totals,
            $"صافي التحصيلات بعد العكس {totals[5]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        CollectionsExportRowsAsync(CustomerCollectionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        CustomerCollectionsResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await CustomerCollectionsAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<CustomerCollectionRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "وقت الحركة UTC", "يوم العمل", "نوع الحركة", "العميل", "كود العميل", "القيمة بإشارة",
            "الموزع على آجل", "زيادة أصبحت له", "الطريقة", "الحساب", "الموظف", "مرجع المشغل",
        };
        string[] Cells(CustomerCollectionRowDto row) =>
        [
            row.OccurredAtUtc.ToString("O", CultureInfo.InvariantCulture),
            row.IsUndated ? "بدون تاريخ عمل مثبت" : row.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
            row.LabelAr, row.CustomerNameAr, row.CustomerCode, Cell(row.AmountText),
            Cell(row.AllocatedAmountText), Cell(row.CreditCreatedAmountText),
            row.MethodLabelAr, row.AccountName, Cell(row.EmployeeName), Cell(row.OperatorReference),
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", "", $"{t.CollectionCount} تحصيل · {t.DepositCount} توريد · {t.ReversalCount} عكس",
            "", "", Cell(t.NetCollectionsText), "", Cell(t.CreditCreatedText), "", "", "",
            $"إجمالي قبل العكس {Cell(t.GrossCollectionsText)} · عكس {Cell(t.ReversalsText)} · توريدات {Cell(t.DepositsText)} · بدون تاريخ عمل {t.UndatedCount} بقيمة {Cell(t.UndatedAmountText)}",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("العميل", request.CustomerId), ("الموظف", request.EmployeeUserId),
                ("الحساب", request.AccountId), ("الطريقة", request.Method), ("النوع", request.Kind),
                ("شامل بدون تاريخ عمل", request.IncludeUndated ? "نعم" : null),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "occurred"} {request.SortDirection ?? "desc"}")),
            total);
    }
}
