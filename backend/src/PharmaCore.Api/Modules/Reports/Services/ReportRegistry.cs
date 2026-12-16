using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Static allow-listed report definitions. New definitions are not advertised until their query is usable.</summary>
public static class ReportRegistry
{
    private static readonly ReportDefinitionResponse[] Definitions =
    [
        new("sales.analysis", 1, "تحليل المبيعات", "Sales analysis", "تابع فواتير البيع المرحلة خلال فترة وحدد الأصناف أو العملاء المرتبطين بها.", "sales", "chart", "/reports/sales", ["reports.operational.view", "sales.receipt.reprint"], true, ["CSV", "PRINT"]),
        new("inventory.availability", 1, "الأرصدة والصلاحية", "Stock availability", "راجع الرصيد حسب الصنف والمخزن والوحدة والصلاحية المسجلة.", "inventory", "boxes", "/reports/stock", ["reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "PRINT"]),
        new("sales.legacy-activity", 1, "نشاط المبيعات القديمة", "Historical sales activity", "استعرض مستندات المصدر القديم وعدد سطورها والروابط التي تم التحقق منها، دون اعتبارها مبيعات تشغيلية.", "history", "history", "/reports/history", ["reports.migration.view", "sales.receipt.reprint", "employees.list.view"], true, ["CSV", "PRINT"])
    ];

    public static IReadOnlyList<ReportDefinitionResponse> GetAuthorized(ISet<string> permissions) =>
        Definitions.Where(report => report.RequiredPermissions.All(permissions.Contains)).ToArray();
}
