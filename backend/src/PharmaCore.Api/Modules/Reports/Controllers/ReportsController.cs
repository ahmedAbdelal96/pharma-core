using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.Reports.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Controllers;

[ApiController, Route("api/reports")]
public sealed class ReportsController(IReportsService reports, IOwnerAlertsService ownerAlerts, IAuditService audit) : ControllerBase
{
    [HttpGet("inventory/slow-moving"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.SlowMovingResponse> SlowMoving([FromQuery] DTOs.SlowMovingRequest request, CancellationToken ct)
        => reports.SlowMovingAsync(request, ct);
    [HttpGet("owner-alerts"), RequirePermission("reports.owner-alerts.view")]
    public Task<DTOs.OwnerAlertsResponse> OwnerAlerts(CancellationToken ct) => ownerAlerts.GetAsync(ct);

    [HttpGet("dashboard"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ReportDashboardResponse> Dashboard([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? bucket, CancellationToken ct) => reports.DashboardAsync(from, to, bucket, ct);

    [HttpGet("employees"), RequirePermission("reports.employee.view"), RequirePermission("employees.list.view")]
    public Task<IReadOnlyList<DTOs.ReportEmployeePerformance>> Employees([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => reports.EmployeePerformanceAsync(from, to, ct);

    [HttpGet("financial-summary"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("customers.financial.view"), RequirePermission("purchases.financial.view")]
    public Task<DTOs.ReportFinancialSummary> FinancialSummary(CancellationToken ct) => reports.FinancialSummaryAsync(ct);

    [HttpGet("financial-categories"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.FinancialCategoryActivityResult> FinancialCategories([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.FinancialCategoriesAsync(from, to, storeId, accountId, kind, search, page, pageSize, ct);

    [HttpGet("financial-categories/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportFinancialCategories([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("financial.categories", reports.ExportFinancialCategoriesCsvAsync(from, to, storeId, accountId, kind, search, ct), ct);

    [HttpGet("financial-categories/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportFinancialCategoriesXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("financial.categories", "المصروفات والإيرادات حسب التصنيف", reports.ExportFinancialCategoriesCsvAsync(from, to, storeId, accountId, kind, search, ct), ct);

    [HttpGet("financial-shifts"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.CashierShiftReportResult> CashierShifts([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.CashierShiftReportAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, page, pageSize, ct);

    [HttpGet("financial-shifts/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCashierShifts([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("financial.cashier-shifts", reports.ExportCashierShiftReportCsvAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, ct), ct);

    [HttpGet("financial-shifts/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCashierShiftsXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("financial.cashier-shifts", "ورديات الكاشير وفروق الدرج", reports.ExportCashierShiftReportCsvAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, ct), ct);

    [HttpGet("payment-fees"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesPaymentFeeResult> PaymentFees([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.PaymentFeesAsync(from, to, storeId, accountId, search, page, pageSize, ct);

    [HttpGet("payment-fees/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportPaymentFees([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("financial.payment-fees", reports.ExportPaymentFeesCsvAsync(from, to, storeId, accountId, search, ct), ct);

    [HttpGet("payment-fees/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportPaymentFeesXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("financial.payment-fees", "رسوم الدفع المحفوظة على المبيعات", reports.ExportPaymentFeesCsvAsync(from, to, storeId, accountId, search, ct), ct);

    [HttpGet("sales-discounts-overrides"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesDiscountOverrideResult> SalesDiscountOverrides([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.SalesDiscountOverridesAsync(from, to, storeId, search, page, pageSize, ct);

    [HttpGet("sales-discounts-overrides/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesDiscountOverrides([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("sales.discounts-overrides", reports.ExportSalesDiscountOverridesCsvAsync(from, to, storeId, search, ct), ct);

    [HttpGet("sales-discounts-overrides/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesDiscountOverridesXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("sales.discounts-overrides", "الخصومات وتجاوزات سعر البيع حسب المستخدم", reports.ExportSalesDiscountOverridesCsvAsync(from, to, storeId, search, ct), ct);

    [HttpGet("financial-activity"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public async Task<IActionResult> FinancialActivity([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return Ok(await reports.FinancialActivityAsync(from, to, storeId, accountId, search, movementType, page, pageSize, ct, includeOwnerCapital));
    }

    [HttpGet("financial-activity/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportFinancialActivity([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, CancellationToken ct)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return await ExportAsync("financial.activity", reports.ExportFinancialActivityCsvAsync(from, to, storeId, accountId, search, movementType, ct, includeOwnerCapital), ct);
    }

    [HttpGet("financial-activity/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportFinancialActivityXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, CancellationToken ct)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return await ExportExcelAsync("financial.activity", "حركة الحسابات المالية", reports.ExportFinancialActivityCsvAsync(from, to, storeId, accountId, search, movementType, ct, includeOwnerCapital), ct);
    }

    [HttpGet("costing-summary"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CostingSummaryResponse> CostingSummary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => reports.CostingSummaryAsync(from, to, storeId, ct);

    [HttpGet("costing-summary/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCostingSummary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => ExportAsync("sales.cogs", reports.ExportCostingSummaryCsvAsync(from, to, storeId, ct), ct);

    [HttpGet("costing-summary/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCostingSummaryXlsx([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => ExportExcelAsync("sales.cogs", "تكلفة المبيعات", reports.ExportCostingSummaryCsvAsync(from, to, storeId, ct), ct);

    [HttpGet("cost-of-sales/groups"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CostOfSalesResponse> CostOfSales([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => reports.CostOfSalesAsync(request, ct);

    [HttpGet("cost-of-sales/groups/details"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CostOfSalesGroupDetailsResponse> CostOfSalesDetails([FromQuery] DTOs.CostOfSalesGroupDetailsRequest request, CancellationToken ct)
        => reports.CostOfSalesGroupDetailsAsync(request, ct);

    [HttpGet("cost-of-sales/groups/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCostOfSales([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => ExportAsync("sales.cogs_grouped", reports.ExportCostOfSalesCsvAsync(request, ct), ct);

    [HttpGet("cost-of-sales/groups/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCostOfSalesXlsx([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.cogs_grouped", "تكلفة البضاعة المباعة", reports.ExportCostOfSalesCsvAsync(request, ct), ct);

    [HttpGet("inventory-losses"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.InventoryLossesResponse> InventoryLosses([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
        => reports.InventoryLossesAsync(request, ct);

    [HttpGet("inventory-losses/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportInventoryLosses([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
    {
        var csv = await reports.ExportInventoryLossesCsvAsync(request, ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "inventory.losses_csv_export", "SUCCESS", ResourceType: "report", ResourceId: "inventory.losses"), ct);
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"pharmacore-inventory-losses-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [HttpGet("inventory-losses/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportInventoryLossesXlsx([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.losses", "هالك المخزون", reports.ExportInventoryLossesCsvAsync(request, ct), ct);

    [HttpGet("inventory-valuation"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.InventoryValuationResponse> InventoryValuation([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
        => reports.InventoryValuationAsync(request, ct);

    [HttpGet("inventory-valuation/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportInventoryValuation([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
    {
        var csv = await reports.ExportInventoryValuationCsvAsync(request, ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "inventory.valuation_csv_export", "SUCCESS", ResourceType: "report", ResourceId: "inventory.valuation"), ct);
        return File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", $"pharmacore-inventory-valuation-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [HttpGet("inventory-valuation/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportInventoryValuationXlsx([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.valuation", "تقييم المخزون الحالي", reports.ExportInventoryValuationCsvAsync(request, ct), ct);

    [HttpGet("operating-result"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view")]
    public Task<DTOs.OperatingResultResponse> OperatingResult([FromQuery] DTOs.OperatingResultRequest request, CancellationToken ct)
        => reports.OperatingResultAsync(request, ct);

    [HttpGet("operating-result/categories/{categoryId:guid}/details"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view")]
    public Task<DTOs.OperatingResultDetailsResponse> OperatingResultDetails(Guid categoryId, [FromQuery] int year, [FromQuery] int month, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.OperatingResultDetailsAsync(year, month, categoryId, page, pageSize, ct);

    [HttpGet("operating-result/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportOperatingResult([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => ExportAsync("financial.operating-result", reports.ExportOperatingResultCsvAsync(year, month, ct), ct);

    [HttpGet("operating-result/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportOperatingResultXlsx([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => ExportExcelAsync("financial.operating-result", "نتيجة التشغيل الشهرية", reports.ExportOperatingResultCsvAsync(year, month, ct), ct);

    [HttpGet("migration-summary"), RequirePermission("reports.migration.view"), RequirePermission("legacy.staging.view")]
    public Task<DTOs.ReportMigrationSummary> MigrationSummary(CancellationToken ct) => reports.MigrationSummaryAsync(ct);

    [HttpGet("inventory"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<IReadOnlyList<DTOs.ReportStockRow>> Inventory([FromQuery] Guid? storeId, [FromQuery] string? search, [FromQuery] int limit = 100, CancellationToken ct = default) => reports.StockAsync(storeId, search, limit, ct);

    [HttpGet("accounts"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view")]
    public Task<IReadOnlyList<DTOs.ReportAccountRow>> Accounts(CancellationToken ct) => reports.AccountsAsync(ct);

    [HttpGet("suppliers/outstanding"), RequirePermission("reports.financial.view"), RequirePermission("suppliers.view"), RequirePermission("purchases.financial.view")]
    public Task<IReadOnlyList<DTOs.ReportSupplierPayableRow>> SupplierBalances([FromQuery] int limit = 100, CancellationToken ct = default) => reports.SupplierBalancesAsync(limit, ct);

    [HttpGet("customers/outstanding"), RequirePermission("reports.financial.view"), RequirePermission("customers.view"), RequirePermission("customers.financial.view")]
    public Task<IReadOnlyList<DTOs.ReportCustomerReceivableRow>> CustomerBalances([FromQuery] int limit = 100, CancellationToken ct = default) => reports.CustomerBalancesAsync(limit, ct);

    [HttpGet("catalog"), Authorize]
    public Task<IReadOnlyList<DTOs.ReportDefinitionResponse>> Catalog(CancellationToken ct) =>
        reports.CatalogAsync(User.FindAll("permission").Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal), ct);

    [HttpGet("stores"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view")]
    public Task<IReadOnlyList<DTOs.ReportStoreOption>> StoreOptions(CancellationToken ct) => reports.StoreOptionsAsync(ct);

    [HttpGet("customers"), RequirePermission("reports.operational.view"), RequirePermission("customers.view")]
    public Task<IReadOnlyList<DTOs.ReportCustomerOption>> CustomerOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default) => reports.CustomerOptionsAsync(search, selectedId, limit, ct);

    [HttpGet("sales-analysis"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public async Task<IActionResult> SalesAnalysis([FromQuery] DTOs.SalesAnalysisRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        if (request.CustomerId.HasValue && !permissions.Contains("customers.view")) return Forbid();
        var result = await reports.SalesAnalysisAsync(request, ct, permissions.Contains("customers.view"));
        return Ok(result);
    }

    [HttpGet("sales-analysis/groups"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public async Task<IActionResult> SalesGroups([FromQuery] DTOs.SalesGroupedRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        if (request.CustomerId.HasValue && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Customer", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Employee", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("employees.list.view")) return Forbid();
        if (string.Equals(request.Dimension, "PaymentMethod", StringComparison.OrdinalIgnoreCase)
            && (!await HasPermission("reports.financial.view", ct) || !await HasPermission("cash.summary.view", ct))) return Forbid();
        return Ok(await reports.SalesGroupsAsync(request, ct, permissions.Contains("customers.view"), permissions.Contains("employees.list.view")));
    }

    [HttpGet("sales-analysis/groups/details"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public async Task<IActionResult> SalesGroupDetails([FromQuery] DTOs.SalesGroupDetailsRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        if (request.CustomerId.HasValue && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Customer", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Employee", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("employees.list.view")) return Forbid();
        if (string.Equals(request.Dimension, "PaymentMethod", StringComparison.OrdinalIgnoreCase)
            && (!await HasPermission("reports.financial.view", ct) || !await HasPermission("cash.summary.view", ct))) return Forbid();
        return Ok(await reports.SalesGroupDetailsAsync(request, ct, permissions.Contains("customers.view"), permissions.Contains("employees.list.view")));
    }

    [HttpGet("sales-analysis/groups/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesGroups([FromQuery] DTOs.SalesGroupedRequest request, CancellationToken ct) => ExportSalesGroupsAsync(request, ct, false);

    [HttpGet("sales-analysis/groups/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesGroupsXlsx([FromQuery] DTOs.SalesGroupedRequest request, CancellationToken ct) => ExportSalesGroupsAsync(request, ct, true);

    [HttpGet("stock-availability"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.StockAvailabilityResponse> StockAvailability([FromQuery] DTOs.StockAvailabilityRequest request, CancellationToken ct) => reports.StockAvailabilityAsync(request, ct);

    [HttpGet("inventory/expiry"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ExpiryReportResponse> ExpiryReport([FromQuery] DTOs.ExpiryReportRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        return reports.ExpiryReportAsync(request, permissions.Contains("reports.cost.view"), permissions.Contains("suppliers.view"), ct);
    }

    [HttpGet("inventory/expiry/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportExpiry([FromQuery] DTOs.ExpiryReportRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        return ExportAsync("inventory.expiry", reports.ExportExpiryCsvAsync(request, permissions.Contains("reports.cost.view"), permissions.Contains("suppliers.view"), ct), ct);
    }

    [HttpGet("inventory/expiry/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportExpiryXlsx([FromQuery] DTOs.ExpiryReportRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        return ExportExcelAsync("inventory.expiry", "تقرير الصلاحية والتشغيلات", reports.ExportExpiryCsvAsync(request, permissions.Contains("reports.cost.view"), permissions.Contains("suppliers.view"), ct), ct);
    }

    [HttpGet("inventory/expiry/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportExpiryPdf([FromQuery] DTOs.ExpiryReportRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        var bytes = await reports.ExportExpiryPdfAsync(request, permissions.Contains("reports.cost.view"), permissions.Contains("suppliers.view"), ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "inventory.expiry_pdf_export", "SUCCESS", ResourceType: "report", ResourceId: "inventory.expiry"), ct);
        return File(bytes, "application/pdf", $"pharmacore-inventory-expiry-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.pdf");
    }

    [HttpGet("stock-availability/groups"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.InventoryGroupedResponse> InventoryGroups([FromQuery] DTOs.InventoryGroupedRequest request, CancellationToken ct) => reports.InventoryGroupsAsync(request, ct);

    [HttpGet("stock-availability/groups/details"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.StockAvailabilityResponse> InventoryGroupDetails([FromQuery] DTOs.InventoryGroupDetailsRequest request, CancellationToken ct) => reports.InventoryGroupDetailsAsync(request, ct);

    [HttpGet("stock-availability/groups/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportInventoryGroups([FromQuery] DTOs.InventoryGroupedRequest request, CancellationToken ct) => ExportAsync("inventory.availability_grouped", reports.ExportInventoryGroupsCsvAsync(request, ct), ct);

    [HttpGet("stock-availability/groups/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportInventoryGroupsXlsx([FromQuery] DTOs.InventoryGroupedRequest request, CancellationToken ct) => ExportExcelAsync("inventory.availability_grouped", "الأرصدة المجمعة", reports.ExportInventoryGroupsCsvAsync(request, ct), ct);

    [HttpGet("historical-sales"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.HistoricalSalesResponse> HistoricalSales([FromQuery] DTOs.HistoricalSalesRequest request, CancellationToken ct) => reports.HistoricalSalesAsync(request, ct);

    [HttpGet("historical-sales/groups"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.HistoricalSalesGroupedResponse> HistoricalSalesGroups([FromQuery] DTOs.HistoricalSalesGroupedRequest request, CancellationToken ct) => reports.HistoricalSalesGroupsAsync(request, ct);

    [HttpGet("historical-sales/groups/details"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.HistoricalSalesResponse> HistoricalSalesGroupDetails([FromQuery] DTOs.HistoricalSalesGroupDetailsRequest request, CancellationToken ct) => reports.HistoricalSalesGroupDetailsAsync(request, ct);

    [HttpGet("historical-sales/groups/export.csv"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalGroups([FromQuery] DTOs.HistoricalSalesGroupedRequest request, CancellationToken ct) => ExportAsync("sales.legacy-activity_grouped", reports.ExportHistoricalGroupsCsvAsync(request, ct), ct);

    [HttpGet("historical-sales/groups/export.xlsx"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalGroupsXlsx([FromQuery] DTOs.HistoricalSalesGroupedRequest request, CancellationToken ct) => ExportExcelAsync("sales.legacy-activity_grouped", "نشاط المصدر المجمع", reports.ExportHistoricalGroupsCsvAsync(request, ct), ct);

    [HttpGet("historical-sales/coverage"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.HistoricalSalesCoverageResponse> HistoricalSalesCoverage(CancellationToken ct) => reports.HistoricalSalesCoverageAsync(ct);

    [HttpGet("preferences"), Authorize]
    public Task<DTOs.ReportPreferencesResponse> Preferences(CancellationToken ct) =>
        reports.GetUserPreferencesAsync(AuthenticatedUserId(), CurrentPermissions(), ct);

    [HttpPut("preferences"), Authorize]
    public Task<DTOs.ReportPreferencesResponse> UpdatePreferences([FromBody] DTOs.ReportPreferencesRequest request, CancellationToken ct) =>
        reports.UpdateUserPreferencesAsync(AuthenticatedUserId(), CurrentPermissions(), request, ct);

    [HttpGet("sales-analysis/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesAnalysis([FromQuery] DTOs.SalesAnalysisRequest request, CancellationToken ct) => ExportSalesAnalysisAsync(request, ct);

    [HttpGet("stock-availability/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportStock([FromQuery] DTOs.StockAvailabilityRequest request, CancellationToken ct) => ExportAsync("inventory.availability", reports.ExportStockCsvAsync(request, ct), ct);

    [HttpGet("historical-sales/export.csv"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalSales([FromQuery] DTOs.HistoricalSalesRequest request, CancellationToken ct) => ExportAsync("sales.legacy-activity", reports.ExportHistoricalSalesCsvAsync(request, ct), ct);

    [HttpGet("sales-analysis/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesAnalysisXlsx([FromQuery] DTOs.SalesAnalysisRequest request, CancellationToken ct) => ExportSalesAnalysisXlsxAsync(request, ct);

    [HttpGet("stock-availability/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportStockXlsx([FromQuery] DTOs.StockAvailabilityRequest request, CancellationToken ct) => ExportExcelAsync("inventory.availability", "الأرصدة والصلاحية", reports.ExportStockCsvAsync(request, ct), ct);

    [HttpGet("historical-sales/export.xlsx"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalSalesXlsx([FromQuery] DTOs.HistoricalSalesRequest request, CancellationToken ct) => ExportExcelAsync("sales.legacy-activity", "نشاط المبيعات القديمة", reports.ExportHistoricalSalesCsvAsync(request, ct), ct);

    [HttpGet("sales/export.csv"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportSales([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        if (!await HasPermission("reports.operational.view", ct) || !await HasPermission("sales.receipt.reprint", ct) || !await HasPermission("inventory.stores.view", ct)) return Forbid();
        var csv = await reports.ExportSalesCsvAsync(from, to, ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "sales_csv_export", "SUCCESS", ResourceType: "sales_report", Reason: $"{from:yyyy-MM-dd}..{to:yyyy-MM-dd}"), ct);
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"pharmacore-sales-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }

    private async Task<IActionResult> ExportAsync(string reportId, Task<string> csvTask, CancellationToken ct)
    {
        var csv = await csvTask;
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", reportId + "_csv_export", "SUCCESS", ResourceType: "report", ResourceId: reportId), ct);
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"pharmacore-{reportId.Replace('.', '-')}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.csv");
    }

    private async Task<IActionResult> ExportSalesAnalysisAsync(DTOs.SalesAnalysisRequest request, CancellationToken ct)
    {
        var includeCustomers = CurrentPermissions().Contains("customers.view");
        if (request.CustomerId.HasValue && !includeCustomers) return Forbid();
        return await ExportAsync("sales.analysis", reports.ExportSalesAnalysisCsvAsync(request, ct, includeCustomers), ct);
    }

    private async Task<IActionResult> ExportSalesAnalysisXlsxAsync(DTOs.SalesAnalysisRequest request, CancellationToken ct)
    {
        var includeCustomers = CurrentPermissions().Contains("customers.view");
        if (request.CustomerId.HasValue && !includeCustomers) return Forbid();
        return await ExportExcelAsync("sales.analysis", "تحليل المبيعات", reports.ExportSalesAnalysisCsvAsync(request, ct, includeCustomers), ct);
    }

    private async Task<IActionResult> ExportSalesGroupsAsync(DTOs.SalesGroupedRequest request, CancellationToken ct, bool excel)
    {
        var permissions = CurrentPermissions();
        if (request.CustomerId.HasValue && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Customer", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Employee", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("employees.list.view")) return Forbid();
        if (string.Equals(request.Dimension, "PaymentMethod", StringComparison.OrdinalIgnoreCase)
            && (!await HasPermission("reports.financial.view", ct) || !await HasPermission("cash.summary.view", ct))) return Forbid();
        var csv = reports.ExportSalesGroupsCsvAsync(request, ct, permissions.Contains("customers.view"), permissions.Contains("employees.list.view"));
        return excel ? await ExportExcelAsync("sales.analysis_grouped", "تحليل المبيعات المجمع", csv, ct) : await ExportAsync("sales.analysis_grouped", csv, ct);
    }

    private async Task<IActionResult> ExportExcelAsync(string reportId, string title, Task<string> csvTask, CancellationToken ct)
    {
        var csv = await csvTask;
        var filterLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["from"] = "من", ["to"] = "إلى", ["storeId"] = "المخزن", ["customerId"] = "العميل",
            ["status"] = "حالة الرصيد", ["expiringAfter"] = "الصلاحية من", ["expiringBefore"] = "الصلاحية إلى",
            ["insertedFrom"] = "إدخال المصدر من", ["insertedTo"] = "إدخال المصدر إلى", ["sourceTable"] = "نوع المستند",
            ["search"] = "بحث", ["groupBy"] = "التجميع", ["productId"] = "الصنف",
            ["bucket"] = "حالة الصلاحية", ["horizonDays"] = "قرب الانتهاء خلال (يوم)", ["expiryFrom"] = "الصلاحية من", ["expiryTo"] = "الصلاحية إلى", ["includeZero"] = "شامل المثبت بصفر"
        };
        var appliedFilters = Request.Query.Where(pair => filterLabels.ContainsKey(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
            .Select(pair => $"{filterLabels[pair.Key]}: {pair.Value}").ToArray();
        var filters = appliedFilters.Length == 0 ? "بدون فلاتر إضافية" : string.Join(" · ", appliedFilters);
        var bytes = PharmaCore.Api.Modules.Reports.Services.ReportWorkbookBuilder.Build(title, filters, csv);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", reportId + "_xlsx_export", "SUCCESS", ResourceType: "report", ResourceId: reportId), ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"pharmacore-{reportId.Replace('.', '-')}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.xlsx");
    }

    private async Task<bool> HasPermission(string permission, CancellationToken ct)
    {
        var auth = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
        var result = await auth.AuthorizeAsync(User, resource: null, PharmaCore.Api.Common.Authorization.PermissionPolicyProvider.Prefix + permission);
        return result.Succeeded && !ct.IsCancellationRequested;
    }

    private static bool IsOwnerCapitalFilter(string? movementType) => movementType is not null
        && (string.Equals(movementType, "OwnerCapital", StringComparison.OrdinalIgnoreCase)
            || string.Equals(movementType, "OwnerContribution", StringComparison.OrdinalIgnoreCase)
            || string.Equals(movementType, "OwnerWithdrawal", StringComparison.OrdinalIgnoreCase));

    private Guid AuthenticatedUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
        ? userId
        : throw new UnauthorizedAccessException("تعذر تحديد الحساب الحالي.");

    private ISet<string> CurrentPermissions() => User.FindAll("permission").Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
}
