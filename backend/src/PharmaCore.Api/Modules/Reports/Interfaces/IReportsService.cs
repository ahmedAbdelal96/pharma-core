using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Reports.Interfaces;

public interface IReportsService
{
    Task<ReportDashboardResponse> DashboardAsync(DateOnly? from, DateOnly? to, string? bucket, CancellationToken ct);
    Task<IReadOnlyList<ReportEmployeePerformance>> EmployeePerformanceAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<ReportFinancialSummary> FinancialSummaryAsync(CancellationToken ct);
    Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.CashFinancialActivityResult> FinancialActivityAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, string? movementType, int page, int pageSize, CancellationToken ct, bool includeOwnerCapital = false);
    Task<string> ExportFinancialActivityCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, string? movementType, CancellationToken ct, bool includeOwnerCapital = false);
    Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.FinancialCategoryActivityResult> FinancialCategoriesAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? kind, string? search, int page, int pageSize, CancellationToken ct);
    Task<string> ExportFinancialCategoriesCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? kind, string? search, CancellationToken ct);
    Task<PharmaCore.Api.Modules.CashFinancial.Interfaces.CashierShiftReportResult> CashierShiftReportAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? status, bool discrepanciesOnly, string? search, int page, int pageSize, CancellationToken ct);
    Task<string> ExportCashierShiftReportCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? status, bool discrepanciesOnly, string? search, CancellationToken ct);
    Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesPaymentFeeResult> PaymentFeesAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, int page, int pageSize, CancellationToken ct);
    Task<string> ExportPaymentFeesCsvAsync(DateOnly from, DateOnly to, Guid? storeId, Guid? accountId, string? search, CancellationToken ct);
    Task<PharmaCore.Api.Modules.Sales.Interfaces.SalesDiscountOverrideResult> SalesDiscountOverridesAsync(DateOnly from, DateOnly to, Guid? storeId, string? search, int page, int pageSize, CancellationToken ct);
    Task<string> ExportSalesDiscountOverridesCsvAsync(DateOnly from, DateOnly to, Guid? storeId, string? search, CancellationToken ct);
    Task<ReportMigrationSummary> MigrationSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<ReportStockRow>> StockAsync(Guid? storeId, string? search, int limit, CancellationToken ct);
    Task<IReadOnlyList<ReportAccountRow>> AccountsAsync(CancellationToken ct);
    Task<IReadOnlyList<ReportSupplierPayableRow>> SupplierBalancesAsync(int limit, CancellationToken ct);
    Task<IReadOnlyList<ReportCustomerReceivableRow>> CustomerBalancesAsync(int limit, CancellationToken ct);
    Task<string> ExportSalesCsvAsync(DateOnly from, DateOnly to, CancellationToken ct);
    Task<IReadOnlyList<ReportDefinitionResponse>> CatalogAsync(ISet<string> permissions, CancellationToken ct);
    Task<IReadOnlyList<ReportStoreOption>> StoreOptionsAsync(CancellationToken ct);
    Task<IReadOnlyList<ReportCustomerOption>> CustomerOptionsAsync(string? search, Guid? selectedId, int limit, CancellationToken ct);
    Task<SalesAnalysisResponse> SalesAnalysisAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false);
    Task<SalesGroupedResponse> SalesGroupsAsync(SalesGroupedRequest request, CancellationToken ct, bool includeCustomerIdentity, bool includeEmployeeIdentity);
    Task<SalesGroupDetailsResponse> SalesGroupDetailsAsync(SalesGroupDetailsRequest request, CancellationToken ct, bool includeCustomerIdentity, bool includeEmployeeIdentity);
    Task<StockAvailabilityResponse> StockAvailabilityAsync(StockAvailabilityRequest request, CancellationToken ct);
    Task<InventoryGroupedResponse> InventoryGroupsAsync(InventoryGroupedRequest request, CancellationToken ct);
    Task<StockAvailabilityResponse> InventoryGroupDetailsAsync(InventoryGroupDetailsRequest request, CancellationToken ct);
    Task<HistoricalSalesResponse> HistoricalSalesAsync(HistoricalSalesRequest request, CancellationToken ct);
    Task<HistoricalSalesGroupedResponse> HistoricalSalesGroupsAsync(HistoricalSalesGroupedRequest request, CancellationToken ct);
    Task<HistoricalSalesResponse> HistoricalSalesGroupDetailsAsync(HistoricalSalesGroupDetailsRequest request, CancellationToken ct);
    Task<string> ExportSalesGroupsCsvAsync(SalesGroupedRequest request, CancellationToken ct, bool includeCustomerIdentity, bool includeEmployeeIdentity);
    Task<string> ExportInventoryGroupsCsvAsync(InventoryGroupedRequest request, CancellationToken ct);
    Task<string> ExportHistoricalGroupsCsvAsync(HistoricalSalesGroupedRequest request, CancellationToken ct);
    Task<string> ExportSalesAnalysisCsvAsync(SalesAnalysisRequest request, CancellationToken ct, bool includeCustomerDetails = false);
    Task<string> ExportStockCsvAsync(StockAvailabilityRequest request, CancellationToken ct);
    Task<string> ExportHistoricalSalesCsvAsync(HistoricalSalesRequest request, CancellationToken ct);
    Task<ReportPreferencesResponse> GetUserPreferencesAsync(Guid userId, ISet<string> permissions, CancellationToken ct);
    Task<ReportPreferencesResponse> UpdateUserPreferencesAsync(Guid userId, ISet<string> permissions, ReportPreferencesRequest request, CancellationToken ct);
    Task<HistoricalSalesCoverageResponse> HistoricalSalesCoverageAsync(CancellationToken ct);
    Task<CostingSummaryResponse> CostingSummaryAsync(DateOnly? from, DateOnly? to, Guid? storeId, CancellationToken ct);
    Task<string> ExportCostingSummaryCsvAsync(DateOnly? from, DateOnly? to, Guid? storeId, CancellationToken ct);
    Task<CostOfSalesResponse> CostOfSalesAsync(CostOfSalesRequest request, CancellationToken ct);
    Task<CostOfSalesGroupDetailsResponse> CostOfSalesGroupDetailsAsync(CostOfSalesGroupDetailsRequest request, CancellationToken ct);
    Task<string> ExportCostOfSalesCsvAsync(CostOfSalesRequest request, CancellationToken ct);
    Task<InventoryLossesResponse> InventoryLossesAsync(InventoryLossesRequest request, CancellationToken ct);
    Task<string> ExportInventoryLossesCsvAsync(InventoryLossesRequest request, CancellationToken ct);
    Task<InventoryValuationResponse> InventoryValuationAsync(InventoryValuationRequest request, CancellationToken ct);
    Task<string> ExportInventoryValuationCsvAsync(InventoryValuationRequest request, CancellationToken ct);
}
