using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.Reports.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Controllers;

[ApiController, Route("api/reports")]
public sealed class ReportsController(IReportsService reports, IAuditService audit) : ControllerBase
{
    [HttpGet("dashboard"), RequirePermission("reports.operational.view")]
    public Task<DTOs.ReportDashboardResponse> Dashboard([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? bucket, CancellationToken ct) => reports.DashboardAsync(from, to, bucket, ct);

    [HttpGet("employees"), RequirePermission("reports.employee.view")]
    public Task<IReadOnlyList<DTOs.ReportEmployeePerformance>> Employees([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) => reports.EmployeePerformanceAsync(from, to, ct);

    [HttpGet("financial-summary"), RequirePermission("reports.financial.view")]
    public Task<DTOs.ReportFinancialSummary> FinancialSummary(CancellationToken ct) => reports.FinancialSummaryAsync(ct);

    [HttpGet("migration-summary"), RequirePermission("reports.migration.view")]
    public Task<DTOs.ReportMigrationSummary> MigrationSummary(CancellationToken ct) => reports.MigrationSummaryAsync(ct);

    [HttpGet("inventory"), RequirePermission("reports.operational.view")]
    public Task<IReadOnlyList<DTOs.ReportStockRow>> Inventory([FromQuery] Guid? storeId, [FromQuery] string? search, [FromQuery] int limit = 100, CancellationToken ct = default) => reports.StockAsync(storeId, search, limit, ct);

    [HttpGet("accounts"), RequirePermission("reports.financial.view")]
    public Task<IReadOnlyList<DTOs.ReportAccountRow>> Accounts(CancellationToken ct) => reports.AccountsAsync(ct);

    [HttpGet("suppliers/outstanding"), RequirePermission("reports.financial.view")]
    public Task<IReadOnlyList<DTOs.ReportSupplierPayableRow>> SupplierBalances([FromQuery] int limit = 100, CancellationToken ct = default) => reports.SupplierBalancesAsync(limit, ct);

    [HttpGet("customers/outstanding"), RequirePermission("reports.financial.view")]
    public Task<IReadOnlyList<DTOs.ReportCustomerReceivableRow>> CustomerBalances([FromQuery] int limit = 100, CancellationToken ct = default) => reports.CustomerBalancesAsync(limit, ct);

    [HttpGet("sales/export.csv"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportSales([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        var csv = await reports.ExportSalesCsvAsync(from, to, ct);
        await audit.RecordAndSaveAsync(new AuditEventData("REPORT_EXPORTED", "reports", "sales_csv_export", "SUCCESS", ResourceType: "sales_report", Reason: $"{from:yyyy-MM-dd}..{to:yyyy-MM-dd}"), ct);
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"pharmacore-sales-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
}
