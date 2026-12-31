namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R17 acceptance: one generic PDF path for reports whose CSV is
/// already the single full-filtered+sorted export definition, so PDF can
/// never drift from CSV/XLSX numbers. Same 10,000-row cap, rejected loudly.</summary>
public sealed partial class ReportsService
{
    public Task<byte[]> ExportGenericPdfAsync(string title, string filters, string csv, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var records = ReportWorkbookBuilder.ParseCsv(csv);
        if (records.Count == 0) throw InvalidField("export", "التقرير فارغ ولا يمكن إخراجه PDF.");
        var headers = records[0];
        var rows = records.Skip(1).Select(row =>
            Enumerable.Range(0, headers.Count).Select(i => i < row.Count ? row[i] : "").ToArray()).ToArray();
        if (rows.Length > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفترة أو الفلاتر.");
        var cairo = TimeZoneInfo.ConvertTime(clock.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById(pharmacyCalendar.TimeZoneId));
        var bytes = ExpiryReportPdfBuilder.Build(title,
            string.IsNullOrWhiteSpace(filters) ? "بدون فلاتر إضافية" : filters,
            $"عدد السجلات: {rows.Length} · نفس صفوف وإجماليات CSV/Excel كاملة بالفلاتر والفرز الحالي",
            headers, rows, clock.UtcNow, rows.Length,
            $"وقت الإخراج بتوقيت الصيدلية ({pharmacyCalendar.TimeZoneId}): {cairo:yyyy-MM-dd HH:mm}");
        return Task.FromResult(bytes);
    }
}
