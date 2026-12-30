using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Static allow-listed report definitions. New definitions are not advertised until their query is usable.</summary>
public static class ReportRegistry
{
    private static readonly ReportDefinitionResponse[] Definitions =
    [
        new("sales.analysis", 1, "تحليل المبيعات", "Sales analysis", "تابع فواتير البيع المرحلة خلال فترة وحدد الأصناف أو العملاء المرتبطين بها.", "sales", "chart", "/reports/sales", ["reports.operational.view", "sales.receipt.reprint", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("inventory.availability", 1, "الأرصدة والصلاحية", "Stock availability", "راجع الرصيد حسب الصنف والمخزن والوحدة والصلاحية المسجلة.", "inventory", "boxes", "/reports/stock", ["reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("inventory.expiry", 1, "تقرير الصلاحية والتشغيلات", "Expiry and batch risk", "الأصناف المنتهية وقربت تنتهي خلال فترة تختارها، بالكمية والوحدة والتشغيلة، مع فصل اللي بدون تاريخ صلاحية مثبت.", "inventory", "boxes", "/reports/expiry", ["reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PDF", "PRINT"]),
        new("inventory.slow-moving", 1, "الأصناف بطيئة الحركة", "Slow moving stock", "أصناف قابلة للبيع لم تسجل حركة بيع حديثة، مع فصل الأصناف التي لا يوجد لها تاريخ بيع موثق.", "inventory", "boxes", "/reports/slow-moving", ["reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["PRINT"]),
        new("sales.legacy-activity", 1, "نشاط المبيعات القديمة", "Historical sales activity", "استعرض مستندات المصدر القديم وعدد سطورها والروابط التي تم التحقق منها، دون اعتبارها مبيعات تشغيلية.", "history", "history", "/reports/history", ["reports.migration.view", "sales.receipt.reprint", "employees.list.view", "customers.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("inventory.losses", 1, "هالك المخزون", "Inventory losses", "راجع حركات الهالك المرحلة حسب السبب والقيمة المعروفة، مع إظهار التكلفة غير المحسومة بوضوح.", "inventory", "loss", "/reports/inventory-losses", ["reports.cost.view", "reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV"]),
        new("inventory.valuation", 1, "تقييم المخزون الحالي", "Current inventory valuation", "راجع قيمة طبقات التكلفة الحالية المعروفة مع فصل الرصيد القابل للبيع والتكلفة غير المحسومة.", "inventory", "coins", "/reports/inventory-valuation", ["reports.cost.view", "reports.operational.view", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("sales.cogs", 1, "تكلفة البضاعة المباعة", "Cost of goods sold", "راجع تكلفة البيع المعروفة وعكس تكلفة المرتجعات وتغطية التكلفة للفترة.", "sales", "coins", "/reports/cost-of-sales", ["reports.cost.view", "reports.financial.view", "reports.operational.view", "sales.receipt.reprint", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("sales.profitability", 1, "الربحية الإجمالية", "Gross profitability", "قارن قيمة البيع بعد المرتجعات بتكلفة البيع المؤكدة مع إظهار التغطية غير المكتملة.", "sales", "chart", "/reports/profitability", ["reports.cost.view", "reports.financial.view", "reports.operational.view", "sales.receipt.reprint", "inventory.stock.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("financial.operating-result", 1, "نتيجة التشغيل الشهرية", "Monthly operating result", "تابع صافي المبيعات والتكلفة والمصروفات والمرتبات والهالك والدخل التشغيلي مع كشف البيانات غير المكتملة.", "financial", "chart", "/reports/operating-result", ["reports.cost.view", "reports.financial.view", "reports.operational.view", "sales.receipt.reprint", "inventory.stock.view", "inventory.stores.view", "employees.salary.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("financial.activity", 1, "حركة الحسابات المالية", "Financial activity", "راجع المقبوضات والمدفوعات والمصروفات ورسوم الدفع خلال فترة محددة.", "financial", "wallet", "/reports/financial-activity", ["reports.financial.view", "cash.summary.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("financial.owner-capital", 1, "مساهمات المالك وسحوباته", "Owner capital movements", "راجع مساهمات المالك وسحوباته حسب الحساب والمستخدم والفترة، بمعزل عن الدخل والمصروف التشغيلي.", "financial", "wallet", "/reports/owner-capital", ["reports.financial.view", "cash.summary.view", "cash.balances.view", "cash.owner-capital.manage", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("financial.categories", 1, "المصروفات والإيرادات حسب التصنيف", "Expense and income categories", "قارن المستندات المرحلة والعكس وصافي المصروف أو الإيراد الآخر حسب التصنيف.", "financial", "wallet", "/reports/financial-categories", ["reports.financial.view", "cash.summary.view", "cash.balances.view", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"]),
        new("financial.cashier-shifts", 1, "ورديات الكاشير وفروق الدرج", "Cashier shifts and drawer variances", "راجع عد الافتتاح والتقفيل المتوقع والفعلي وفروق الدرج دون إنشاء حركات مالية.", "financial", "wallet-cards", "/reports/financial-shifts", ["reports.financial.view", "cash.balances.view", "cash.shift.review", "inventory.stores.view"], true, ["CSV", "XLSX"]),
        new("financial.payment-fees", 1, "رسوم الدفع على المبيعات", "Sales payment fee snapshots", "راجع رسوم كل تخصيص دفع كما تم حفظها وقت البيع، مع فصل رسوم العميل عن مصروف الصيدلية.", "financial", "wallet", "/reports/payment-fees", ["reports.financial.view", "cash.summary.view", "cash.payment-fee.manage", "sales.receipt.reprint", "inventory.stores.view"], true, ["CSV", "XLSX"]),
        new("sales.discounts-overrides", 1, "الخصومات وتجاوزات السعر", "Sales discounts and price overrides", "راجع الخصم المسجل وفروق السعر حسب المستخدم، على سطور البيع المرحلة فقط.", "sales", "chart", "/reports/sales-discounts-overrides", ["reports.financial.view", "reports.operational.view", "reports.employee.view", "sales.receipt.reprint", "inventory.stores.view"], true, ["CSV", "XLSX", "PRINT"])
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
        "inventory.slow-moving" => new[] { "periodDays", "storeId", "page", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "inventory.expiry" => new[] { "search", "storeId", "bucket", "horizonDays", "expiryFrom", "expiryTo", "includeZero", "sortBy", "sortDirection", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "sales.legacy-activity" => new[] { "sourceTable", "insertedFrom", "insertedTo", "customerId", "storeId", "productId", "search", "sortBy", "sortDirection", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "inventory.valuation" => new[] { "storeId", "search", "costStatus", "pageSize", "sortBy", "sortDirection" }.Contains(key, StringComparer.Ordinal),
        "sales.cogs" => new[] { "from", "to", "storeId" }.Contains(key, StringComparer.Ordinal),
        "sales.profitability" => new[] { "from", "to", "storeId", "search", "pageSize", "dimension" }.Contains(key, StringComparer.Ordinal),
        "financial.operating-result" => new[] { "year", "month", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "financial.activity" => new[] { "from", "to", "storeId", "accountId", "search", "movementType", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "financial.owner-capital" => new[] { "from", "to", "storeId", "accountId", "search", "movementType", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "financial.payment-fees" => new[] { "from", "to", "storeId", "accountId", "search", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "sales.discounts-overrides" => new[] { "from", "to", "storeId", "search", "pageSize" }.Contains(key, StringComparer.Ordinal),
        "financial.categories" => new[] { "from", "to", "storeId", "accountId", "search", "kind", "pageSize" }.Contains(key, StringComparer.Ordinal),
        _ => false
    };

    public static bool IsValidColumn(string reportId, string column) => reportId switch
    {
        "sales.analysis" => new[] { "number", "postedAtUtc", "store", "customer", "lines", "total" }.Contains(column, StringComparer.Ordinal),
        "inventory.availability" => new[] { "product", "store", "unit", "quantity", "expiry", "batch", "status" }.Contains(column, StringComparer.Ordinal),
        "inventory.slow-moving" => new[] { "product", "store", "unit", "quantity", "periodSales", "lifetimeSales", "lastSale", "status" }.Contains(column, StringComparer.Ordinal),
        "inventory.expiry" => new[] { "product", "store", "quantity", "expiry", "daysRemaining", "bucket", "batch", "sellable", "supplier", "cost" }.Contains(column, StringComparer.Ordinal),
        "sales.legacy-activity" => new[] { "type", "source", "insertedAt", "customer", "store", "cashier", "insertActor", "lines", "mapped" }.Contains(column, StringComparer.Ordinal),
        "inventory.valuation" => new[] { "product", "store", "unit", "quantity", "expiry", "costStatus", "value", "sellable", "source" }.Contains(column, StringComparer.Ordinal),
        "sales.cogs" => new[] { "metric", "value", "coverage", "unknown" }.Contains(column, StringComparer.Ordinal),
        "sales.profitability" => new[] { "label", "invoices", "netSales", "netCogs", "grossProfit", "margin", "coverage" }.Contains(column, StringComparer.Ordinal),
        "financial.operating-result" => new[] { "component", "amount", "status", "category", "document", "businessDate", "entryKind" }.Contains(column, StringComparer.Ordinal),
        "financial.activity" => new[] { "businessDate", "account", "movementType", "classification", "amount", "source", "reason", "actor" }.Contains(column, StringComparer.Ordinal),
        "financial.owner-capital" => new[] { "businessDate", "account", "movementType", "classification", "amount", "source", "reason", "actor" }.Contains(column, StringComparer.Ordinal),
        "financial.payment-fees" => new[] { "businessDate", "invoice", "account", "method", "amount", "fee", "customerFee", "pharmacyFee", "policy", "reason", "actor" }.Contains(column, StringComparer.Ordinal),
        "sales.discounts-overrides" => new[] { "actor", "invoices", "lines", "discount", "overrideCount", "overrideDelta" }.Contains(column, StringComparer.Ordinal),
        "financial.categories" => new[] { "kind", "category", "documentCount", "reversedDocumentCount", "originalAmount", "reversalAmount", "netAmount" }.Contains(column, StringComparer.Ordinal),
        _ => false
    };

    public static bool CanUseFilter(string reportId, string key, ISet<string> permissions) =>
        IsValidFilter(reportId, key) && (key != "customerId" || permissions.Contains("customers.view"));

    public static bool CanUseColumn(string reportId, string column, ISet<string> permissions) =>
        IsValidColumn(reportId, column)
        && (column != "customer" || permissions.Contains("customers.view"))
        && (column != "supplier" || permissions.Contains("suppliers.view"))
        && (column != "cost" || permissions.Contains("reports.cost.view"));
}
