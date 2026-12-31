using PharmaCore.Api.Common.Exceptions;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>
/// Real server-side PDF for the expiry report: same authorized rows/filters as CSV/XLSX,
/// Arabic RTL layout, repeating header row and page numbers. An Arabic-capable font is
/// discovered from PHARMACORE_PDF_FONT_PATH or well-known system locations (Windows
/// Segoe UI/Tahoma/Arial, Linux Noto Arabic). No font is bundled with the installer:
/// if none is found the export fails with a clear Arabic error instead of silently
/// producing a PDF with missing Arabic glyphs. QuestPDF runs under its Community
/// license (see Reports README); the owner must verify eligibility before any
/// commercial distribution and switch to a paid license if not eligible.
/// </summary>
public static class ExpiryReportPdfBuilder
{
    private static readonly object FontLock = new();
    private static bool _fontReady;

    public static byte[] Build(string title, string filters, string summary,
        IReadOnlyList<string> headers, IReadOnlyList<string[]> rows,
        DateTimeOffset? generatedAtUtc = null, int? recordCount = null, string? footerNote = null)
    {
        EnsureFont();
        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(style => style.FontSize(9).FontFamily("Noto Sans Arabic", "Segoe UI", Fonts.Calibri));
                page.Header().Column(column =>
                {
                    column.Item().ContentFromRightToLeft().Text("PharmaCore").FontSize(15).Bold().FontColor("#176b65");
                    column.Item().ContentFromRightToLeft().Text(title).FontSize(13).Bold();
                    column.Item().ContentFromRightToLeft().Text($"الفلاتر: {filters}").FontSize(8).FontColor(Colors.Grey.Darken2);
                    column.Item().ContentFromRightToLeft().Text(summary).FontSize(8).FontColor(Colors.Grey.Darken2);
                    column.Item().ContentFromRightToLeft()
                        .Text($"وقت الإنشاء بتوقيت الصيدلية (Africa/Cairo): {TimeZoneInfo.ConvertTime(generatedAtUtc ?? DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo")):yyyy-MM-dd HH:mm} · عدد السجلات: {recordCount ?? rows.Count}" + (string.IsNullOrWhiteSpace(footerNote) ? "" : $" · {footerNote}"))
                        .FontSize(8).FontColor(Colors.Grey.Darken2);
                    column.Item().PaddingVertical(4).LineHorizontal(1).LineColor("#176b65");
                });
                page.Content().ContentFromRightToLeft().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        foreach (var _ in headers) columns.RelativeColumn();
                    });
                    table.Header(header =>
                    {
                        foreach (var titleCell in headers)
                            header.Cell().Background("#176b65").Padding(4)
                                .Text(titleCell).Bold().FontColor(Colors.White).FontSize(8.5f);
                    });
                    foreach (var row in rows)
                        foreach (var cell in row)
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4)
                                .Text(cell).FontSize(8.5f);
                });
                page.Footer().ContentFromRightToLeft().AlignCenter().Text(text =>
                {
                    text.Span("صفحة ").FontSize(8);
                    text.CurrentPageNumber().FontSize(8);
                    text.Span(" من ").FontSize(8);
                    text.TotalPages().FontSize(8);
                });
            });
        }).GeneratePdf();
    }

    private static void EnsureFont()
    {
        lock (FontLock)
        {
            // Validate an explicit override on every build, even after a
            // successful registration: a broken path must surface as a
            // clear error, never as a silently degraded PDF.
            var configured = Environment.GetEnvironmentVariable("PHARMACORE_PDF_FONT_PATH");
            if (!string.IsNullOrWhiteSpace(configured) && !File.Exists(configured))
                throw new ApplicationBlockedException(
                    "ملف خط PDF العربي المحدد في PHARMACORE_PDF_FONT_PATH غير موجود؛ صحّح المسار أو احذف المتغير لاستخدام خط النظام.",
                    ["PDF-FONT-MISSING"]);
            if (_fontReady) return;
            QuestPDF.Settings.License = LicenseType.Community;
            var candidates = new[]
            {
                configured,
                "/usr/share/fonts/truetype/noto/NotoSansArabic-Regular.ttf",
                "/usr/share/fonts/truetype/noto/NotoNaskhArabic-Regular.ttf",
                "/usr/share/fonts/truetype/noto/NotoKufiArabic-Regular.ttf",
                @"C:\Windows\Fonts\segoeui.ttf",
                @"C:\Windows\Fonts\tahoma.ttf",
                @"C:\Windows\Fonts\arial.ttf"
            };
            var registered = false;
            foreach (var path in candidates)
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) continue;
                using var stream = File.OpenRead(path);
                FontManager.RegisterFontWithCustomName("Noto Sans Arabic", stream);
                registered = true;
                break;
            }
            if (!registered)
                throw new ApplicationBlockedException(
                    "لا يوجد خط عربي متاح لتوليد PDF على هذا الجهاز؛ ثبّت خطًا عربيًا (Segoe UI/Tahoma على Windows أو Noto Sans Arabic) أو حدّد PHARMACORE_PDF_FONT_PATH. لم يتم إنشاء ملف ناقص الحروف.",
                    ["PDF-FONT-MISSING"]);
            _fontReady = true;
        }
    }
}
