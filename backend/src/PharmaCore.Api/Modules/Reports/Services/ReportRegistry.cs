using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Static allow-listed report definitions. New definitions are not advertised until their query is usable.</summary>
public static class ReportRegistry
{
    private static readonly ReportDefinitionResponse[] Definitions =
    [
        new("sales.analysis", 1, "تحليل المبيعات", "Sales analysis", "تابع فواتير البيع المرحلة خلال فترة وحدد الأصناف أو العملاء المرتبطين بها.", "sales", "chart", "/reports/sales", ["reports.operational.view", "sales.receipt.reprint", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("inventory.availability", 1, "الأرصدة والصلاحية", "Stock availability", "راجع الرصيد حسب الصنف والمخزن والوحدة والصلاحية المسجلة.", "inventory", "boxes", "/reports/stock", ["reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("sales.legacy-activity", 1, "نشاط المبيعات القديمة", "Historical sales activity", "استعرض مستندات المصدر القديم وعدد سطورها والروابط التي تم التحقق منها، دون اعتبارها مبيعات تشغيلية.", "history", "history", "/reports/history", ["reports.migration.view", "sales.receipt.reprint", "employees.list.view", "customers.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("inventory.losses", 1, "هالك المخزون", "Inventory losses", "راجع حركات الهالك المرحلة حسب السبب والقيمة المعروفة، مع إظهار التكلفة غير المحسومة بوضوح.", "inventory", "loss", "/reports/inventory-losses", ["reports.cost.view", "reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV"]),
        new("inventory.valuation", 1, "تقييم المخزون الحالي", "Current inventory valuation", "راجع قيمة طبقات التكلفة الحالية المعروفة مع فصل الرصيد القابل للبيع والتكلفة غير المحسومة.", "inventory", "coins", "/reports/inventory-valuation", ["reports.cost.view", "reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("sales.cogs", 1, "تكلفة البضاعة المباعة", "Cost of goods sold", "راجع تكلفة البيع المعروفة وعكس تكلفة المرتجعات وتغطية التكلفة للفترة.", "sales", "coins", "/reports/cost-of-sales", ["reports.cost.view", "reports.financial.view", "reports.operational.view", "sales.receipt.reprint", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("sales.profitability", 1, "الربحية الإجمالية", "Gross profitability", "قارن قيمة البيع بعد المرتجعات بتكلفة البيع المؤكدة مع إظهار التغطية غير المكتملة.", "sales", "chart", "/reports/profitability", ["reports.cost.view", "reports.financial.view", "reports.operational.view", "sales.receipt.reprint", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"])
    ];

    public static IReadOnlyList<ReportDefinitionResponse> GetAuthorized(ISet<string> permissions) =>
        Definitions.Where(report => report.RequiredPermissions.All(permissions.Contains)).ToArray();

    public static bool CanAccess(string reportId, int version, ISet<string> permissions) =>
        Definitions.Any(report => report.Id == reportId && report.Version == version && report.Available && report.RequiredPermissions.All(permissions.Contains));

    public static bool CanAccess(string reportId, ISet<string> permissions) =>
        Definitions.Any(report => report.Id == reportId && report.Available && report.RequiredPermissions.All(permissions.Contains));

    public static bool IsValidFilter(string reportId, string key) => reportId switch
    {
        "sales.analysis" => new[] { "from", "to", "storeId", "customerId", "search", "sortBy", "sortDirection", "pageSize", "groupBy" }.Contains(key, StringComparer.Ordinal),
        "inventory.availability" => new[] { "search", "storeId", "status", "expiringAfter", "expiringBefore", "sortBy", "sortDirection", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "sales.legacy-activity" => new[] { "sourceTable", "insertedFrom", "insertedTo", "customerId", "storeId", "productId", "search", "sortBy", "sortDirection", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "inventory.valuation" => new[] { "storeId", "search", "costStatus", "pageSize", "sortBy", "sortDirection" }.Contains(key, StringComparer.Ordinal),
        "sales.cogs" => new[] { "from", "to", "storeId" }.Contains(key, StringComparer.Ordinal),
        "sales.profitability" => new[] { "from", "to", "storeId", "search", "pageSize", "dimension" }.Contains(key, StringComparer.Ordinal),
        _ => false
    };

    public static bool IsValidColumn(string reportId, string column) => reportId switch
    {
        "sales.analysis" => new[] { "number", "postedAtUtc", "store", "customer", "lines", "total" }.Contains(column, StringComparer.Ordinal),
        "inventory.availability" => new[] { "product", "store", "unit", "quantity", "expiry", "batch", "status" }.Contains(column, StringComparer.Ordinal),
        "sales.legacy-activity" => new[] { "type", "source", "insertedAt", "customer", "store", "cashier", "insertActor", "lines", "mapped" }.Contains(column, StringComparer.Ordinal),
        "inventory.valuation" => new[] { "product", "store", "unit", "quantity", "expiry", "costStatus", "value", "sellable", "source" }.Contains(column, StringComparer.Ordinal),
        "sales.cogs" => new[] { "metric", "value", "coverage", "unknown" }.Contains(column, StringComparer.Ordinal),
        "sales.profitability" => new[] { "label", "invoices", "netSales", "netCogs", "grossProfit", "margin", "coverage" }.Contains(column, StringComparer.Ordinal),
        _ => false
    };

    public static bool CanUseFilter(string reportId, string key, ISet<string> permissions) =>
        IsValidFilter(reportId, key) && (key != "customerId" || permissions.Contains("customers.view"));

    public static bool CanUseColumn(string reportId, string column, ISet<string> permissions) =>
        IsValidColumn(reportId, column) && (column != "customer" || permissions.Contains("customers.view"));
}
