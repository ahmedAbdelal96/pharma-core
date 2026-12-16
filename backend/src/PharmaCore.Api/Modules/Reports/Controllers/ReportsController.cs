using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.Reports.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Controllers;

[ApiController, Route("api/reports")]
public sealed class ReportsController(IReportsService reports, IAuditService audit) : ControllerBase
{
    [HttpGet("dashboard"), RequirePermission("reports.operational.view")]
    public Task<DTOs.ReportDashboardResponse> Dashboard([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? bucket, CancellationToken ct) => reports.DashboardAsync(from, to, bucket, ct);

    [HttpGet("employees"), RequirePermission("reports.employee.view"), RequirePermission("employees.list.view")]
    public Task<IReadOnlyList<DTOs.ReportEmployeePerformance>> Employees([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => reports.EmployeePerformanceAsync(from, to, ct);

    [HttpGet("financial-summary"), RequirePermission("reports.financial.view"), RequirePermission("cash.balances.view"), RequirePermission("customers.financial.view"), RequirePermission("purchases.financial.view")]
    public Task<DTOs.ReportFinancialSummary> FinancialSummary(CancellationToken ct) => reports.FinancialSummaryAsync(ct);

    [HttpGet("migration-summary"), RequirePermission("reports.migration.view"), RequirePermission("legacy.staging.view")]
    public Task<DTOs.ReportMigrationSummary> MigrationSummary(CancellationToken ct) => reports.MigrationSummaryAsync(ct);

    [HttpGet("inventory"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view")]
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

    [HttpGet("sales-analysis"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint")]
    public Task<DTOs.SalesAnalysisResponse> SalesAnalysis([FromQuery] DTOs.SalesAnalysisRequest request, CancellationToken ct) => reports.SalesAnalysisAsync(request, ct);

    [HttpGet("stock-availability"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view")]
    public Task<DTOs.StockAvailabilityResponse> StockAvailability([FromQuery] DTOs.StockAvailabilityRequest request, CancellationToken ct) => reports.StockAvailabilityAsync(request, ct);

    [HttpGet("historical-sales"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view")]
    public Task<DTOs.HistoricalSalesResponse> HistoricalSales([FromQuery] DTOs.HistoricalSalesRequest request, CancellationToken ct) => reports.HistoricalSalesAsync(request, ct);

    [HttpGet("sales-analysis/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportSalesAnalysis([FromQuery] DTOs.SalesAnalysisRequest request, CancellationToken ct) => ExportAsync("sales.analysis", reports.ExportSalesAnalysisCsvAsync(request, ct), ct);

    [HttpGet("stock-availability/export.csv"), RequirePermission("reports.operational.view"), RequirePermission("inventory.stock.view"), RequirePermission("reports.export.standard")]
    public Task<IActionResult> ExportStock([FromQuery] DTOs.StockAvailabilityRequest request, CancellationToken ct) => ExportAsync("inventory.availability", reports.ExportStockCsvAsync(request, ct), ct);

    [HttpGet("historical-sales/export.csv"), RequirePermission("reports.migration.view"), RequirePermission("sales.receipt.reprint"), RequirePermission("employees.list.view"), RequirePermission("reports.export.standard"), RequirePermission("reports.export.sensitive")]
    public Task<IActionResult> ExportHistoricalSales([FromQuery] DTOs.HistoricalSalesRequest request, CancellationToken ct) => ExportAsync("sales.legacy-activity", reports.ExportHistoricalSalesCsvAsync(request, ct), ct);

    [HttpGet("sales/export.csv"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportSales([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        if (!await HasPermission("reports.operational.view", ct) || !await HasPermission("sales.receipt.reprint", ct)) return Forbid();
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

    private async Task<bool> HasPermission(string permission, CancellationToken ct)
    {
        var auth = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
        var result = await auth.AuthorizeAsync(User, resource: null, PharmaCore.Api.Common.Authorization.PermissionPolicyProvider.Prefix + permission);
        return result.Succeeded && !ct.IsCancellationRequested;
    }
}
