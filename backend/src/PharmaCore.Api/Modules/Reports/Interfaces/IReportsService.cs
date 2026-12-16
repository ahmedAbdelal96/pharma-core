using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Interfaces;

public interface IReportsService
{
    Task<ReportDashboardResponse> DashboardAsync(DateOnly? from, DateOnly? to, string? bucket, CancellationToken ct);
    Task<IReadOnlyList<ReportEmployeePerformance>> EmployeePerformanceAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<ReportFinancialSummary> FinancialSummaryAsync(CancellationToken ct);
    Task<ReportMigrationSummary> MigrationSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<ReportStockRow>> StockAsync(Guid? storeId, string? search, int limit, CancellationToken ct);
    Task<IReadOnlyList<ReportAccountRow>> AccountsAsync(CancellationToken ct);
    Task<IReadOnlyList<ReportSupplierPayableRow>> SupplierBalancesAsync(int limit, CancellationToken ct);
    Task<IReadOnlyList<ReportCustomerReceivableRow>> CustomerBalancesAsync(int limit, CancellationToken ct);
    Task<string> ExportSalesCsvAsync(DateOnly from, DateOnly to, CancellationToken ct);
}
