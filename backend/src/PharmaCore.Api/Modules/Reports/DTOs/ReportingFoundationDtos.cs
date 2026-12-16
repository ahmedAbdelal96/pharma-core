using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Reports.DTOs;

public sealed record ReportDefinitionResponse(
    string Id, int Version, string TitleAr, string TitleEn, string PurposeAr,
    string Category, string Icon, string Route, IReadOnlyList<string> RequiredPermissions,
    bool Available, IReadOnlyList<string> SupportedExports);

public sealed record ReportCatalogResponse(IReadOnlyList<ReportDefinitionResponse> Reports, DateOnly BusinessDate, string TimeZoneId);
public sealed record ReportStoreOption(Guid Id, string NameAr, bool IsPrimary);

public sealed record SalesAnalysisRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record SalesAnalysisRow(
    Guid Id, long DocumentNumber, DateTimeOffset? PostedAtUtc, Guid StoreId,
    string StoreNameAr, Guid? CustomerId, string CustomerNameAr, int LineCount,
    string TotalText, string Currency);

public sealed record SalesAnalysisResponse(
    DateOnly From, DateOnly To, IReadOnlyList<SalesAnalysisRow> Items,
    int Page, int PageSize, int TotalCount, string TotalValueText,
    IReadOnlyList<ReportDailySalesPoint> DailyTotals, string Population,
    DateTimeOffset GeneratedAtUtc);

public sealed record StockAvailabilityRequest(
    string? Search, Guid? StoreId, string? Status, DateOnly? ExpiringBefore,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25,
    DateOnly? ExpiringAfter = null);

public sealed record StockAvailabilityRow(
    Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr,
    Guid UnitId, string UnitNameAr, string? QuantityText, string? ExactNumerator,
    string? ExactDenominator, DateOnly? ExpiryDate, string BatchStatus,
    string StockStatus, string EvidenceSource);

public sealed record StockAvailabilityResponse(
    IReadOnlyList<StockAvailabilityRow> Items, int Page, int PageSize, int TotalCount,
    int AvailableCount, int EstablishedZeroCount, int NotEstablishedCount,
    DateTimeOffset GeneratedAtUtc);

public sealed record HistoricalSalesRequest(
    string? SourceTable, DateOnly? InsertedFrom, DateOnly? InsertedTo,
    Guid? CustomerId, Guid? StoreId, Guid? ProductId, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record HistoricalSalesRow(
    Guid Id, string SourceTable, string SourceRecordId, string? SourceDocumentNumber,
    DateTimeOffset? SourceDocumentDate, DateTimeOffset? SourceInsertedAt,
    string CustomerAttribution, Guid? CustomerId, string? CustomerNameAr,
    Guid? StoreId, string? StoreNameAr, int LineCount, int MappedProductLineCount,
    string Population, string DateBasis, string? CashierSourceId,
    bool CashierEmployeeLinked, string? InsertActorSourceId, bool InsertActorEmployeeLinked);

public sealed record HistoricalSalesResponse(
    IReadOnlyList<HistoricalSalesRow> Items, int Page, int PageSize, int TotalCount,
    int TotalLineCount, int MappedProductLineCount, int UnmappedProductLineCount,
    DateTimeOffset GeneratedAtUtc);

public sealed record ReportCsvExportResponse(string Csv, int ExportedRows, string ReportId);
