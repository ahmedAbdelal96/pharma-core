using System.Globalization;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R16 exports built from the same DTO rows as the screen; masked
/// stays masked and unknown stays explicit in CSV, XLSX (from CSV), PDF
/// and print.</summary>
public sealed partial class ReportsService
{
    private static string Masked(string? value) => value ?? "محجوب بالصلاحية";

    /// <summary>PDF is a readable summary of the same rows/totals; CSV/XLSX
    /// carry every column. Column indexes select from the export rows.</summary>
    private static (string[] Headers, List<string[]> Rows, string[] Totals) PdfSubset(
        string[] headers, List<string[]> rows, string[] totals, params int[] indexes) => (
        indexes.Select(i => headers[i]).ToArray(),
        rows.Select(r => indexes.Select(i => r[i]).ToArray()).ToList(),
        indexes.Select(i => totals[i]).ToArray());
    private static string Num(int? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? "محجوب بالصلاحية";
    private static string Num(long? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? "غير معروف";

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals,
        string Period, string Filters, int Total, string Summary)>
        EmployeeActivityExportRowsAsync(EmployeeActivityRequest request,
            ISet<string> permissions, CancellationToken ct)
    {
        EmployeeActivityResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await EmployeeActivityAsync(
                request with { Page = page, PageSize = 100 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<EmployeeActivityRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "الموظف / الحساب", "اسم المستخدم", "كود الموظف", "حالة الربط", "آخر نشاط UTC",
            "فواتير بيع مرحلة", "سطور بيع", "إجمالي المنتجات", "خصومات", "صافي المنتجات",
            "خدمات إضافية", "إجمالي الفواتير", "مرتجعات", "سطور مرتجع",
            "قيمة مرتجع تجارية معروفة", "سطور مرتجع مجهولة القيمة", "مبلغ مسترد",
            "مرتجع بيع غيره", "مرتجع من غير فاتورة", "فواتير فيها خصم/تجاوز",
            "سطور تجاوز سعر", "فرق تجاوز السعر", "أعلى خصم فاتورة %",
            "حد الخصم الحالي %", "حد الخصم الحالي مبلغ", "فواتير فوق الحد الحالي",
            "معلقة اتعملت", "لسه معلقة", "معلقة اكتملت", "معلقة اتلغت",
            "شراء مرحل (تاريخ فاتورة المورد)", "قيمة الشراء المرحل",
            "شراء معلق دلوقتي", "قيمة الشراء المعلق دلوقتي",
            "مرتجع مشتريات مرحل", "مرتجع مشتريات مالي غير محسوم",
            "أصناف جرد", "عجز جرد", "زيادة جرد", "جرد مطابق",
            "قيمة فرق جرد معروفة", "جرد مجهول القيمة",
            "تسويات مخزون", "حركات فقد", "قيمة فقد معروفة", "فقد مجهول القيمة",
            "تغييرات سعر", "دفعات سعر", "ملصقات اتطلبت", "ملصقات اتطبعت", "كمية ملصقات مطبوعة",
            "تحصيلات عملاء", "صافي تحصيلات", "مدفوعات موردين", "صافي مدفوعات موردين",
            "مصروفات", "صافي مصروفات من غير رواتب", "إيرادات أخرى", "صافي إيرادات أخرى",
            "مستندات رواتب", "صافي رواتب مدفوعة",
            "ورديات", "ورديات بفرق", "صافي فرق ورديات", "عجز ورديات", "زيادة ورديات",
            "ورديات منسية", "إغلاق من غير عد", "دمج مكررات", "محاولات مرفوضة", "استثناءات تدقيق",
        };
        string[] Cells(EmployeeActivityRowDto r) =>
        [
            r.DisplayName ?? "محجوب بالصلاحية", r.Username ?? "—", r.EmployeeCode ?? "—",
            r.LinkStatusLabelAr,
            r.LastActivityUtc?.ToString("O", CultureInfo.InvariantCulture) ?? "—",
            r.SalesInvoiceCount.ToString(), r.SalesLineCount.ToString(),
            r.GrossProductText, r.DiscountText, r.ProductNetText, r.ServiceIncomeText,
            r.InvoiceTotalText, r.ReturnCount.ToString(), r.ReturnLineCount.ToString(),
            r.ReturnsCommercialKnownText, r.ReturnsUnknownLineCount.ToString(),
            Masked(r.ReturnRefundText), r.ReturnsOthersCount.ToString(),
            r.ReturnsWithoutInvoiceCount.ToString(), r.DiscountInvoiceCount.ToString(),
            r.OverrideLineCount.ToString(), r.OverrideDeltaText,
            r.MaxInvoiceDiscountPercentText ?? "غير معروف",
            r.CurrentLimitPercentText ?? "من غير حد", r.CurrentLimitAmountText ?? "من غير حد",
            Num(r.InvoicesOverCurrentLimit),
            r.HeldSalesCreatedCount.ToString(), r.HeldSalesStillHeldCount.ToString(),
            r.HeldSalesCompletedCount.ToString(), r.HeldSalesCancelledCount.ToString(),
            r.PurchasePostedCount.ToString(), Masked(r.PurchasePostedValueText),
            r.PurchaseHeldNowCount.ToString(), Masked(r.PurchaseHeldNowValueText),
            r.PurchaseReturnPostedCount.ToString(), r.PurchaseReturnUnresolvedCount.ToString(),
            r.StocktakeItemCount.ToString(), r.StocktakeShortageCount.ToString(),
            r.StocktakeOverageCount.ToString(), r.StocktakeZeroCount.ToString(),
            Masked(r.StocktakeKnownNetVarianceValueText), Num(r.StocktakeUnknownValueCount),
            r.AdjustmentMovementCount.ToString(), r.LossMovementCount.ToString(),
            Masked(r.KnownLossValueText), Num(r.UnknownLossCount),
            r.PriceChangeCount.ToString(), r.PriceBulkBatchCount.ToString(),
            r.LabelQueuedCount.ToString(), r.LabelPrintedCount.ToString(),
            r.LabelPrintedQuantity.ToString(),
            r.CollectionsCount.ToString(), Masked(r.CollectionsNetText),
            r.SupplierPaymentsCount.ToString(), Masked(r.SupplierPaymentsNetText),
            r.ExpensesPostedCount.ToString(), Masked(r.ExpensesNetText),
            r.OtherIncomePostedCount.ToString(), Masked(r.OtherIncomeNetText),
            r.SalaryDocumentsCount.ToString(), Masked(r.SalaryDocumentsText),
            r.ShiftCount.ToString(), r.ShiftVarianceCount.ToString(),
            Masked(r.ShiftVarianceNetText), Masked(r.ShiftShortageText), Masked(r.ShiftSurplusText),
            r.ForgottenShiftCount.ToString(), r.ClosedWithoutCountCount.ToString(),
            r.DuplicateMergeCount.ToString(), r.DeniedCount.ToString(),
            r.AuditExceptionCount.ToString(),
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "الإجمالي (كل النتيجة المفلترة)", "", "",
            $"مربوط {t.LinkedCount} · غير مربوط {t.UnlinkedCount} · غير مسجل {t.UnassignedCount}",
            "", t.SalesInvoiceCount.ToString(), t.SalesLineCount.ToString(),
            t.GrossProductText, t.DiscountText, t.ProductNetText, t.ServiceIncomeText,
            t.InvoiceTotalText, t.ReturnCount.ToString(), t.ReturnLineCount.ToString(),
            t.ReturnsCommercialKnownText, t.ReturnsUnknownLineCount.ToString(),
            Masked(t.ReturnRefundText), t.ReturnsOthersCount.ToString(),
            t.ReturnsWithoutInvoiceCount.ToString(), t.DiscountInvoiceCount.ToString(),
            t.OverrideLineCount.ToString(), t.OverrideDeltaText, "", "", "",
            Num(t.InvoicesOverCurrentLimit),
            t.HeldSalesCreatedCount.ToString(), t.HeldSalesStillHeldCount.ToString(), "", "",
            t.PurchasePostedCount.ToString(), Masked(t.PurchasePostedValueText),
            t.PurchaseHeldNowCount.ToString(), Masked(t.PurchaseHeldNowValueText),
            t.PurchaseReturnPostedCount.ToString(), t.PurchaseReturnUnresolvedCount.ToString(),
            t.StocktakeItemCount.ToString(), t.StocktakeShortageCount.ToString(),
            t.StocktakeOverageCount.ToString(), "",
            Masked(t.StocktakeKnownNetVarianceValueText), Num(t.StocktakeUnknownValueCount),
            t.AdjustmentMovementCount.ToString(), t.LossMovementCount.ToString(),
            Masked(t.KnownLossValueText), Num(t.UnknownLossCount),
            t.PriceChangeCount.ToString(), "", t.LabelQueuedCount.ToString(),
            t.LabelPrintedCount.ToString(), "",
            t.CollectionsCount.ToString(), Masked(t.CollectionsNetText),
            t.SupplierPaymentsCount.ToString(), Masked(t.SupplierPaymentsNetText),
            t.ExpensesPostedCount.ToString(), Masked(t.ExpensesNetText), "", "",
            t.SalaryDocumentsCount.ToString(), Masked(t.SalaryDocumentsText),
            t.ShiftCount.ToString(), t.ShiftVarianceCount.ToString(),
            Masked(t.ShiftVarianceNetText), "", "",
            t.ForgottenShiftCount.ToString(), t.ClosedWithoutCountCount.ToString(),
            t.DuplicateMergeCount.ToString(), t.DeniedCount.ToString(),
            t.AuditExceptionCount.ToString(),
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} ({first.TimeZoneId})",
            FilterSummary(("مخزن", request.StoreId), ("موظف", request.EmployeeUserId),
                ("ربط", request.LinkStatus), ("بحث", request.Search)),
            total,
            $"صافي منتجات بعد مرتجع معروف {t.NetProductAfterReturnsKnownText} · "
            + $"نقدية من غير تاريخ عمل {t.UndatedCashMovementCount} · عملة تانية {t.OtherCurrencyCashMovementCount} · {first.BasisLabelAr}");
    }

    public async Task<string> ExportEmployeeActivityCsvAsync(
        EmployeeActivityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total, _) =
            await EmployeeActivityExportRowsAsync(request, permissions, ct);
        return R9Csv("نشاط الموظفين والمستخدمين", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportEmployeeActivityPdfAsync(
        EmployeeActivityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total, summary) =
            await EmployeeActivityExportRowsAsync(request, permissions, ct);
        var (pdfHeaders, pdfRows, pdfTotals) = PdfSubset(headers, rows, totals,
            0, 3, 5, 11, 12, 14, 8, 26, 31, 32, 37, 41, 45, 52, 54, 56, 60, 63, 66, 69, 70);
        return R9Pdf("نشاط الموظفين والمستخدمين", period, filters, total, pdfHeaders, pdfRows, pdfTotals,
            summary + " · PDF ملخص مقروء من نفس الصفوف والإجماليات، وCSV/Excel فيهم كل الأعمدة.");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals,
        string Period, string Filters, int Total, string Summary)>
        AuditExceptionsExportRowsAsync(AuditExceptionsRequest request,
            ISet<string> permissions, CancellationToken ct)
    {
        AuditExceptionsResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await AuditExceptionsAsync(
                request with { Page = page, PageSize = 100 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<AuditExceptionRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "الوقت UTC", "تاريخ العمل", "الموظف / الحساب", "حالة الربط", "الوحدة",
            "العملية", "النتيجة", "استثناء", "حساسة", "نوع السجل", "معرف السجل",
            "السبب", "قبل", "بعد", "التغيير",
        };
        string[] Cells(AuditExceptionRowDto r) =>
        [
            r.OccurredAtUtc.ToString("O", CultureInfo.InvariantCulture), r.BusinessDate,
            r.ActorName ?? "محجوب بالصلاحية", r.LinkStatusLabelAr,
            $"{r.ModuleLabelAr} ({r.Module})", $"{r.ActionLabelAr} ({r.Action})",
            $"{r.ResultLabelAr} ({r.Result})", r.IsException ? "نعم" : "لا",
            r.IsSensitive ? "نعم" : "لا", r.ResourceType ?? "—", r.ResourceId ?? "—",
            r.Reason ?? "—", r.BeforeSummaryAr ?? "—", r.AfterSummaryAr ?? "—",
            r.ChangeSummaryAr ?? "—",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "الإجمالي (كل النتيجة المفلترة)", "", $"فاعلين {t.ActorCount}", $"غير مسجل {t.UnassignedCount}",
            "", "", $"مرفوض {t.DeniedCount} · تعارض {t.ConflictCount} · فشل {t.FailedCount}",
            t.ExceptionCount.ToString(), t.SensitiveCount.ToString(), "", "", "", "", "", "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} ({first.TimeZoneId})",
            FilterSummary(("موظف", request.EmployeeUserId), ("وحدة", request.Module),
                ("عملية", request.Action), ("نتيجة", request.Result),
                ("نوع سجل", request.ResourceType),
                ("استثناءات بس", request.ExceptionsOnly?.ToString()), ("بحث", request.Search)),
            total, first.BasisLabelAr);
    }

    public async Task<string> ExportAuditExceptionsCsvAsync(
        AuditExceptionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total, _) =
            await AuditExceptionsExportRowsAsync(request, permissions, ct);
        return R9Csv("استثناءات التدقيق", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportAuditExceptionsPdfAsync(
        AuditExceptionsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total, summary) =
            await AuditExceptionsExportRowsAsync(request, permissions, ct);
        var (pdfHeaders, pdfRows, pdfTotals) = PdfSubset(headers, rows, totals,
            0, 2, 4, 5, 6, 9, 11, 14);
        return R9Pdf("استثناءات التدقيق", period, filters, total, pdfHeaders, pdfRows, pdfTotals,
            summary + " · PDF ملخص مقروء من نفس الصفوف، وCSV/Excel فيهم قبل/بعد كاملين.");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals,
        string Period, string Filters, int Total, string Summary)>
        DataQualityExportRowsAsync(DataQualityRequest request,
            ISet<string> permissions, CancellationToken ct)
    {
        DataQualityResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await DataQualityAsync(
                request with { Page = page, PageSize = 100 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<DataQualityRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "القسم", "النوع", "الحالة", "الخطورة", "العنوان", "التفاصيل",
            "السجل الأول", "كود الأول", "السجل الثاني", "كود الثاني",
            "درجة التشابه", "إشارات", "العدد", "من إجمالي", "النسبة %",
            "الوقت UTC", "الفاعل",
        };
        string[] Cells(DataQualityRowDto r) =>
        [
            r.SectionLabelAr, r.EntityTypeLabelAr, r.StatusLabelAr, r.SeverityLabelAr,
            r.TitleAr, r.DetailAr, r.LeftName ?? "—", r.LeftCode ?? "—",
            r.RightName ?? "—", r.RightCode ?? "—",
            r.Score?.ToString(CultureInfo.InvariantCulture) ?? "—",
            string.Join("، ", r.SignalsAr), Num(r.Count), Num(r.Denominator),
            r.PercentText ?? "غير معروف",
            r.OccurredAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? "—",
            r.ActorName ?? "—",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "الإجمالي (كل النتيجة المفلترة)", "", "", "",
            $"مرشح {t.DuplicateCandidateCount} · موقوف قديم {t.DuplicateBlockedLegacyCount} · اندمج {t.DuplicateMergedCount}",
            $"جودة أصناف {t.CatalogIssueCount} (حرجة {t.CatalogCriticalCount}) من {t.CatalogProductCount} صنف · "
            + $"أدلة قديمة {t.MigrationEvidenceCount} · محتاج مراجعة {t.MigrationNeedsReviewCount} · مجهول {t.MigrationUnknownCount}",
            "", "", "", "", "", "", t.RowCount.ToString(), "", "", "", "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"{first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} ({first.TimeZoneId})",
            FilterSummary(("قسم", request.Section), ("نوع", request.EntityType),
                ("حالة", request.Status), ("بحث", request.Search)),
            total, first.BasisLabelAr);
    }

    public async Task<string> ExportDataQualityCsvAsync(
        DataQualityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total, _) =
            await DataQualityExportRowsAsync(request, permissions, ct);
        return R9Csv("المكررات وجودة البيانات ومطابقة القديم", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportDataQualityPdfAsync(
        DataQualityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total, summary) =
            await DataQualityExportRowsAsync(request, permissions, ct);
        var (pdfHeaders, pdfRows, pdfTotals) = PdfSubset(headers, rows, totals,
            0, 2, 3, 4, 6, 8, 10, 12, 14);
        return R9Pdf("المكررات وجودة البيانات ومطابقة القديم", period, filters, total, pdfHeaders, pdfRows, pdfTotals,
            summary + " · PDF ملخص مقروء من نفس الصفوف، وCSV/Excel فيهم كل الأعمدة.");
    }
}
