using ClosedXML.Excel;
using PharmaCore.Api.Modules.Reports.Services;

namespace PharmaCore.IntegrationTests;

public sealed class ReportWorkbookBuilderTests
{
    [Fact]
    public void Workbook_keeps_RTL_headers_exact_amounts_dates_and_formula_like_text_safe()
    {
        const string csv = "\uFEFFالعدد,الإجمالي,وقت الإدخال,الصنف\r\n15,12345678901234567890.1234,2026-12-16T20:15:00.0000000+00:00,=2+2";
        var bytes = ReportWorkbookBuilder.Build("تقرير الاختبار", "من: 2026-12-16", csv);
        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var sheet = workbook.Worksheet("التقرير");

        Assert.True(sheet.RightToLeft);
        Assert.Equal("تقرير الاختبار", sheet.Cell(2, 1).GetString());
        Assert.Equal("العدد", sheet.Cell(6, 1).GetString());
        Assert.Equal(XLDataType.Number, sheet.Cell(7, 1).DataType);
        Assert.Equal(15, sheet.Cell(7, 1).GetValue<int>());
        Assert.Equal(XLDataType.Text, sheet.Cell(7, 2).DataType);
        Assert.Equal("12345678901234567890.1234", sheet.Cell(7, 2).GetString());
        Assert.Equal(XLDataType.DateTime, sheet.Cell(7, 3).DataType);
        Assert.Equal("=2+2", sheet.Cell(7, 4).GetString());
        Assert.Equal(2, workbook.Worksheets.Count);
        Assert.Equal("التقرير", workbook.Worksheet("بيانات التقرير").Cell(1, 1).GetString());
    }
}
