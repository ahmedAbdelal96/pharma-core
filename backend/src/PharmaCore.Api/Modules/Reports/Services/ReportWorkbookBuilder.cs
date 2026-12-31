using System.Globalization;
using ClosedXML.Excel;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Creates a bounded, right-to-left workbook from the same complete server-side export rows as CSV.</summary>
public static class ReportWorkbookBuilder
{
    public static byte[] Build(string reportTitle, string filters, string csv)
    {
        var records = ParseCsv(csv);
        if (records.Count == 0) throw new InvalidOperationException("Report export has no header row.");
        var headers = records[0];
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("التقرير");
        sheet.RightToLeft = true;
        sheet.Cell(1, 1).Value = "PharmaCore";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 16;
        sheet.Cell(2, 1).Value = reportTitle;
        sheet.Cell(2, 1).Style.Font.Bold = true;
        sheet.Cell(3, 1).Value = $"الفلاتر: {filters}";
        sheet.Cell(4, 1).Value = $"وقت التصدير بتوقيت الصيدلية (Africa/Cairo): {TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo")):yyyy-MM-dd HH:mm} · عدد السجلات: {records.Count - 1}";
        var headerRow = 6;
        for (var column = 0; column < headers.Count; column++)
        {
            var cell = sheet.Cell(headerRow, column + 1);
            cell.Value = headers[column];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#176b65");
            cell.Style.Alignment.WrapText = true;
        }
        for (var rowIndex = 1; rowIndex < records.Count; rowIndex++)
        {
            var record = records[rowIndex];
            for (var column = 0; column < headers.Count && column < record.Count; column++)
            {
                var cell = sheet.Cell(headerRow + rowIndex, column + 1);
                var value = record[column];
                var header = headers[column];
                if (TryWriteInteger(cell, header, value) || TryWriteDate(cell, header, value)) continue;
                // Monetary and fractional values remain text so Excel's 15-digit numeric limit cannot alter source precision.
                cell.Value = value;
                cell.Style.NumberFormat.Format = "@";
                if (header.Contains("الكمية", StringComparison.Ordinal) || header.Contains("الإجمالي", StringComparison.Ordinal))
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            }
        }
        var lastColumn = Math.Max(1, headers.Count);
        var lastRow = Math.Max(headerRow, headerRow + records.Count - 1);
        sheet.SheetView.FreezeRows(headerRow);
        sheet.Range(headerRow, 1, lastRow, lastColumn).SetAutoFilter();
        sheet.Columns(1, lastColumn).AdjustToContents(1, Math.Min(lastRow, 250));
        foreach (var column in sheet.Columns(1, lastColumn)) column.Width = Math.Clamp(column.Width, 12, 42);
        sheet.Row(headerRow).Height = 30;

        var info = workbook.Worksheets.Add("بيانات التقرير");
        info.RightToLeft = true;
        info.Cell(1, 1).Value = "التقرير";
        info.Cell(1, 2).Value = reportTitle;
        info.Cell(2, 1).Value = "الفلاتر";
        info.Cell(2, 2).Value = filters;
        info.Cell(3, 1).Value = "عدد السجلات";
        info.Cell(3, 2).Value = records.Count - 1;
        info.Cell(4, 1).Value = "وقت التصدير (Africa/Cairo)";
        info.Cell(4, 2).Value = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo")).DateTime;
        info.Columns().AdjustToContents();
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    private static bool TryWriteInteger(IXLCell cell, string header, string value)
    {
        if (!(header.Contains("عدد", StringComparison.Ordinal) || header.Contains("سطور", StringComparison.Ordinal)) ||
            !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return false;
        cell.Value = number;
        cell.Style.NumberFormat.Format = "#,##0";
        return true;
    }

    private static bool TryWriteDate(IXLCell cell, string header, string value)
    {
        if (!(header.Contains("تاريخ", StringComparison.Ordinal) || header.Contains("وقت", StringComparison.Ordinal))) return false;
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTime))
        {
            cell.Value = dateTime.UtcDateTime;
            cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
            return true;
        }
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return false;
        cell.Value = date.ToDateTime(TimeOnly.MinValue);
        cell.Style.DateFormat.Format = "yyyy-mm-dd";
        return true;
    }

    internal static List<List<string>> ParseCsv(string csv)
    {
        var result = new List<List<string>>();
        var row = new List<string>();
        var cell = new System.Text.StringBuilder();
        var quoted = false;
        for (var index = csv.StartsWith('\uFEFF') ? 1 : 0; index < csv.Length; index++)
        {
            var current = csv[index];
            if (quoted && current == '"' && index + 1 < csv.Length && csv[index + 1] == '"') { cell.Append('"'); index++; }
            else if (current == '"') quoted = !quoted;
            else if (!quoted && current == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (!quoted && current is '\r' or '\n')
            {
                row.Add(cell.ToString()); cell.Clear();
                if (row.Count > 1 || row[0].Length > 0) result.Add(row);
                row = [];
                if (current == '\r' && index + 1 < csv.Length && csv[index + 1] == '\n') index++;
            }
            else cell.Append(current);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); result.Add(row); }
        return result;
    }
}
