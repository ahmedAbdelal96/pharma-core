using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R9 sales/returns/discounts/payment-mix/held reports. Screen, print,
/// CSV, XLSX and PDF all consume these same DTO rows; exports page through the
/// full filtered result under one snapshot and reject above 10,000 records.</summary>
public sealed partial class ReportsService
{
    internal static string PaymentMethodLabelAr(string? method) => method switch
    {
        "CashDrawer" or "Cash" => "درج النقدية",
        "Safe" => "الخزنة",
        "InstaPay" or "Instapay" => "إنستاباي",
        "VodafoneCash" => "فودافون كاش",
        "Wallet" => "محفظة إلكترونية",
        "Visa" or "Card" or "BankCard" => "بطاقة",
        "Credit" => "آجل على العميل",
        "CustomerCredit" => "من رصيد العميل الدائن",
        null or "" => "غير مسجلة",
        _ => method,
    };

    private static string SettlementLabelAr(string kind) => kind switch
    {
        "settled" => "مسددة",
        "credit" => "آجل",
        "mixed" => "مختلطة (جزء مسدد وجزء آجل)",
        _ => "تسوية غير مسجلة",
    };

    private static string DispositionLabelAr(string disposition) => disposition switch
    {
        "Available" => "رجع للمخزون القابل للبيع",
        "Quarantine" => "حجر / مراجعة",
        "Rejected" => "مرفوض من المخزون",
        _ => disposition,
    };

    private (DateOnly From, DateOnly To) R9Period(DateOnly? from, DateOnly? to)
    {
        var end = to ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366)
            throw InvalidField("period", "الفترة لازم تكون صحيحة وبحد أقصى سنة.");
        return (start, end);
    }

    // R17 measured: full exports paging at the UI cap (100) recomputed report
    // totals per page (4,667-row sales export ≈8s on synthetic volume).
    // Internal export reads may page at 1,000; the public API cap stays 100.
    private static readonly AsyncLocal<bool> ExportPaging = new();

    private static void R9PageSize(int pageSize)
    {
        var max = ExportPaging.Value ? 1000 : 100;
        if (pageSize < 1 || pageSize > max)
            throw InvalidField("pageSize", "عدد الصفوف في الصفحة من 1 إلى 100.");
    }

    private static bool CanCustomer(ISet<string> permissions) => permissions.Contains("customers.view");
    private static bool CanEmployee(ISet<string> permissions) =>
        permissions.Contains("employees.list.view") || permissions.Contains("reports.employee.view");
    private static bool CanPayments(ISet<string> permissions) =>
        permissions.Contains("reports.financial.view") && permissions.Contains("cash.summary.view");

    private static void GuardIdentityFilters(ISet<string> permissions, Guid? customerId, Guid? employeeId)
    {
        if (customerId.HasValue && !CanCustomer(permissions))
            throw new ApplicationBlockedException("فلتر العميل يحتاج صلاحية عرض العملاء.", ["REPORT_PERMISSION_REQUIRED"]);
        if (employeeId.HasValue && !CanEmployee(permissions))
            throw new ApplicationBlockedException("فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
    }

    // ---------- Sales detail ----------

    public async Task<SalesDetailResponse> SalesDetailAsync(SalesDetailRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        if ((request.PaymentMethod is not null || request.AccountId.HasValue) && !CanPayments(permissions))
            throw new ApplicationBlockedException("فلتر طريقة الدفع أو الحساب يحتاج صلاحية التقارير المالية وملخص النقدية.", ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await salesReportingReader.ReadSalesDetailAsync(new(from, to, request.StoreId,
            request.CustomerId, request.EmployeeUserId, request.Settlement, request.PaymentMethod,
            request.AccountId, NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize, CanCustomer(permissions), CanEmployee(permissions),
            CanPayments(permissions)), ct);
        return MapSalesDetail(from, to, result, permissions);
    }

    private SalesDetailResponse MapSalesDetail(DateOnly from, DateOnly to, SalesDetailReadResult result, ISet<string> permissions)
    {
        var dayNames = new[] { "", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت", "الأحد" };
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(pharmacyCalendar.TimeZoneId);
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row =>
            {
                var local = pharmacyCalendar.GetBusinessDate(row.PostedAtUtc);
                var hour = TimeZoneInfo.ConvertTime(row.PostedAtUtc, timeZone).Hour;
                return new SalesDetailRowDto(row.Id, row.DocumentNumber, row.PostedAtUtc, local, hour,
                    (int)local.DayOfWeek == 0 ? 7 : (int)local.DayOfWeek,
                    row.StoreId, row.StoreNameAr, row.CustomerId, row.CustomerNameAr,
                    row.EmployeeUserId, row.EmployeeName, row.LineCount,
                    Fmt(row.GrossProductValue), Fmt(row.LineDiscount), Fmt(row.InvoiceDiscount),
                    Fmt(row.DiscountTotal), Fmt(row.ProductNetValue), Fmt(row.ServiceIncome),
                    Fmt(row.InvoiceTotal), row.SettlementKind, SettlementLabelAr(row.SettlementKind),
                    Fmt(row.SettledNowAmount), Fmt(row.CreditAmount), Fmt(row.ReturnsAgainstInvoice),
                    row.ReturnDocumentCount, Fmt(row.NetAfterReturnsAgainstInvoice),
                    row.Payments?.Select(p => new SalesDetailPaymentDto(p.Method, PaymentMethodLabelAr(p.Method),
                        p.AccountId, p.AccountName, Fmt(p.Amount), Fmt(p.CustomerFee), Fmt(p.PharmacyFee))).ToArray());
            }).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(result.Totals.InvoiceCount, result.Totals.LineCount, Fmt(result.Totals.GrossProductValue),
                Fmt(result.Totals.LineDiscount), Fmt(result.Totals.InvoiceDiscount), Fmt(result.Totals.DiscountTotal),
                Fmt(result.Totals.ProductNetValue), Fmt(result.Totals.ServiceIncome),
                Fmt(result.Totals.GrossInvoiceValue), Fmt(result.Totals.SettledNowAmount),
                Fmt(result.Totals.CreditAmount), result.Totals.CashInvoiceCount, result.Totals.CreditInvoiceCount,
                result.Totals.MixedInvoiceCount, result.Totals.UnknownSettlementCount,
                Fmt(result.Totals.ReturnsAgainstFilteredInvoices), result.Totals.ReturnsAgainstFilteredInvoiceCount,
                result.Totals.PeriodCommercialReturns.HasValue ? Fmt(result.Totals.PeriodCommercialReturns.Value) : null,
                result.Totals.PeriodReturnDocumentCount, result.Totals.PeriodUnresolvedReturnCount,
                result.Totals.NetSalesPeriodBasis.HasValue ? Fmt(result.Totals.NetSalesPeriodBasis.Value) : null,
                result.Totals.NetSalesUnavailableReasonAr),
            result.ByHour.Select(b => new SalesDetailBucketDto(b.Key,
                $"{b.Key.ToString("00", CultureInfo.InvariantCulture)}:00", b.InvoiceCount, Fmt(b.InvoiceTotal))).ToArray(),
            result.ByDayOfWeek.Select(b => new SalesDetailBucketDto(b.Key,
                b.Key is >= 1 and <= 7 ? dayNames[b.Key] : b.Key.ToString(CultureInfo.InvariantCulture),
                b.InvoiceCount, Fmt(b.InvoiceTotal))).ToArray(),
            CanCustomer(permissions), CanEmployee(permissions), CanPayments(permissions), clock.UtcNow);
    }

    // ---------- Returns ----------

    public async Task<SalesReturnsResponse> SalesReturnsAsync(SalesReturnsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        if ((!string.IsNullOrWhiteSpace(request.RefundMethod)
                || string.Equals(request.SortBy, "refund", StringComparison.OrdinalIgnoreCase))
            && !permissions.Contains("reports.financial.view"))
            throw new ApplicationBlockedException("فلتر أو ترتيب طريقة رد المبلغ يحتاج صلاحية التقارير المالية.", ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await salesReportingReader.ReadSalesReturnsAsync(new(from, to, request.StoreId,
            request.CustomerId, request.EmployeeUserId, request.ProductId, request.Disposition,
            request.RefundMethod, request.HasInvoice, NormalizeSearch(request.Search),
            request.SortBy, request.SortDirection, request.Page, request.PageSize,
            CanCustomer(permissions), CanEmployee(permissions),
            permissions.Contains("reports.financial.view"), permissions.Contains("reports.cost.view")), ct);
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row => new SalesReturnRowDto(row.Id, row.DocumentNumber, row.CreatedAtUtc,
                pharmacyCalendar.GetBusinessDate(row.CreatedAtUtc), row.OriginalSaleId, row.OriginalInvoiceNumber,
                row.StoreId, row.StoreNameAr, row.CustomerId, row.CustomerNameAr, row.EmployeeUserId,
                row.EmployeeName, row.Reason, row.RefundMethod,
                row.RefundMethod is null ? null : PaymentMethodLabelAr(row.RefundMethod),
                row.RefundSettlementKind,
                row.RefundAmount.HasValue ? Fmt(row.RefundAmount.Value) : null,
                row.CustomerCreditAmount.HasValue ? Fmt(row.CustomerCreditAmount.Value) : null,
                row.CashRefundAmount.HasValue ? Fmt(row.CashRefundAmount.Value) : null,
                row.CommercialValue.HasValue ? Fmt(row.CommercialValue.Value) : null,
                row.UnknownCommercialLineCount,
                row.CostReversal.HasValue ? Fmt(row.CostReversal.Value) : null, row.UnknownCostLineCount,
                row.Lines.Select(line => new SalesReturnLineDto(line.Id, line.OriginalSaleLineId, line.ProductId,
                    line.ProductNameAr, line.UnitId, line.UnitNameAr, line.QuantityText, line.Disposition,
                    DispositionLabelAr(line.Disposition),
                    line.CommercialValue.HasValue ? Fmt(line.CommercialValue.Value) : null,
                    line.RefundAmount.HasValue ? Fmt(line.RefundAmount.Value) : null, line.NoRefund,
                    line.CostReversal.HasValue ? Fmt(line.CostReversal.Value) : null,
                    line.CostReversalStatus)).ToArray())).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(result.Totals.ReturnCount, result.Totals.LineCount, result.Totals.WithInvoiceCount,
                result.Totals.WithoutInvoiceCount, Fmt(result.Totals.CommercialValue ?? 0m),
                result.Totals.UnknownCommercialLineCount,
                result.Totals.RefundAmount.HasValue ? Fmt(result.Totals.RefundAmount.Value) : null,
                result.Totals.CashRefundAmount.HasValue ? Fmt(result.Totals.CashRefundAmount.Value) : null,
                result.Totals.CustomerCreditAmount.HasValue ? Fmt(result.Totals.CustomerCreditAmount.Value) : null,
                result.Totals.NoRefundCount,
                result.Totals.CostReversal.HasValue ? Fmt(result.Totals.CostReversal.Value) : null,
                result.Totals.UnknownCostLineCount, result.Totals.AvailableLineCount,
                result.Totals.QuarantineLineCount, result.Totals.RejectedLineCount),
            CanCustomer(permissions), CanEmployee(permissions),
            permissions.Contains("reports.financial.view"), permissions.Contains("reports.cost.view"),
            clock.UtcNow);
    }

    // ---------- Discounts ----------

    public async Task<SalesDiscountsResponse> SalesDiscountsAsync(SalesDiscountsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        if (string.Equals(request.GroupBy, "customer", StringComparison.OrdinalIgnoreCase) && !CanCustomer(permissions))
            throw new ApplicationBlockedException("التجميع بالعميل يحتاج صلاحية عرض العملاء.", ["REPORT_PERMISSION_REQUIRED"]);
        if (string.Equals(request.GroupBy, "actor", StringComparison.OrdinalIgnoreCase) && !CanEmployee(permissions))
            throw new ApplicationBlockedException("التجميع بالمستخدم يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await salesReportingReader.ReadSalesDiscountsAsync(DiscountQuery(request, from, to, permissions), ct);
        return new(from, to, pharmacyCalendar.TimeZoneId, result.GroupBy,
            result.Items.Select(row => new SalesDiscountGroupDto(row.Key, row.Label, row.InvoiceCount,
                row.SaleLineCount, Fmt(row.GrossProductValue), Fmt(row.LineDiscount), Fmt(row.InvoiceDiscount),
                Fmt(row.DiscountTotal), row.PriceOverrideCount, Fmt(row.PriceOverrideDelta),
                row.MaxInvoiceDiscountPercent.HasValue ? Fmt(row.MaxInvoiceDiscountPercent.Value) : null,
                row.CurrentLimitPercent.HasValue ? Fmt(row.CurrentLimitPercent.Value) : null,
                row.CurrentLimitAmount.HasValue ? Fmt(row.CurrentLimitAmount.Value) : null,
                row.InvoicesOverCurrentLimit)).ToArray(),
            result.Page, result.PageSize, result.TotalGroupCount,
            new(result.Totals.InvoiceCount, result.Totals.SaleLineCount, Fmt(result.Totals.GrossProductValue),
                Fmt(result.Totals.LineDiscount), Fmt(result.Totals.InvoiceDiscount), Fmt(result.Totals.DiscountTotal),
                result.Totals.PriceOverrideCount, Fmt(result.Totals.PriceOverrideDelta)),
            clock.UtcNow);
    }

    private SalesDiscountReadQuery DiscountQuery(SalesDiscountsRequest request, DateOnly from, DateOnly to, ISet<string> permissions) =>
        new(from, to, request.StoreId, request.CustomerId, request.EmployeeUserId,
            request.GroupBy ?? "actor", NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize, CanCustomer(permissions), CanEmployee(permissions));

    public async Task<SalesDiscountLinesResponse> SalesDiscountLinesAsync(SalesDiscountsRequest request, string? groupKey, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        var (from, to) = R9Period(request.From, request.To);
        var result = await salesReportingReader.ReadSalesDiscountLinesAsync(
            DiscountQuery(request, from, to, permissions), groupKey, ct);
        return new(from, to, (request.GroupBy ?? "actor").Trim().ToLowerInvariant(), groupKey,
            result.Items.Select(row => new SalesDiscountLineDto(row.SaleId, row.InvoiceNumber, row.PostedAtUtc,
                row.ProductId, row.ProductNameAr, row.UnitNameAr, row.QuantityText, row.CustomerId,
                row.CustomerNameAr, row.EmployeeUserId, row.EmployeeName, Fmt(row.GrossAmount),
                Fmt(row.LineDiscount), Fmt(row.InvoiceDiscountAllocated), Fmt(row.DiscountTotal),
                row.IsPriceOverride, Fmt(row.PriceOverrideDelta), row.DiscountReason,
                row.PriceOverrideReason)).ToArray(),
            result.Page, result.PageSize, result.TotalCount, Fmt(result.DiscountTotal),
            Fmt(result.PriceOverrideDelta), clock.UtcNow);
    }

    // ---------- Payment mix ----------

    public async Task<PaymentMixResponse> PaymentMixAsync(PaymentMixRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        var (from, to) = R9Period(request.From, request.To);
        var result = await salesReportingReader.ReadPaymentMixAsync(new(from, to, request.StoreId,
            request.AccountId, request.Method, request.EmployeeUserId, request.CustomerId,
            NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize), ct);
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row => new PaymentMixRowDto(row.Method, PaymentMethodLabelAr(row.Method),
                row.AccountId, row.AccountName, row.AllocationCount, row.InvoiceCount,
                Fmt(row.GrossAllocation), Fmt(row.CustomerFee), Fmt(row.PharmacyFee), Fmt(row.NetSettled),
                Fmt(row.RefundsByMethod), Fmt(row.NetAfterRefunds))).ToArray(),
            result.Page, result.PageSize, result.TotalGroupCount,
            new(result.Totals.AllocationCount, result.Totals.InvoiceCount, Fmt(result.Totals.GrossAllocation),
                Fmt(result.Totals.CustomerFee), Fmt(result.Totals.PharmacyFee), Fmt(result.Totals.NetSettled),
                Fmt(result.Totals.RefundsByMethod), Fmt(result.Totals.NetAfterRefunds),
                Fmt(result.Totals.FilteredInvoiceTotal), Fmt(result.Totals.AllocationMinusInvoiceTotal)),
            clock.UtcNow);
    }

    // ---------- Held sales ----------

    public async Task<HeldSalesResponse> HeldSalesAsync(HeldSalesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardIdentityFilters(permissions, request.CustomerId, request.EmployeeUserId);
        var result = await salesReportingReader.ReadHeldSalesAsync(new(request.From, request.To,
            request.StoreId, request.CustomerId, request.EmployeeUserId, request.Status,
            NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize, CanCustomer(permissions), CanEmployee(permissions)), ct);
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        int Age(DateTimeOffset at) => Math.Max(0, today.DayNumber - pharmacyCalendar.GetBusinessDate(at).DayNumber);
        return new(request.From, request.To, pharmacyCalendar.TimeZoneId,
            (request.Status ?? "held").Trim().ToLowerInvariant(),
            result.Items.Select(row => new HeldSaleRowDto(row.Id, row.CreatedAtUtc, row.UpdatedAtUtc,
                row.Status, row.Status switch
                {
                    "Held" => "معلقة", "Completed" => "اكتملت بيعًا", "Cancelled" => "اتلغت", _ => row.Status,
                },
                Age(row.CreatedAtUtc), row.StoreId, row.StoreNameAr, row.CustomerId, row.CustomerNameAr,
                row.EmployeeUserId, row.EmployeeName, row.LineCount,
                row.EstimatedTotal.HasValue ? Fmt(row.EstimatedTotal.Value) : null,
                row.PaymentMethod, PaymentMethodLabelAr(row.PaymentMethod), row.Notes,
                row.CompletedSaleDocumentId, row.CompletedInvoiceNumber, row.CompletedAtUtc,
                row.CancelledAtUtc)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(result.Totals.HeldCount, Fmt(result.Totals.HeldKnownValue), result.Totals.HeldUnknownValueCount,
                result.Totals.OldestHeldAtUtc,
                result.Totals.OldestHeldAtUtc.HasValue ? Age(result.Totals.OldestHeldAtUtc.Value) : null,
                result.Totals.CreatedInPeriodCount, result.Totals.CompletedFromPeriodCount,
                result.Totals.CancelledFromPeriodCount, result.Totals.StillHeldFromPeriodCount,
                result.Totals.ConversionPercent.HasValue ? Fmt(result.Totals.ConversionPercent.Value) : null),
            CanCustomer(permissions), CanEmployee(permissions), clock.UtcNow);
    }

    // ---------- Exports: same rows, full filtered result, cap rejected ----------

    private async Task<(IReadOnlyList<T> Rows, int TotalCount)> ReadAllR9Async<T>(
        Func<int, Task<(IReadOnlyList<T> Items, int TotalCount)>> readPage, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var previousExportPaging = ExportPaging.Value;
        ExportPaging.Value = true;
        try
        {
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
        return (rows, total);
        }
        finally { ExportPaging.Value = previousExportPaging; }
    }

    private string R9Csv(string title, string period, string filters, int totalCount,
        string[] headers, IEnumerable<string[]> rows, string[] totalsRow)
    {
        var generated = clock.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        var metaHeaders = new[] { "التقرير", "الفترة", "الفلاتر", "وقت الإخراج UTC", "عدد السجلات" };
        string Line(string[] cells) => string.Join(',', cells
            .Concat([title, period, filters, generated, totalCount.ToString(CultureInfo.InvariantCulture)])
            .Select(CsvText));
        return Csv(string.Join(',', headers.Concat(metaHeaders).Select(CsvText)),
            rows.Select(Line).Append(Line(totalsRow)));
    }

    private byte[] R9Pdf(string title, string period, string filters, int totalCount,
        string[] headers, IReadOnlyList<string[]> rows, string[] totalsRow, string totalsSummary) =>
        ExpiryReportPdfBuilder.Build(title,
            $"الفترة: {period} · الفلاتر: {filters} · وقت الإخراج: {clock.UtcNow:yyyy-MM-dd HH:mm} UTC",
            $"عدد السجلات: {totalCount} · {totalsSummary}",
            headers, rows.Append(totalsRow).ToArray(), clock.UtcNow, totalCount);

    private static string FilterSummary(params (string Label, object? Value)[] filters)
    {
        var applied = filters.Where(f => f.Value is not null && f.Value.ToString()!.Length > 0)
            .Select(f => $"{f.Label}: {f.Value}").ToArray();
        return applied.Length == 0 ? "بدون فلاتر إضافية" : string.Join(" · ", applied);
    }

    private static string IdentityCell(string? value, bool includeIdentity, string emptyLabel) =>
        value ?? (includeIdentity ? emptyLabel : "محجوب بالصلاحية");

    public async Task<string> ExportSalesDetailCsvAsync(SalesDetailRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SalesDetailExportRowsAsync(request, permissions, ct);
        return R9Csv("تفاصيل المبيعات", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSalesDetailPdfAsync(SalesDetailRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SalesDetailExportRowsAsync(request, permissions, ct);
        return R9Pdf("تفاصيل المبيعات", period, filters, total, headers, rows, totals,
            $"إجمالي فواتير البيع المرحلة شامل الخدمات: {totals[15]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SalesDetailExportRowsAsync(SalesDetailRequest request, ISet<string> permissions, CancellationToken ct)
    {
        SalesDetailResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await SalesDetailAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<SalesDetailRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "رقم الفاتورة", "وقت الترحيل UTC", "يوم العمل", "الساعة", "يوم الأسبوع", "المخزن", "العميل",
            "الموظف", "عدد السطور", "قيمة الأصناف قبل الخصم", "خصم سطور", "خصم فاتورة", "إجمالي الخصم",
            "قيمة الأصناف بعد الخصم", "إيراد الخدمات الإضافية", "إجمالي الفاتورة شامل الخدمات",
            "نوع التسوية", "المسدد الآن", "الآجل", "مرتجعات على الفاتورة حتى الآن",
            "صافي الفاتورة بعد مرتجعاتها", "توزيعات الدفع",
        };
        string[] Cells(SalesDetailRowDto row) =>
        [
            row.DocumentNumber.ToString(CultureInfo.InvariantCulture),
            row.PostedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            row.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.Hour.ToString(CultureInfo.InvariantCulture), row.DayOfWeek.ToString(CultureInfo.InvariantCulture),
            row.StoreNameAr, IdentityCell(row.CustomerNameAr, first!.IncludeCustomerIdentity, "بدون عميل"),
            IdentityCell(row.EmployeeName, first.IncludeEmployeeIdentity, "بدون تسجيل موظف"),
            row.LineCount.ToString(CultureInfo.InvariantCulture), row.GrossProductValueText,
            row.LineDiscountText, row.InvoiceDiscountText, row.DiscountTotalText, row.ProductNetValueText,
            row.ServiceIncomeText, row.InvoiceTotalText, row.SettlementLabelAr, row.SettledNowAmountText,
            row.CreditAmountText, row.ReturnsAgainstInvoiceText, row.NetAfterReturnsAgainstInvoiceText,
            row.Payments is null ? "محجوب بالصلاحية"
                : string.Join("؛ ", row.Payments.Select(p =>
                    $"{p.MethodLabelAr}{(p.AccountName is null ? "" : $" ({p.AccountName})")}: {p.AmountText}")),
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", "", "", "", "", "", "", "",
            t.LineCount.ToString(CultureInfo.InvariantCulture), t.GrossProductValueText, t.LineDiscountText,
            t.InvoiceDiscountText, t.DiscountTotalText, t.ProductNetValueText, t.ServiceIncomeText,
            t.GrossInvoiceValueText, "", t.SettledNowAmountText, t.CreditAmountText,
            t.ReturnsAgainstFilteredInvoicesText, "", "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("المخزن", request.StoreId), ("العميل", request.CustomerId),
                ("الموظف", request.EmployeeUserId), ("التسوية", request.Settlement),
                ("طريقة الدفع", request.PaymentMethod), ("الحساب", request.AccountId),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "postedAtUtc"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportSalesReturnsCsvAsync(SalesReturnsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SalesReturnsExportRowsAsync(request, permissions, ct);
        return R9Csv("مرتجعات البيع", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSalesReturnsPdfAsync(SalesReturnsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SalesReturnsExportRowsAsync(request, permissions, ct);
        return R9Pdf("مرتجعات البيع", period, filters, total, headers, rows, totals,
            $"القيمة التجارية المعروفة للمرتجعات: {totals[12]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SalesReturnsExportRowsAsync(SalesReturnsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        SalesReturnsResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await SalesReturnsAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<SalesReturnRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "رقم المرتجع", "وقت الإنشاء UTC", "يوم العمل", "الفاتورة الأصلية", "المخزن", "العميل", "الموظف",
            "السبب", "طريقة رد المبلغ", "إجمالي المردود", "مردود نقدي", "رصيد دائن للعميل",
            "القيمة التجارية للمرتجع", "سطور قيمة تجارية غير محسومة", "عكس التكلفة المعروف",
            "سطور تكلفة غير محسومة", "تفاصيل السطور",
        };
        string[] Cells(SalesReturnRowDto row) =>
        [
            row.DocumentNumber.ToString(CultureInfo.InvariantCulture),
            row.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            row.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.OriginalInvoiceNumber?.ToString(CultureInfo.InvariantCulture) ?? "بدون فاتورة أصلية",
            row.StoreNameAr ?? "", IdentityCell(row.CustomerNameAr, first!.IncludeCustomerIdentity, "بدون عميل"),
            IdentityCell(row.EmployeeName, first.IncludeEmployeeIdentity, "بدون تسجيل موظف"), row.Reason,
            row.RefundMethodLabelAr ?? "محجوب بالصلاحية", row.RefundAmountText ?? "محجوب بالصلاحية",
            row.CashRefundAmountText ?? "محجوب بالصلاحية", row.CustomerCreditAmountText ?? "محجوب بالصلاحية",
            row.CommercialValueText ?? "غير محسومة",
            row.UnknownCommercialLineCount.ToString(CultureInfo.InvariantCulture),
            row.CostReversalText ?? "غير محسوم أو محجوب",
            row.UnknownCostLineCount.ToString(CultureInfo.InvariantCulture),
            string.Join("؛ ", row.Lines.Select(line =>
                $"{line.ProductNameAr ?? "صنف غير مرتبط"} {line.QuantityText} {line.UnitNameAr} ({line.DispositionLabelAr}) قيمة تجارية {line.CommercialValueText ?? "غير محسومة"}")),
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", "", "", "", "", "", "", "", "",
            t.RefundAmountText ?? "محجوب بالصلاحية", t.CashRefundAmountText ?? "محجوب بالصلاحية",
            t.CustomerCreditAmountText ?? "محجوب بالصلاحية", t.KnownCommercialValueText,
            t.UnknownCommercialLineCount.ToString(CultureInfo.InvariantCulture),
            t.KnownCostReversalText ?? "محجوب بالصلاحية",
            t.UnknownCostLineCount.ToString(CultureInfo.InvariantCulture), "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("المخزن", request.StoreId), ("العميل", request.CustomerId),
                ("الموظف", request.EmployeeUserId), ("الصنف", request.ProductId),
                ("حالة المخزون", request.Disposition), ("طريقة الرد", request.RefundMethod),
                ("بفاتورة أصلية", request.HasInvoice), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "createdAtUtc"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportSalesDiscountsCsvAsync(SalesDiscountsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SalesDiscountsExportRowsAsync(request, permissions, ct);
        return R9Csv("الخصومات وتجاوزات السعر", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSalesDiscountsPdfAsync(SalesDiscountsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SalesDiscountsExportRowsAsync(request, permissions, ct);
        return R9Pdf("الخصومات وتجاوزات السعر", period, filters, total, headers, rows, totals,
            $"إجمالي الخصم المسجل: {totals[6]} ج.م · فرق تجاوز السعر: {totals[8]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SalesDiscountsExportRowsAsync(SalesDiscountsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        SalesDiscountsResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await SalesDiscountsAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<SalesDiscountGroupDto>)result.Items, result.TotalGroupCount);
        }, ct);
        var headers = new[]
        {
            "المجموعة", "الفواتير", "سطور البيع", "قيمة الأصناف قبل الخصم", "خصم سطور", "خصم فاتورة موزع",
            "إجمالي الخصم المسجل", "تجاوزات السعر", "فرق السعر عن الأصلي",
            "أعلى نسبة خصم فاتورة %", "حد المستخدم الحالي %", "حد المستخدم الحالي مبلغ",
            "فواتير فوق الحد الحالي",
        };
        string[] Cells(SalesDiscountGroupDto row) =>
        [
            row.Label, row.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            row.SaleLineCount.ToString(CultureInfo.InvariantCulture), row.GrossProductValueText,
            row.LineDiscountText, row.InvoiceDiscountText, row.DiscountTotalText,
            row.PriceOverrideCount.ToString(CultureInfo.InvariantCulture), row.PriceOverrideDeltaText,
            row.MaxInvoiceDiscountPercentText ?? "", row.CurrentLimitPercentText ?? "بدون حد",
            row.CurrentLimitAmountText ?? "بدون حد",
            row.InvoicesOverCurrentLimit?.ToString(CultureInfo.InvariantCulture) ?? "",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", t.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            t.SaleLineCount.ToString(CultureInfo.InvariantCulture), t.GrossProductValueText,
            t.LineDiscountText, t.InvoiceDiscountText, t.DiscountTotalText,
            t.PriceOverrideCount.ToString(CultureInfo.InvariantCulture), t.PriceOverrideDeltaText,
            "", "", "", "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("التجميع", first.GroupBy), ("المخزن", request.StoreId),
                ("العميل", request.CustomerId), ("الموظف", request.EmployeeUserId),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "discount"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportPaymentMixCsvAsync(PaymentMixRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PaymentMixExportRowsAsync(request, permissions, ct);
        return R9Csv("طرق الدفع ورسومها", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportPaymentMixPdfAsync(PaymentMixRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PaymentMixExportRowsAsync(request, permissions, ct);
        return R9Pdf("طرق الدفع ورسومها", period, filters, total, headers, rows, totals,
            $"إجمالي توزيعات الدفع: {totals[4]} ج.م · صافي التسوية بعد الرسوم: {totals[7]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        PaymentMixExportRowsAsync(PaymentMixRequest request, ISet<string> permissions, CancellationToken ct)
    {
        PaymentMixResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await PaymentMixAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<PaymentMixRowDto>)result.Items, result.TotalGroupCount);
        }, ct);
        var headers = new[]
        {
            "طريقة الدفع", "الحساب", "عمليات الدفع", "الفواتير", "إجمالي توزيعات الدفع",
            "رسوم دفعها العميل", "رسوم على الصيدلية", "صافي التسوية بعد الرسوم",
            "مرتجعات مردودة بنفس الطريقة في الفترة", "الصافي بعد مردودات الفترة",
        };
        string[] Cells(PaymentMixRowDto row) =>
        [
            row.MethodLabelAr, row.AccountName ?? "بدون حساب محدد",
            row.AllocationCount.ToString(CultureInfo.InvariantCulture),
            row.InvoiceCount.ToString(CultureInfo.InvariantCulture), row.GrossAllocationText,
            row.CustomerFeeText, row.PharmacyFeeText, row.NetSettledText,
            row.RefundsByMethodText, row.NetAfterRefundsText,
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", "", t.AllocationCount.ToString(CultureInfo.InvariantCulture),
            t.InvoiceCount.ToString(CultureInfo.InvariantCulture), t.GrossAllocationText,
            t.CustomerFeeText, t.PharmacyFeeText, t.NetSettledText, t.RefundsByMethodText,
            t.NetAfterRefundsText,
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("المخزن", request.StoreId), ("الحساب", request.AccountId),
                ("طريقة الدفع", request.Method), ("العميل", request.CustomerId),
                ("الموظف", request.EmployeeUserId), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "gross"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportHeldSalesCsvAsync(HeldSalesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await HeldSalesExportRowsAsync(request, permissions, ct);
        return R9Csv("الفواتير المعلقة", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportHeldSalesPdfAsync(HeldSalesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await HeldSalesExportRowsAsync(request, permissions, ct);
        return R9Pdf("الفواتير المعلقة", period, filters, total, headers, rows, totals,
            $"{totals[0]} · قيمة معروفة: {totals[8]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        HeldSalesExportRowsAsync(HeldSalesRequest request, ISet<string> permissions, CancellationToken ct)
    {
        HeldSalesResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await HeldSalesAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<HeldSaleRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "وقت التعليق UTC", "الحالة", "العمر بالأيام", "المخزن", "العميل", "الموظف", "عدد السطور",
            "طريقة الدفع المخططة", "القيمة التقديرية", "فاتورة البيع المكتملة", "ملاحظات",
        };
        string[] Cells(HeldSaleRowDto row) =>
        [
            row.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture), row.StatusLabelAr,
            row.AgeDays.ToString(CultureInfo.InvariantCulture), row.StoreNameAr,
            IdentityCell(row.CustomerNameAr, first!.IncludeCustomerIdentity, "بدون عميل"),
            IdentityCell(row.EmployeeName, first.IncludeEmployeeIdentity, "بدون تسجيل موظف"),
            row.LineCount.ToString(CultureInfo.InvariantCulture), row.PaymentMethodLabelAr,
            row.EstimatedTotalText ?? "قيمة غير محسومة",
            row.CompletedInvoiceNumber?.ToString(CultureInfo.InvariantCulture) ?? "",
            row.Notes ?? "",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            $"معلقة الآن: {t.HeldCount}", "", t.OldestHeldAgeDays?.ToString(CultureInfo.InvariantCulture) ?? "",
            "", "", "", "", "", t.HeldKnownValueText, "", $"قيمة غير محسومة: {t.HeldUnknownValueCount}",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            first.From.HasValue ? $"إنشاء من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}" : "كل المعلقة الحالية",
            FilterSummary(("الحالة", first.Status), ("المخزن", request.StoreId),
                ("العميل", request.CustomerId), ("الموظف", request.EmployeeUserId),
                ("بحث", request.Search), ("الترتيب", $"{request.SortBy ?? "createdAtUtc"} {request.SortDirection ?? "desc"}")),
            total);
    }
}
