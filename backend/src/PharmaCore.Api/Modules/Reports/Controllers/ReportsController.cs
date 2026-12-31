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
        => reports.SlowMovingAsync(request, CurrentPermissions(), ct);

    [HttpGet("inventory/slow-moving/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSlowMovingCsv([FromQuery] DTOs.SlowMovingRequest request, CancellationToken ct)
        => ExportAsync("inventory.slow-moving", reports.ExportSlowMovingCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/slow-moving/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSlowMovingXlsx([FromQuery] DTOs.SlowMovingRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.slow-moving", "الأصناف بطيئة الحركة", reports.ExportSlowMovingCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/slow-moving/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSlowMovingPdf([FromQuery] DTOs.SlowMovingRequest request, CancellationToken ct)
        => ExportPdfAsync("inventory.slow-moving", reports.ExportSlowMovingPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/stock-movements"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.StockMovementsResponse> StockMovements([FromQuery] DTOs.StockMovementsRequest request, CancellationToken ct)
        => reports.StockMovementsAsync(request, CurrentPermissions(), ct);

    [HttpGet("inventory/stock-movements/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportStockMovementsCsv([FromQuery] DTOs.StockMovementsRequest request, CancellationToken ct)
        => ExportAsync("inventory.stock-movements", reports.ExportStockMovementsCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/stock-movements/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportStockMovementsXlsx([FromQuery] DTOs.StockMovementsRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.stock-movements", "كارت حركة الصنف", reports.ExportStockMovementsCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/stock-movements/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportStockMovementsPdf([FromQuery] DTOs.StockMovementsRequest request, CancellationToken ct)
        => ExportPdfAsync("inventory.stock-movements", reports.ExportStockMovementsPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/stocktake-variances"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.StocktakeVariancesResponse> StocktakeVariances([FromQuery] DTOs.StocktakeVariancesRequest request, CancellationToken ct)
        => reports.StocktakeVariancesAsync(request, CurrentPermissions(), ct);

    [HttpGet("inventory/stocktake-variances/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportStocktakeVariancesCsv([FromQuery] DTOs.StocktakeVariancesRequest request, CancellationToken ct)
        => ExportAsync("inventory.stocktake-variances", reports.ExportStocktakeVariancesCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/stocktake-variances/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportStocktakeVariancesXlsx([FromQuery] DTOs.StocktakeVariancesRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.stocktake-variances", "فروق الجرد", reports.ExportStocktakeVariancesCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/stocktake-variances/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportStocktakeVariancesPdf([FromQuery] DTOs.StocktakeVariancesRequest request, CancellationToken ct)
        => ExportPdfAsync("inventory.stocktake-variances", reports.ExportStocktakeVariancesPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/shortages"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ShortagesReportResponse> ShortagesReport([FromQuery] DTOs.ShortagesReportRequest request, CancellationToken ct)
        => reports.ShortagesReportAsync(request, CurrentPermissions(), ct);

    [HttpGet("inventory/shortages/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportShortagesCsv([FromQuery] DTOs.ShortagesReportRequest request, CancellationToken ct)
        => ExportAsync("inventory.shortages", reports.ExportShortagesCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/shortages/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportShortagesXlsx([FromQuery] DTOs.ShortagesReportRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.shortages", "النواقص واقتراح الطلب", reports.ExportShortagesCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory/shortages/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportShortagesPdf([FromQuery] DTOs.ShortagesReportRequest request, CancellationToken ct)
        => ExportPdfAsync("inventory.shortages", reports.ExportShortagesPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("account-options"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view")]
    public Task<IReadOnlyList<DTOs.ReportAccountOptionDto>> AccountOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.AccountOptionsAsync(search, selectedId, limit, ct);

    [HttpGet("employee-entity-options"), RequirePermission("employees.list.view")]
    public Task<IReadOnlyList<DTOs.ReportEmployeeEntityOptionDto>> EmployeeEntityOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.EmployeeEntityOptionsAsync(search, selectedId, limit, ct);

    [HttpGet("financial-category-options"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view")]
    public Task<IReadOnlyList<DTOs.ReportFinancialCategoryOptionDto>> FinancialCategoryOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.FinancialCategoryOptionsAsync(search, selectedId, limit, ct);

    [HttpGet("financial/cash-position"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CashPositionResponse> CashPosition([FromQuery] DTOs.CashPositionRequest request, CancellationToken ct)
        => reports.CashPositionAsync(request, CurrentPermissions(), ct);
    [HttpGet("financial/cash-position/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashPositionCsv([FromQuery] DTOs.CashPositionRequest request, CancellationToken ct)
        => ExportAsync("financial.cash-position", reports.ExportCashPositionCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/cash-position/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashPositionXlsx([FromQuery] DTOs.CashPositionRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.cash-position", "مركز النقدية وتقفيل الحسابات", reports.ExportCashPositionCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/cash-position/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashPositionPdf([FromQuery] DTOs.CashPositionRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.cash-position", reports.ExportCashPositionPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("financial/cashflow"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CashflowResponse> Cashflow([FromQuery] DTOs.CashflowRequest request, CancellationToken ct)
        => reports.CashflowAsync(request, CurrentPermissions(), ct);
    [HttpGet("financial/cashflow/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashflowCsv([FromQuery] DTOs.CashflowRequest request, CancellationToken ct)
        => ExportAsync("financial.cashflow", reports.ExportCashflowCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/cashflow/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashflowXlsx([FromQuery] DTOs.CashflowRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.cashflow", "التدفق النقدي", reports.ExportCashflowCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/cashflow/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashflowPdf([FromQuery] DTOs.CashflowRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.cashflow", reports.ExportCashflowPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("financial/account-statement"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.AccountStatementResponse> AccountStatement([FromQuery] DTOs.AccountStatementRequest request, CancellationToken ct)
        => reports.AccountStatementAsync(request, CurrentPermissions(), ct);
    [HttpGet("financial/account-statement/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportAccountStatementCsv([FromQuery] DTOs.AccountStatementRequest request, CancellationToken ct)
        => ExportAsync("financial.account-statement", reports.ExportAccountStatementCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/account-statement/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportAccountStatementXlsx([FromQuery] DTOs.AccountStatementRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.account-statement", "كشف حسابات النقدية", reports.ExportAccountStatementCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/account-statement/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportAccountStatementPdf([FromQuery] DTOs.AccountStatementRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.account-statement", reports.ExportAccountStatementPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("financial/expenses-income"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ExpensesIncomeResponse> ExpensesIncome([FromQuery] DTOs.ExpensesIncomeRequest request, CancellationToken ct)
        => reports.ExpensesIncomeAsync(request, CurrentPermissions(), ct);
    [HttpGet("financial/expenses-income/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportExpensesIncomeCsv([FromQuery] DTOs.ExpensesIncomeRequest request, CancellationToken ct)
        => ExportAsync("financial.expenses-income", reports.ExportExpensesIncomeCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/expenses-income/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportExpensesIncomeXlsx([FromQuery] DTOs.ExpensesIncomeRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.expenses-income", "المصروفات والإيرادات الأخرى", reports.ExportExpensesIncomeCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/expenses-income/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportExpensesIncomePdf([FromQuery] DTOs.ExpensesIncomeRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.expenses-income", reports.ExportExpensesIncomePdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("financial/salaries"), RequirePermission("reports.financial.view"), RequirePermission("employees.salary.view"), RequirePermission("employees.list.view")]
    public Task<DTOs.SalariesReportResponse> SalariesReport([FromQuery] DTOs.SalariesReportRequest request, CancellationToken ct)
        => reports.SalariesReportAsync(request, CurrentPermissions(), ct);
    [HttpGet("financial/salaries/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("employees.salary.view"), RequirePermission("employees.list.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalariesReportCsv([FromQuery] DTOs.SalariesReportRequest request, CancellationToken ct)
        => ExportAsync("financial.salaries", reports.ExportSalariesCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/salaries/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("employees.salary.view"), RequirePermission("employees.list.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalariesReportXlsx([FromQuery] DTOs.SalariesReportRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.salaries", "المرتبات", reports.ExportSalariesCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/salaries/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("employees.salary.view"), RequirePermission("employees.list.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalariesReportPdf([FromQuery] DTOs.SalariesReportRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.salaries", reports.ExportSalariesPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("financial/shifts"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ShiftsReportResponse> ShiftsReport([FromQuery] DTOs.ShiftsReportRequest request, CancellationToken ct)
        => reports.ShiftsReportAsync(request, CurrentPermissions(), ct);
    [HttpGet("financial/shifts/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportShiftsReportCsv([FromQuery] DTOs.ShiftsReportRequest request, CancellationToken ct)
        => ExportAsync("financial.cashier-shifts", reports.ExportShiftsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/shifts/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportShiftsReportXlsx([FromQuery] DTOs.ShiftsReportRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.cashier-shifts", "ورديات الكاشير وفروق الدرج", reports.ExportShiftsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("financial/shifts/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportShiftsReportPdf([FromQuery] DTOs.ShiftsReportRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.cashier-shifts", reports.ExportShiftsPdfAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("owner-alerts"), RequirePermission("reports.owner-alerts.view")]
    public Task<DTOs.OwnerAlertsResponse> OwnerAlerts(CancellationToken ct) => ownerAlerts.GetAsync(ct);

    [HttpGet("dashboard"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ReportDashboardResponse> Dashboard([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? bucket, CancellationToken ct) => reports.DashboardAsync(from, to, bucket, ct);

    [HttpGet("owner-dashboard"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.OwnerDashboardResponse> OwnerDashboard([FromQuery] DTOs.OwnerDashboardRequest request, CancellationToken ct)
        => reports.OwnerDashboardAsync(request, CurrentPermissions(), ct);

    [HttpGet("owner-dashboard/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOwnerDashboardCsv([FromQuery] DTOs.OwnerDashboardRequest request, CancellationToken ct)
        => ExportAsync("owner.dashboard", reports.ExportOwnerDashboardCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("owner-dashboard/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOwnerDashboardXlsx([FromQuery] DTOs.OwnerDashboardRequest request, CancellationToken ct)
        => ExportExcelAsync("owner.dashboard", "لوحة متابعة الصيدلية", reports.ExportOwnerDashboardCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("owner-dashboard/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public async Task<IActionResult> ExportOwnerDashboardPdf([FromQuery] DTOs.OwnerDashboardRequest request, CancellationToken ct)
    {
        var bytes = await reports.ExportOwnerDashboardPdfAsync(request, CurrentPermissions(), ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "owner.dashboard_pdf_export", "SUCCESS", ResourceType: "report", ResourceId: "owner.dashboard"), ct);
        return File(bytes, "application/pdf", $"pharmacore-owner-dashboard-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.pdf");
    }

    [HttpGet("employees"), RequirePermission("reports.employee.view"), RequirePermission("employees.list.view")]
    public Task<IReadOnlyList<DTOs.ReportEmployeePerformance>> Employees([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => reports.EmployeePerformanceAsync(from, to, ct);

    // Filter options include inactive/historical actors; either identity permission is enough.
    [HttpGet("employee-options"), RequireAnyPermission("employees.list.view", "reports.employee.view")]
    public Task<IReadOnlyList<DTOs.ReportEmployeeOption>> EmployeeOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.EmployeeOptionsAsync(search, selectedId, limit, ct);

    [HttpGet("financial-summary"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("customers.financial.view"), RequirePermission("purchases.financial.view")]
    public Task<DTOs.ReportFinancialSummary> FinancialSummary(CancellationToken ct) => reports.FinancialSummaryAsync(ct);

    [HttpGet("financial-categories"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.FinancialCategoryActivityResult> FinancialCategories([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.FinancialCategoriesAsync(from, to, storeId, accountId, kind, search, page, pageSize, ct);

    [HttpGet("financial-categories/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportFinancialCategories([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("financial.categories", reports.ExportFinancialCategoriesCsvAsync(from, to, storeId, accountId, kind, search, ct), ct);

    [HttpGet("financial-categories/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportFinancialCategoriesXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("financial.categories", "المصروفات والإيرادات حسب التصنيف", reports.ExportFinancialCategoriesCsvAsync(from, to, storeId, accountId, kind, search, ct), ct);

    [HttpGet("financial-shifts"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.CashierShiftReportResult> CashierShifts([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.CashierShiftReportAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, page, pageSize, ct);

    [HttpGet("financial-shifts/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashierShifts([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("financial.cashier-shifts", reports.ExportCashierShiftReportCsvAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, ct), ct);

    [HttpGet("financial-shifts/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashierShiftsXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("financial.cashier-shifts", "ورديات الكاشير وفروق الدرج", reports.ExportCashierShiftReportCsvAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, ct), ct);

    [HttpGet("payment-fees"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesPaymentFeeResult> PaymentFees([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.PaymentFeesAsync(from, to, storeId, accountId, search, page, pageSize, ct);

    [HttpGet("payment-fees/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPaymentFees([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("financial.payment-fees", reports.ExportPaymentFeesCsvAsync(from, to, storeId, accountId, search, ct), ct);

    [HttpGet("payment-fees/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPaymentFeesXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("financial.payment-fees", "رسوم الدفع المحفوظة على المبيعات", reports.ExportPaymentFeesCsvAsync(from, to, storeId, accountId, search, ct), ct);

    [HttpGet("sales-discounts-overrides"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesDiscountOverrideResult> SalesDiscountOverrides([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.SalesDiscountOverridesAsync(from, to, storeId, search, page, pageSize, ct);

    [HttpGet("sales-discounts-overrides/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDiscountOverrides([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, CancellationToken ct)
        => ExportAsync("sales.discounts-overrides", reports.ExportSalesDiscountOverridesCsvAsync(from, to, storeId, search, ct), ct);

    [HttpGet("sales-discounts-overrides/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDiscountOverridesXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, CancellationToken ct)
        => ExportExcelAsync("sales.discounts-overrides", "الخصومات وتجاوزات سعر البيع حسب المستخدم", reports.ExportSalesDiscountOverridesCsvAsync(from, to, storeId, search, ct), ct);

    // R9 sales detail / returns / discounts / payment mix / held sales.
    [HttpGet("sales-detail"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.SalesDetailResponse> SalesDetail([FromQuery] DTOs.SalesDetailRequest request, CancellationToken ct)
        => reports.SalesDetailAsync(request, CurrentPermissions(), ct);
    [HttpGet("sales-detail/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDetail([FromQuery] DTOs.SalesDetailRequest request, CancellationToken ct)
        => ExportAsync("sales.detail", reports.ExportSalesDetailCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("sales-detail/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDetailXlsx([FromQuery] DTOs.SalesDetailRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.detail", "تفاصيل المبيعات", reports.ExportSalesDetailCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("sales-detail/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDetailPdf([FromQuery] DTOs.SalesDetailRequest request, CancellationToken ct)
        => ExportPdfAsync("sales.detail", reports.ExportSalesDetailPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("sales-returns"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.SalesReturnsResponse> SalesReturns([FromQuery] DTOs.SalesReturnsRequest request, CancellationToken ct)
        => reports.SalesReturnsAsync(request, CurrentPermissions(), ct);
    [HttpGet("sales-returns/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesReturns([FromQuery] DTOs.SalesReturnsRequest request, CancellationToken ct)
        => ExportAsync("sales.returns", reports.ExportSalesReturnsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("sales-returns/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesReturnsXlsx([FromQuery] DTOs.SalesReturnsRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.returns", "مرتجعات البيع", reports.ExportSalesReturnsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("sales-returns/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesReturnsPdf([FromQuery] DTOs.SalesReturnsRequest request, CancellationToken ct)
        => ExportPdfAsync("sales.returns", reports.ExportSalesReturnsPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("sales-discounts"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.SalesDiscountsResponse> SalesDiscounts([FromQuery] DTOs.SalesDiscountsRequest request, CancellationToken ct)
        => reports.SalesDiscountsAsync(request, CurrentPermissions(), ct);
    [HttpGet("sales-discounts/details"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.SalesDiscountLinesResponse> SalesDiscountLines([FromQuery] DTOs.SalesDiscountsRequest request, [FromQuery] string? groupKey, CancellationToken ct)
        => reports.SalesDiscountLinesAsync(request, groupKey, CurrentPermissions(), ct);
    [HttpGet("sales-discounts/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDiscounts([FromQuery] DTOs.SalesDiscountsRequest request, CancellationToken ct)
        => ExportAsync("sales.discounts-overrides", reports.ExportSalesDiscountsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("sales-discounts/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDiscountsXlsx([FromQuery] DTOs.SalesDiscountsRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.discounts-overrides", "الخصومات وتجاوزات السعر", reports.ExportSalesDiscountsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("sales-discounts/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDiscountsPdf([FromQuery] DTOs.SalesDiscountsRequest request, CancellationToken ct)
        => ExportPdfAsync("sales.discounts-overrides", reports.ExportSalesDiscountsPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("payment-mix"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.PaymentMixResponse> PaymentMix([FromQuery] DTOs.PaymentMixRequest request, CancellationToken ct)
        => reports.PaymentMixAsync(request, CurrentPermissions(), ct);
    [HttpGet("payment-mix/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPaymentMix([FromQuery] DTOs.PaymentMixRequest request, CancellationToken ct)
        => ExportAsync("sales.payment-mix", reports.ExportPaymentMixCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("payment-mix/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPaymentMixXlsx([FromQuery] DTOs.PaymentMixRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.payment-mix", "طرق الدفع ورسومها", reports.ExportPaymentMixCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("payment-mix/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPaymentMixPdf([FromQuery] DTOs.PaymentMixRequest request, CancellationToken ct)
        => ExportPdfAsync("sales.payment-mix", reports.ExportPaymentMixPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("held-sales"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.HeldSalesResponse> HeldSales([FromQuery] DTOs.HeldSalesRequest request, CancellationToken ct)
        => reports.HeldSalesAsync(request, CurrentPermissions(), ct);
    [HttpGet("held-sales/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHeldSales([FromQuery] DTOs.HeldSalesRequest request, CancellationToken ct)
        => ExportAsync("sales.held", reports.ExportHeldSalesCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("held-sales/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHeldSalesXlsx([FromQuery] DTOs.HeldSalesRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.held", "الفواتير المعلقة", reports.ExportHeldSalesCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("held-sales/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHeldSalesPdf([FromQuery] DTOs.HeldSalesRequest request, CancellationToken ct)
        => ExportPdfAsync("sales.held", reports.ExportHeldSalesPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("customers"), RequirePermission("reports.operational.view"), RequirePermission("customers.view")]
    public Task<DTOs.CustomersReportResponse> CustomersReport([FromQuery] DTOs.CustomersReportRequest request, CancellationToken ct)
        => reports.CustomersReportAsync(request, CurrentPermissions(), ct);
    [HttpGet("customers/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomersReport([FromQuery] DTOs.CustomersReportRequest request, CancellationToken ct)
        => ExportAsync("customers.balances", reports.ExportCustomersReportCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customers/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomersReportXlsx([FromQuery] DTOs.CustomersReportRequest request, CancellationToken ct)
        => ExportExcelAsync("customers.balances", "العملاء وأرصدتهم", reports.ExportCustomersReportCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customers/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomersReportPdf([FromQuery] DTOs.CustomersReportRequest request, CancellationToken ct)
        => ExportPdfAsync("customers.balances", reports.ExportCustomersReportPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("customer-statement"), RequirePermission("reports.operational.view"), RequirePermission("customers.view")]
    public Task<DTOs.CustomerStatementResponse> CustomerStatement([FromQuery] DTOs.CustomerStatementRequest request, CancellationToken ct)
        => reports.CustomerStatementAsync(request, CurrentPermissions(), ct);
    [HttpGet("customer-statement/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerStatement([FromQuery] DTOs.CustomerStatementRequest request, CancellationToken ct)
        => ExportAsync("customers.statement", reports.ExportCustomerStatementCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customer-statement/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerStatementXlsx([FromQuery] DTOs.CustomerStatementRequest request, CancellationToken ct)
        => ExportExcelAsync("customers.statement", "كشف حساب عميل", reports.ExportCustomerStatementCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customer-statement/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerStatementPdf([FromQuery] DTOs.CustomerStatementRequest request, CancellationToken ct)
        => ExportPdfAsync("customers.statement", reports.ExportCustomerStatementPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("customer-aging"), RequirePermission("reports.operational.view"), RequirePermission("customers.view")]
    public Task<DTOs.CustomerAgingResponse> CustomerAging([FromQuery] DTOs.CustomerAgingRequest request, CancellationToken ct)
        => reports.CustomerAgingAsync(request, CurrentPermissions(), ct);
    [HttpGet("customer-aging/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerAging([FromQuery] DTOs.CustomerAgingRequest request, CancellationToken ct)
        => ExportAsync("customers.aging", reports.ExportCustomerAgingCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customer-aging/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerAgingXlsx([FromQuery] DTOs.CustomerAgingRequest request, CancellationToken ct)
        => ExportExcelAsync("customers.aging", "أعمار أرصدة العملاء", reports.ExportCustomerAgingCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customer-aging/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerAgingPdf([FromQuery] DTOs.CustomerAgingRequest request, CancellationToken ct)
        => ExportPdfAsync("customers.aging", reports.ExportCustomerAgingPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("suppliers"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view")]
    public Task<DTOs.SuppliersReportResponse> SuppliersReport([FromQuery] DTOs.SuppliersReportRequest request, CancellationToken ct)
        => reports.SuppliersReportAsync(request, CurrentPermissions(), ct);
    [HttpGet("suppliers/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSuppliersReport([FromQuery] DTOs.SuppliersReportRequest request, CancellationToken ct)
        => ExportAsync("suppliers.balances", reports.ExportSuppliersReportCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("suppliers/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSuppliersReportXlsx([FromQuery] DTOs.SuppliersReportRequest request, CancellationToken ct)
        => ExportExcelAsync("suppliers.balances", "الموردون وأرصدتهم", reports.ExportSuppliersReportCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("suppliers/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSuppliersReportPdf([FromQuery] DTOs.SuppliersReportRequest request, CancellationToken ct)
        => ExportPdfAsync("suppliers.balances", reports.ExportSuppliersReportPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("supplier-statement"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view")]
    public Task<DTOs.SupplierStatementResponse> SupplierStatement([FromQuery] DTOs.SupplierStatementRequest request, CancellationToken ct)
        => reports.SupplierStatementAsync(request, CurrentPermissions(), ct);
    [HttpGet("supplier-statement/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSupplierStatement([FromQuery] DTOs.SupplierStatementRequest request, CancellationToken ct)
        => ExportAsync("suppliers.statement", reports.ExportSupplierStatementCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("supplier-statement/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSupplierStatementXlsx([FromQuery] DTOs.SupplierStatementRequest request, CancellationToken ct)
        => ExportExcelAsync("suppliers.statement", "كشف حساب مورد", reports.ExportSupplierStatementCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("supplier-statement/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSupplierStatementPdf([FromQuery] DTOs.SupplierStatementRequest request, CancellationToken ct)
        => ExportPdfAsync("suppliers.statement", reports.ExportSupplierStatementPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("supplier-aging"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view")]
    public Task<DTOs.SupplierAgingResponse> SupplierAging([FromQuery] DTOs.SupplierAgingRequest request, CancellationToken ct)
        => reports.SupplierAgingAsync(request, CurrentPermissions(), ct);
    [HttpGet("supplier-aging/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSupplierAging([FromQuery] DTOs.SupplierAgingRequest request, CancellationToken ct)
        => ExportAsync("suppliers.aging", reports.ExportSupplierAgingCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("supplier-aging/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSupplierAgingXlsx([FromQuery] DTOs.SupplierAgingRequest request, CancellationToken ct)
        => ExportExcelAsync("suppliers.aging", "أعمار أرصدة الموردين", reports.ExportSupplierAgingCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("supplier-aging/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("suppliers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSupplierAgingPdf([FromQuery] DTOs.SupplierAgingRequest request, CancellationToken ct)
        => ExportPdfAsync("suppliers.aging", reports.ExportSupplierAgingPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("purchases-analysis"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.PurchasesAnalysisResponse> PurchasesAnalysis([FromQuery] DTOs.PurchasesAnalysisRequest request, CancellationToken ct)
        => reports.PurchasesAnalysisAsync(request, CurrentPermissions(), ct);
    [HttpGet("purchases-analysis/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchasesAnalysis([FromQuery] DTOs.PurchasesAnalysisRequest request, CancellationToken ct)
        => ExportAsync("purchases.analysis", reports.ExportPurchasesAnalysisCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("purchases-analysis/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchasesAnalysisXlsx([FromQuery] DTOs.PurchasesAnalysisRequest request, CancellationToken ct)
        => ExportExcelAsync("purchases.analysis", "تحليل المشتريات", reports.ExportPurchasesAnalysisCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("purchases-analysis/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchasesAnalysisPdf([FromQuery] DTOs.PurchasesAnalysisRequest request, CancellationToken ct)
        => ExportPdfAsync("purchases.analysis", reports.ExportPurchasesAnalysisPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("purchase-orders"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.PurchaseOrdersReportResponse> PurchaseOrdersReport([FromQuery] DTOs.PurchaseOrdersReportRequest request, CancellationToken ct)
        => reports.PurchaseOrdersReportAsync(request, CurrentPermissions(), ct);
    [HttpGet("purchase-orders/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchaseOrdersReport([FromQuery] DTOs.PurchaseOrdersReportRequest request, CancellationToken ct)
        => ExportAsync("purchases.orders", reports.ExportPurchaseOrdersCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("purchase-orders/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchaseOrdersReportXlsx([FromQuery] DTOs.PurchaseOrdersReportRequest request, CancellationToken ct)
        => ExportExcelAsync("purchases.orders", "طلبيات الشراء", reports.ExportPurchaseOrdersCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("purchase-orders/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchaseOrdersReportPdf([FromQuery] DTOs.PurchaseOrdersReportRequest request, CancellationToken ct)
        => ExportPdfAsync("purchases.orders", reports.ExportPurchaseOrdersPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("purchase-returns"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.PurchaseReturnsReportResponse> PurchaseReturnsReport([FromQuery] DTOs.PurchaseReturnsReportRequest request, CancellationToken ct)
        => reports.PurchaseReturnsReportAsync(request, CurrentPermissions(), ct);
    [HttpGet("purchase-returns/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchaseReturnsReport([FromQuery] DTOs.PurchaseReturnsReportRequest request, CancellationToken ct)
        => ExportAsync("purchases.returns", reports.ExportPurchaseReturnsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("purchase-returns/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchaseReturnsReportXlsx([FromQuery] DTOs.PurchaseReturnsReportRequest request, CancellationToken ct)
        => ExportExcelAsync("purchases.returns", "مرتجعات المشتريات", reports.ExportPurchaseReturnsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("purchase-returns/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPurchaseReturnsReportPdf([FromQuery] DTOs.PurchaseReturnsReportRequest request, CancellationToken ct)
        => ExportPdfAsync("purchases.returns", reports.ExportPurchaseReturnsPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("price-comparison"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view")]
    public Task<DTOs.PriceComparisonResponse> PriceComparison([FromQuery] DTOs.PriceComparisonRequest request, CancellationToken ct)
        => reports.PriceComparisonAsync(request, CurrentPermissions(), ct);
    [HttpGet("price-comparison/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPriceComparison([FromQuery] DTOs.PriceComparisonRequest request, CancellationToken ct)
        => ExportAsync("purchases.price-comparison", reports.ExportPriceComparisonCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("price-comparison/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPriceComparisonXlsx([FromQuery] DTOs.PriceComparisonRequest request, CancellationToken ct)
        => ExportExcelAsync("purchases.price-comparison", "مقارنة أسعار الموردين", reports.ExportPriceComparisonCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("price-comparison/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("purchases.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPriceComparisonPdf([FromQuery] DTOs.PriceComparisonRequest request, CancellationToken ct)
        => ExportPdfAsync("purchases.price-comparison", reports.ExportPriceComparisonPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("product-360"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.Product360Response> Product360([FromQuery] DTOs.Product360Request request, CancellationToken ct)
        => reports.Product360Async(request, CurrentPermissions(), ct);
    [HttpGet("product-360/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProduct360([FromQuery] DTOs.Product360Request request, CancellationToken ct)
        => ExportAsync("products.360", reports.ExportProduct360CsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("product-360/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProduct360Xlsx([FromQuery] DTOs.Product360Request request, CancellationToken ct)
        => ExportExcelAsync("products.360", "ملف الصنف 360", reports.ExportProduct360CsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("product-360/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProduct360Pdf([FromQuery] DTOs.Product360Request request, CancellationToken ct)
        => ExportPdfAsync("products.360", reports.ExportProduct360PdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("catalog-quality"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view")]
    public Task<DTOs.CatalogQualityResponse> CatalogQuality([FromQuery] DTOs.CatalogQualityRequest request, CancellationToken ct)
        => reports.CatalogQualityAsync(request, CurrentPermissions(), ct);
    [HttpGet("catalog-quality/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCatalogQuality([FromQuery] DTOs.CatalogQualityRequest request, CancellationToken ct)
        => ExportAsync("products.catalog-quality", reports.ExportCatalogQualityCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("catalog-quality/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCatalogQualityXlsx([FromQuery] DTOs.CatalogQualityRequest request, CancellationToken ct)
        => ExportExcelAsync("products.catalog-quality", "جودة بيانات الأصناف", reports.ExportCatalogQualityCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("catalog-quality/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportCatalogQualityPdf([FromQuery] DTOs.CatalogQualityRequest request, CancellationToken ct)
        => ExportPdfAsync("products.catalog-quality", reports.ExportCatalogQualityPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("price-changes"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view")]
    public Task<DTOs.PriceChangesResponse> PriceChanges([FromQuery] DTOs.PriceChangesRequest request, CancellationToken ct)
        => reports.PriceChangesAsync(request, CurrentPermissions(), ct);
    [HttpGet("price-changes/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportPriceChanges([FromQuery] DTOs.PriceChangesRequest request, CancellationToken ct)
        => ExportAsync("products.price-changes", reports.ExportPriceChangesCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("price-changes/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportPriceChangesXlsx([FromQuery] DTOs.PriceChangesRequest request, CancellationToken ct)
        => ExportExcelAsync("products.price-changes", "تغيرات أسعار الجمهور", reports.ExportPriceChangesCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("price-changes/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("products.catalog.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportPriceChangesPdf([FromQuery] DTOs.PriceChangesRequest request, CancellationToken ct)
        => ExportPdfAsync("products.price-changes", reports.ExportPriceChangesPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("supplier-options"), RequireAnyPermission("suppliers.view", "purchases.view")]
    public Task<IReadOnlyList<DTOs.ReportSupplierOptionDto>> SupplierOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.SupplierOptionsAsync(search, selectedId, limit, ct);
    [HttpGet("product-options"), RequireAnyPermission("purchases.view", "reports.operational.view")]
    public Task<IReadOnlyList<DTOs.ReportProductOptionDto>> ProductOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.ProductOptionsAsync(search, selectedId, limit, ct);
    [HttpGet("unit-options"), RequireAnyPermission("purchases.view", "reports.operational.view")]
    public Task<IReadOnlyList<DTOs.ReportUnitOptionDto>> UnitOptions([FromQuery] string? search, [FromQuery] Guid? selectedId, [FromQuery] int limit = 20, CancellationToken ct = default)
        => reports.UnitOptionsAsync(search, selectedId, limit, ct);

    [HttpGet("customer-collections"), RequirePermission("reports.operational.view"), RequirePermission("customers.view")]
    public Task<DTOs.CustomerCollectionsResponse> CustomerCollections([FromQuery] DTOs.CustomerCollectionsRequest request, CancellationToken ct)
        => reports.CustomerCollectionsAsync(request, CurrentPermissions(), ct);
    [HttpGet("customer-collections/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerCollections([FromQuery] DTOs.CustomerCollectionsRequest request, CancellationToken ct)
        => ExportAsync("customers.collections", reports.ExportCustomerCollectionsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customer-collections/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerCollectionsXlsx([FromQuery] DTOs.CustomerCollectionsRequest request, CancellationToken ct)
        => ExportExcelAsync("customers.collections", "تحصيلات وتوريدات العملاء", reports.ExportCustomerCollectionsCsvAsync(request, CurrentPermissions(), ct), ct);
    [HttpGet("customer-collections/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("customers.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCustomerCollectionsPdf([FromQuery] DTOs.CustomerCollectionsRequest request, CancellationToken ct)
        => ExportPdfAsync("customers.collections", reports.ExportCustomerCollectionsPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("financial-activity"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view")]
    public async Task<IActionResult> FinancialActivity([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return Ok(await reports.FinancialActivityAsync(from, to, storeId, accountId, search, movementType, page, pageSize, ct, includeOwnerCapital));
    }

    [HttpGet("financial-activity/export.csv"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public async Task<IActionResult> ExportFinancialActivity([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, CancellationToken ct)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return await ExportAsync("financial.activity", reports.ExportFinancialActivityCsvAsync(from, to, storeId, accountId, search, movementType, ct, includeOwnerCapital), ct);
    }

    [HttpGet("financial-activity/export.xlsx"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public async Task<IActionResult> ExportFinancialActivityXlsx([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, CancellationToken ct)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return await ExportExcelAsync("financial.activity", "حركة الحسابات المالية", reports.ExportFinancialActivityCsvAsync(from, to, storeId, accountId, search, movementType, ct, includeOwnerCapital), ct);
    }

    [HttpGet("costing-summary"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CostingSummaryResponse> CostingSummary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => reports.CostingSummaryAsync(from, to, storeId, ct);

    [HttpGet("costing-summary/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCostingSummary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => ExportAsync("sales.cogs", reports.ExportCostingSummaryCsvAsync(from, to, storeId, ct), ct);

    [HttpGet("costing-summary/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCostingSummaryXlsx([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => ExportExcelAsync("sales.cogs", "تكلفة المبيعات", reports.ExportCostingSummaryCsvAsync(from, to, storeId, ct), ct);

    [HttpGet("cost-of-sales/groups"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CostOfSalesResponse> CostOfSales([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => reports.CostOfSalesAsync(request, ct);

    [HttpGet("cost-of-sales/groups/details"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.CostOfSalesGroupDetailsResponse> CostOfSalesDetails([FromQuery] DTOs.CostOfSalesGroupDetailsRequest request, CancellationToken ct)
        => reports.CostOfSalesGroupDetailsAsync(request, ct);

    [HttpGet("cost-of-sales/groups/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCostOfSales([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => ExportAsync("sales.cogs_grouped", reports.ExportCostOfSalesCsvAsync(request, ct), ct);

    [HttpGet("cost-of-sales/groups/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCostOfSalesXlsx([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.cogs_grouped", "تكلفة البضاعة المباعة", reports.ExportCostOfSalesCsvAsync(request, ct), ct);

    [HttpGet("inventory-losses"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.InventoryLossesResponse> InventoryLosses([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
        => reports.InventoryLossesAsync(request, CurrentPermissions(), ct);

    [HttpGet("inventory-losses/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public async Task<IActionResult> ExportInventoryLosses([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
    {
        var csv = await reports.ExportInventoryLossesCsvAsync(request, CurrentPermissions(), ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "inventory.losses_csv_export", "SUCCESS", ResourceType: "report", ResourceId: "inventory.losses"), ct);
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"pharmacore-inventory-losses-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [HttpGet("inventory-losses/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportInventoryLossesXlsx([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.losses", "هالك المخزون", reports.ExportInventoryLossesCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory-losses/export.pdf"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportInventoryLossesPdf([FromQuery] DTOs.InventoryLossesRequest request, CancellationToken ct)
        => ExportPdfAsync("inventory.losses", reports.ExportInventoryLossesPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("inventory-valuation"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.InventoryValuationResponse> InventoryValuation([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
        => reports.InventoryValuationAsync(request, ct);

    [HttpGet("inventory-valuation/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public async Task<IActionResult> ExportInventoryValuation([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
    {
        var csv = await reports.ExportInventoryValuationCsvAsync(request, ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "inventory.valuation_csv_export", "SUCCESS", ResourceType: "report", ResourceId: "inventory.valuation"), ct);
        return File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", $"pharmacore-inventory-valuation-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [HttpGet("inventory-valuation/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportInventoryValuationXlsx([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
        => ExportExcelAsync("inventory.valuation", "تقييم المخزون الحالي", reports.ExportInventoryValuationCsvAsync(request, ct), ct);

    [HttpGet("inventory-valuation/export.pdf"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportInventoryValuationPdf([FromQuery] DTOs.InventoryValuationRequest request, CancellationToken ct)
        => ExportPdfAsync("inventory.valuation", reports.ExportInventoryValuationPdfAsync(request, ct), ct);

    // R15 profitability / operating period / profit-to-cash bridge. Cost,
    // profit, salary, owner-capital and identity sides are masked inside
    // the service without their permission (rows, totals and exports).
    [HttpGet("profitability"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ProfitabilityResponse> Profitability([FromQuery] DTOs.ProfitabilityRequest request, CancellationToken ct)
        => reports.ProfitabilityAsync(request, CurrentPermissions(), ct);

    [HttpGet("profitability/lines"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.ProfitabilityLinesResponse> ProfitabilityLines([FromQuery] DTOs.ProfitabilityLinesRequest request, CancellationToken ct)
        => reports.ProfitabilityLinesAsync(request, CurrentPermissions(), ct);

    [HttpGet("profitability/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProfitabilityCsv([FromQuery] DTOs.ProfitabilityRequest request, CancellationToken ct)
        => ExportAsync("sales.profitability", reports.ExportProfitabilityCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("profitability/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProfitabilityXlsx([FromQuery] DTOs.ProfitabilityRequest request, CancellationToken ct)
        => ExportExcelAsync("sales.profitability", "الربحية", reports.ExportProfitabilityCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("profitability/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProfitabilityPdf([FromQuery] DTOs.ProfitabilityRequest request, CancellationToken ct)
        => ExportPdfAsync("sales.profitability", reports.ExportProfitabilityPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("operating-period"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.OperatingPeriodResponse> OperatingPeriod([FromQuery] DTOs.OperatingPeriodRequest request, CancellationToken ct)
        => reports.OperatingPeriodAsync(request, CurrentPermissions(), ct);

    [HttpGet("operating-period/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOperatingPeriodCsv([FromQuery] DTOs.OperatingPeriodRequest request, CancellationToken ct)
        => ExportAsync("financial.operating-result", reports.ExportOperatingPeriodCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("operating-period/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOperatingPeriodXlsx([FromQuery] DTOs.OperatingPeriodRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.operating-result", "نتيجة تشغيل الفترة", reports.ExportOperatingPeriodCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("operating-period/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOperatingPeriodPdf([FromQuery] DTOs.OperatingPeriodRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.operating-result", reports.ExportOperatingPeriodPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("profit-cash-bridge"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view")]
    public Task<DTOs.ProfitCashBridgeResponse> ProfitCashBridge([FromQuery] DTOs.ProfitCashBridgeRequest request, CancellationToken ct)
        => reports.ProfitCashBridgeAsync(request, CurrentPermissions(), ct);

    [HttpGet("profit-cash-bridge/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProfitCashBridgeCsv([FromQuery] DTOs.ProfitCashBridgeRequest request, CancellationToken ct)
        => ExportAsync("financial.profit-cash-bridge", reports.ExportProfitCashBridgeCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("profit-cash-bridge/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProfitCashBridgeXlsx([FromQuery] DTOs.ProfitCashBridgeRequest request, CancellationToken ct)
        => ExportExcelAsync("financial.profit-cash-bridge", "من نتيجة التشغيل إلى النقدية", reports.ExportProfitCashBridgeCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("profit-cash-bridge/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("reports.financial.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportProfitCashBridgePdf([FromQuery] DTOs.ProfitCashBridgeRequest request, CancellationToken ct)
        => ExportPdfAsync("financial.profit-cash-bridge", reports.ExportProfitCashBridgePdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("operating-result"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view")]
    public Task<DTOs.OperatingResultResponse> OperatingResult([FromQuery] DTOs.OperatingResultRequest request, CancellationToken ct)
        => reports.OperatingResultAsync(request, ct);

    [HttpGet("operating-result/categories/{categoryId:guid}/details"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view")]
    public Task<DTOs.OperatingResultDetailsResponse> OperatingResultDetails(Guid categoryId, [FromQuery] int year, [FromQuery] int month, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => reports.OperatingResultDetailsAsync(year, month, categoryId, page, pageSize, ct);

    [HttpGet("operating-result/export.csv"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOperatingResult([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => ExportAsync("financial.operating-result", reports.ExportOperatingResultCsvAsync(year, month, ct), ct);

    [HttpGet("operating-result/export.xlsx"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("employees.salary.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportOperatingResultXlsx([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => ExportExcelAsync("financial.operating-result", "نتيجة التشغيل الشهرية", reports.ExportOperatingResultCsvAsync(year, month, ct), ct);


    [HttpGet("employee-activity"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("inventory.stores.view")]
    public Task<DTOs.EmployeeActivityResponse> EmployeeActivity([FromQuery] DTOs.EmployeeActivityRequest request, CancellationToken ct)
        => reports.EmployeeActivityAsync(request, CurrentPermissions(), ct);

    [HttpGet("employee-activity/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportEmployeeActivityCsv([FromQuery] DTOs.EmployeeActivityRequest request, CancellationToken ct)
        => ExportAsync("employees.activity", reports.ExportEmployeeActivityCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("employee-activity/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportEmployeeActivityXlsx([FromQuery] DTOs.EmployeeActivityRequest request, CancellationToken ct)
        => ExportExcelAsync("employees.activity", "نشاط الموظفين والمستخدمين", reports.ExportEmployeeActivityCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("employee-activity/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportEmployeeActivityPdf([FromQuery] DTOs.EmployeeActivityRequest request, CancellationToken ct)
        => ExportPdfAsync("employees.activity", reports.ExportEmployeeActivityPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("audit-exceptions"), RequirePermission("reports.operational.view"), RequirePermission("identity.audit.view")]
    public Task<DTOs.AuditExceptionsResponse> AuditExceptions([FromQuery] DTOs.AuditExceptionsRequest request, CancellationToken ct)
        => reports.AuditExceptionsAsync(request, CurrentPermissions(), ct);

    [HttpGet("audit-exceptions/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("identity.audit.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportAuditExceptionsCsv([FromQuery] DTOs.AuditExceptionsRequest request, CancellationToken ct)
        => ExportAsync("audit.exceptions", reports.ExportAuditExceptionsCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("audit-exceptions/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("identity.audit.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportAuditExceptionsXlsx([FromQuery] DTOs.AuditExceptionsRequest request, CancellationToken ct)
        => ExportExcelAsync("audit.exceptions", "استثناءات التدقيق", reports.ExportAuditExceptionsCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("audit-exceptions/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("identity.audit.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportAuditExceptionsPdf([FromQuery] DTOs.AuditExceptionsRequest request, CancellationToken ct)
        => ExportPdfAsync("audit.exceptions", reports.ExportAuditExceptionsPdfAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("data-quality"), RequirePermission("reports.operational.view"), RequirePermission("duplicates.review")]
    public Task<DTOs.DataQualityResponse> DataQuality([FromQuery] DTOs.DataQualityRequest request, CancellationToken ct)
        => reports.DataQualityAsync(request, CurrentPermissions(), ct);

    [HttpGet("data-quality/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("duplicates.review"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportDataQualityCsv([FromQuery] DTOs.DataQualityRequest request, CancellationToken ct)
        => ExportAsync("quality.data", reports.ExportDataQualityCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("data-quality/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("duplicates.review"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportDataQualityXlsx([FromQuery] DTOs.DataQualityRequest request, CancellationToken ct)
        => ExportExcelAsync("quality.data", "المكررات وجودة البيانات ومطابقة القديم", reports.ExportDataQualityCsvAsync(request, CurrentPermissions(), ct), ct);

    [HttpGet("data-quality/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("duplicates.review"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportDataQualityPdf([FromQuery] DTOs.DataQualityRequest request, CancellationToken ct)
        => ExportPdfAsync("quality.data", reports.ExportDataQualityPdfAsync(request, CurrentPermissions(), ct), ct);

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

    [HttpGet("customer-options"), RequirePermission("reports.operational.view"), RequirePermission("customers.view")]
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

    [HttpGet("inventory/expiry/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportExpiry([FromQuery] DTOs.ExpiryReportRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        return ExportAsync("inventory.expiry", reports.ExportExpiryCsvAsync(request, permissions.Contains("reports.cost.view"), permissions.Contains("suppliers.view"), ct), ct);
    }

    [HttpGet("inventory/expiry/export.xlsx"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportExpiryXlsx([FromQuery] DTOs.ExpiryReportRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        return ExportExcelAsync("inventory.expiry", "تقرير الصلاحية والتشغيلات", reports.ExportExpiryCsvAsync(request, permissions.Contains("reports.cost.view"), permissions.Contains("suppliers.view"), ct), ct);
    }

    [HttpGet("inventory/expiry/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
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

    [HttpGet("sales-analysis/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportSalesAnalysisPdf([FromQuery] DTOs.SalesAnalysisRequest request, CancellationToken ct)
    {
        var includeCustomers = CurrentPermissions().Contains("customers.view");
        if (request.CustomerId.HasValue && !includeCustomers) return Forbid();
        var bytes = await reports.ExportSalesAnalysisPdfAsync(request, ct, includeCustomers);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "sales.analysis_pdf_export", "SUCCESS", ResourceType: "report", ResourceId: "sales.analysis"), ct);
        return File(bytes, "application/pdf", $"pharmacore-sales-analysis-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.pdf");
    }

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


    // R17: PDF parity for every report. These reuse the exact full-filtered
    // CSV definition (same rows/totals/sort) through one generic PDF builder.
    [HttpGet("stock-availability/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportStockPdf([FromQuery] DTOs.StockAvailabilityRequest request, CancellationToken ct)
        => ExportCsvPdfAsync("inventory.availability", "الأرصدة والصلاحية", reports.ExportStockCsvAsync(request, ct), ct);
    [HttpGet("stock-availability/groups/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportInventoryGroupsPdf([FromQuery] DTOs.InventoryGroupedRequest request, CancellationToken ct)
        => ExportCsvPdfAsync("inventory.availability_grouped", "الأرصدة حسب المجموعة", reports.ExportInventoryGroupsCsvAsync(request, ct), ct);
    [HttpGet("sales-analysis/groups/export.pdf"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportSalesGroupsPdf([FromQuery] DTOs.SalesGroupedRequest request, CancellationToken ct)
    {
        var permissions = CurrentPermissions();
        if (request.CustomerId.HasValue && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Customer", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("customers.view")) return Forbid();
        if (string.Equals(request.Dimension, "Employee", StringComparison.OrdinalIgnoreCase) && !permissions.Contains("employees.list.view")) return Forbid();
        if (string.Equals(request.Dimension, "PaymentMethod", StringComparison.OrdinalIgnoreCase)
            && (!await HasPermission("reports.financial.view", ct) || !await HasPermission("cash.summary.view", ct))) return Forbid();
        return await ExportCsvPdfAsync("sales.analysis_grouped", "تحليل المبيعات المجمع",
            reports.ExportSalesGroupsCsvAsync(request, ct, permissions.Contains("customers.view"), permissions.Contains("employees.list.view")), ct);
    }
    [HttpGet("historical-sales/export.pdf"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalSalesPdf([FromQuery] DTOs.HistoricalSalesRequest request, CancellationToken ct)
        => ExportCsvPdfAsync("sales.legacy-activity", "نشاط المبيعات القديمة", reports.ExportHistoricalSalesCsvAsync(request, ct), ct);
    [HttpGet("historical-sales/groups/export.pdf"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("customers.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalGroupsPdf([FromQuery] DTOs.HistoricalSalesGroupedRequest request, CancellationToken ct)
        => ExportCsvPdfAsync("sales.legacy-activity_grouped", "نشاط المصدر المجمع", reports.ExportHistoricalGroupsCsvAsync(request, ct), ct);
    [HttpGet("financial-activity/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public async Task<IActionResult> ExportFinancialActivityPdf([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, [FromQuery] string? movementType, CancellationToken ct)
    {
        var includeOwnerCapital = await HasPermission("cash.owner-capital.manage", ct);
        if (IsOwnerCapitalFilter(movementType) && !includeOwnerCapital) return Forbid();
        return await ExportCsvPdfAsync("financial.activity", "حركة الحسابات المالية",
            reports.ExportFinancialActivityCsvAsync(from, to, storeId, accountId, search, movementType, ct, includeOwnerCapital), ct);
    }
    [HttpGet("financial-categories/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.balances.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportFinancialCategoriesPdf([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? kind, [FromQuery] string? search, CancellationToken ct)
        => ExportCsvPdfAsync("financial.categories", "المصروفات والإيرادات حسب التصنيف", reports.ExportFinancialCategoriesCsvAsync(from, to, storeId, accountId, kind, search, ct), ct);
    [HttpGet("financial-shifts/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("cash.shift.review"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCashierShiftsPdf([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? status, [FromQuery] bool discrepanciesOnly, [FromQuery] string? search, CancellationToken ct)
        => ExportCsvPdfAsync("financial.cashier-shifts", "ورديات الكاشير وفروق الدرج", reports.ExportCashierShiftReportCsvAsync(from, to, storeId, accountId, status, discrepanciesOnly, search, ct), ct);
    [HttpGet("payment-fees/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("cash.summary.view"), RequirePermission("cash.payment-fee.manage"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportPaymentFeesPdf([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] Guid? accountId, [FromQuery] string? search, CancellationToken ct)
        => ExportCsvPdfAsync("financial.payment-fees", "رسوم الدفع على المبيعات", reports.ExportPaymentFeesCsvAsync(from, to, storeId, accountId, search, ct), ct);
    [HttpGet("sales-discounts-overrides/export.pdf"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("reports.employee.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportSalesDiscountOverridesPdf([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? storeId, [FromQuery] string? search, CancellationToken ct)
        => ExportCsvPdfAsync("sales.discounts-overrides", "الخصومات وتجاوزات السعر", reports.ExportSalesDiscountOverridesCsvAsync(from, to, storeId, search, ct), ct);
    [HttpGet("costing-summary/export.pdf"), RequirePermission("reports.cost.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCostingSummaryPdf([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, CancellationToken ct)
        => ExportCsvPdfAsync("sales.cogs", "تكلفة المبيعات", reports.ExportCostingSummaryCsvAsync(from, to, storeId, ct), ct);
    [HttpGet("cost-of-sales/groups/export.pdf"), RequirePermission("reports.cost.view"), RequirePermission("reports.financial.view"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("inventory.stock.view"), RequirePermission("inventory.stores.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportCostOfSalesPdf([FromQuery] DTOs.CostOfSalesRequest request, CancellationToken ct)
        => ExportCsvPdfAsync("sales.cogs_grouped", "تكلفة البضاعة المباعة", reports.ExportCostOfSalesCsvAsync(request, ct), ct);

    private async Task<IActionResult> ExportCsvPdfAsync(string reportId, string title, Task<string> csvTask, CancellationToken ct)
    {
        var csv = await csvTask;
        var filters = string.Join(" · ", Request.Query
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value) && pair.Key is not ("page" or "pageSize"))
            .Select(pair => $"{pair.Key}: {pair.Value}"));
        var bytes = await reports.ExportGenericPdfAsync(title, filters, csv, ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", reportId + "_pdf_export", "SUCCESS", ResourceType: "report", ResourceId: reportId), ct);
        return File(bytes, "application/pdf", $"pharmacore-{reportId.Replace('.', '-')}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.pdf");
    }

    private async Task<IActionResult> ExportPdfAsync(string reportId, Task<byte[]> pdfTask, CancellationToken ct)
    {
        var bytes = await pdfTask;
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", reportId + "_pdf_export", "SUCCESS", ResourceType: "report", ResourceId: reportId), ct);
        return File(bytes, "application/pdf", $"pharmacore-{reportId.Replace('.', '-')}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.pdf");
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
            ["from"] = "من", ["to"] = "إلى", ["storeId"] = "المخزن", ["customerId"] = "العميل", ["employeeUserId"] = "الموظف", ["settlement"] = "التسوية", ["paymentMethod"] = "طريقة الدفع", ["method"] = "طريقة الدفع", ["accountId"] = "الحساب", ["groupBy"] = "التجميع", ["status"] = "الحالة", ["disposition"] = "حالة مخزون المرتجع", ["refundMethod"] = "طريقة رد المبلغ", ["hasInvoice"] = "بفاتورة أصلية", ["search"] = "بحث", ["sortBy"] = "الترتيب", ["sortDirection"] = "اتجاه الترتيب",
            ["expiringAfter"] = "الصلاحية من", ["expiringBefore"] = "الصلاحية إلى",
            ["insertedFrom"] = "إدخال المصدر من", ["insertedTo"] = "إدخال المصدر إلى", ["sourceTable"] = "نوع المستند",
            ["productId"] = "الصنف", ["supplierId"] = "المورد", ["unitId"] = "الوحدة", ["paymentMode"] = "طريقة الشراء", ["financialState"] = "الحالة المالية", ["direction"] = "اتجاه الرصيد", ["limitState"] = "حالة الحد", ["activity"] = "النشاط", ["kind"] = "النوع", ["asOf"] = "كما في", ["includeUndated"] = "شامل بدون تاريخ عمل",
            ["issue"] = "المشكلة", ["severity"] = "الخطورة", ["lifecycle"] = "حالة الصنف", ["source"] = "المصدر", ["bucket"] = "حالة الصلاحية", ["horizonDays"] = "قرب الانتهاء خلال (يوم)", ["expiryFrom"] = "الصلاحية من", ["expiryTo"] = "الصلاحية إلى", ["includeZero"] = "شامل المثبت بصفر", ["period"] = "الفترة", ["productSearch"] = "بحث الأصناف", ["productSortBy"] = "ترتيب الأصناف", ["productSortDirection"] = "اتجاه الترتيب", ["linkStatus"] = "حالة الربط", ["module"] = "الوحدة", ["action"] = "العملية", ["result"] = "النتيجة", ["resourceType"] = "نوع السجل", ["exceptionsOnly"] = "استثناءات بس", ["section"] = "القسم", ["entityType"] = "النوع"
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
