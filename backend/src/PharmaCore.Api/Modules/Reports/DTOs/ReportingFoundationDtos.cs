using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Reports.DTOs;

public sealed record ReportDefinitionResponse(
    string Id, int Version, string TitleAr, string TitleEn, string PurposeAr,
    string Category, string Icon, string Route, IReadOnlyList<string> RequiredPermissions,
    bool Available, IReadOnlyList<string> SupportedExports);

public sealed record ReportCatalogResponse(IReadOnlyList<ReportDefinitionResponse> Reports, DateOnly BusinessDate, string TimeZoneId);
public sealed record ReportStoreOption(Guid Id, string NameAr, bool IsPrimary);
public sealed record ReportCustomerOption(Guid Id, string NameAr, string Code);
public sealed record ReportEmployeeOption(Guid UserId, string Name, string Username, string Status);

public sealed record SalesAnalysisRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25, string? GroupBy = "day");

public sealed record SalesAnalysisRow(
    Guid Id, long DocumentNumber, DateTimeOffset? PostedAtUtc, Guid StoreId,
    string StoreNameAr, Guid? CustomerId, string CustomerNameAr, int LineCount,
    string TotalText, string Currency);

public sealed record SalesAnalysisResponse(
    DateOnly From, DateOnly To, IReadOnlyList<SalesAnalysisRow> Items,
    int Page, int PageSize, int TotalCount, string TotalValueText,
    int PreviousTotalCount, string PreviousTotalValueText, string? CountChangePercentText, string? ValueChangePercentText,
    string GroupBy, IReadOnlyList<ReportDailySalesPoint> DailyTotals, string PeakValueText, string Population,
    DateTimeOffset GeneratedAtUtc);

public sealed record SalesGroupedRequest(DateOnly From, DateOnly To, Guid? StoreId, Guid? CustomerId, string? Search,
    string Dimension, int Page = 1, int PageSize = 25);
public sealed record SalesGroupedItem(string Key, string Label, int InvoiceCount, int SaleLineCount, int PaymentAllocationCount,
    string? InvoiceValueText, string? LineValueText, string? PaymentValueText);
public sealed record SalesGroupedResponse(string Dimension, IReadOnlyList<SalesGroupedItem> Items, int Page, int PageSize,
    int TotalGroupCount, int FilteredInvoiceCount, int FilteredLineCount, int FilteredPaymentAllocationCount,
    string FilteredInvoiceValueText, string FilteredLineValueText, string FilteredPaymentValueText,
    int PreviousInvoiceCount, string PreviousInvoiceValueText, int PreviousLineCount, string PreviousLineValueText,
    int PreviousPaymentAllocationCount, string PreviousPaymentValueText, string? InvoiceCountChangePercentText,
    string? InvoiceValueChangePercentText, string? LineCountChangePercentText, string? LineValueChangePercentText,
    string? PaymentCountChangePercentText, string? PaymentValueChangePercentText);
public sealed record SalesGroupDetailsRequest(DateOnly From, DateOnly To, Guid? StoreId, Guid? CustomerId, string? Search,
    string Dimension, string GroupKey, int Page = 1, int PageSize = 25);
public sealed record SalesGroupDetailItem(string Grain, Guid? SaleId, long? InvoiceNumber, DateTimeOffset? PostedAtUtc,
    Guid? CustomerId, string? CustomerNameAr, Guid? StoreId, string? StoreNameAr, Guid? EmployeeUserId,
    string? EmployeeName, Guid? ProductId, string? ProductNameAr, Guid? UnitId, string? UnitNameArSnapshot,
    string? QuantityText, string? LineValueText, string? PaymentMethod, string? PaymentValueText,
    string? InvoiceValueText, string? Currency);
public sealed record SalesGroupDetailsResponse(string Grain, IReadOnlyList<SalesGroupDetailItem> Items, int Page,
    int PageSize, int TotalCount, string? GrainValueText);

public sealed record StockAvailabilityRequest(
    string? Search, Guid? StoreId, string? Status, DateOnly? ExpiringBefore,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25,
    DateOnly? ExpiringAfter = null);

public sealed record StockAvailabilityRow(
    Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr,
    Guid UnitId, string UnitNameAr, string? QuantityText, string? ExactNumerator,
    string? ExactDenominator, DateOnly? ExpiryDate, string BatchStatus,
    string StockStatus, string EvidenceSource, bool Sellable, string? NonSellableReason);

public sealed record StockAvailabilityResponse(
    IReadOnlyList<StockAvailabilityRow> Items, int Page, int PageSize, int TotalCount,
    int AvailableCount, int SellableCount, int EstablishedZeroCount, int NotEstablishedCount,
    DateTimeOffset GeneratedAtUtc);

public sealed record SlowMovingRequest(int PeriodDays = 30, Guid? StoreId = null, int Page = 1, int PageSize = 25,
    string? Search = null, Guid? ProductId = null, string? Status = null, string? SortBy = null, string? SortDirection = null);
public sealed record SlowMovingItem(Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId,
    string UnitNameAr, string? ExactQuantityNumerator, string? ExactQuantityDenominator, string? QuantityText,
    int SelectedPeriodSaleLines, int VerifiedLifetimeSaleLines, DateTimeOffset? LastPostedSaleAtUtc, string ActivityStatus,
    string? ItemCode = null, DateOnly? NearestExpiryDate = null, int? DaysSinceLastSale = null,
    string? KnownCostValueText = null, string? CostStatusLabelAr = null,
    string? PublicPriceValueText = null, IReadOnlyList<R13ActionDto>? Actions = null);
public sealed record SlowMovingResponse(int PeriodDays, int TotalCount, IReadOnlyList<SlowMovingItem> Items, int Page, int PageSize, DateTimeOffset GeneratedAtUtc,
    int SlowMovingCount = 0, int NoVerifiedHistoryCount = 0,
    string? KnownCostValueText = null, int? UnknownCostCount = null,
    string? KnownPublicPriceValueText = null, int UnknownPublicPriceCount = 0,
    bool IncludeCost = false, DateOnly BusinessDate = default, string TimeZoneId = "Africa/Cairo");

public sealed record InventoryGroupedRequest(string? Search, Guid? StoreId, string? Status, DateOnly? ExpiringBefore,
    DateOnly? ExpiringAfter, string? Dimension, int Page = 1, int PageSize = 25);
public sealed record InventoryGroupedItem(string Key, string Label, int PositionCount, int AvailablePositionCount,
    int SellablePositionCount, int EstablishedZeroCount, int UnestablishedCount, string? PhysicalQuantityText,
    string? SellableQuantityText, bool QuantityIsExact, bool SellableQuantityIsExact, bool HasMixedUnits, string? UnitNameAr = null);
public sealed record InventoryGroupedResponse(string Dimension, IReadOnlyList<InventoryGroupedItem> Items, int Page,
    int PageSize, int TotalGroupCount, int FilteredPositionCount, int AvailablePositionCount, int SellablePositionCount,
    int EstablishedZeroCount, int UnestablishedCount);
public sealed record InventoryGroupDetailsRequest(string? Search, Guid? StoreId, string? Status, DateOnly? ExpiringBefore,
    DateOnly? ExpiringAfter, string? Dimension, string GroupKey, int Page = 1, int PageSize = 25);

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

public sealed record HistoricalSalesGroupedRequest(string? SourceTable, DateOnly? InsertedFrom, DateOnly? InsertedTo,
    Guid? CustomerId, Guid? StoreId, Guid? ProductId, string? Search, string Dimension, string? ActorRole,
    int Page = 1, int PageSize = 25);
public sealed record HistoricalSalesGroupedItem(string Key, string Label, int HeaderCount, int LineCount, int MappedLineCount);
public sealed record HistoricalSalesGroupedResponse(string Dimension, IReadOnlyList<HistoricalSalesGroupedItem> Items,
    int Page, int PageSize, int TotalGroupCount, int FilteredHeaderCount, int FilteredLineCount,
    int MappedLineCount, int UnmappedLineCount);
public sealed record HistoricalSalesGroupDetailsRequest(string? SourceTable, DateOnly? InsertedFrom, DateOnly? InsertedTo,
    Guid? CustomerId, Guid? StoreId, Guid? ProductId, string? Search, string Dimension, string? ActorRole,
    string GroupKey, int Page = 1, int PageSize = 25);

public sealed record ReportCsvExportResponse(string Csv, int ExportedRows, string ReportId);

public sealed record SavedReportViewRequest(
    Guid Id, string ReportId, int DefinitionVersion, string Name,
    IReadOnlyDictionary<string, string> Filters, IReadOnlyList<string> VisibleColumns);

public sealed record ReportPreferencesRequest(
    uint ConcurrencyToken, IReadOnlyList<string> FavoriteReportIds,
    IReadOnlyList<string> RecentReportIds, IReadOnlyList<SavedReportViewRequest> SavedViews,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? DefaultColumnsByReport = null);

public sealed record ReportPreferencesResponse(
    IReadOnlyList<string> FavoriteReportIds, IReadOnlyList<string> RecentReportIds,
    IReadOnlyList<SavedReportViewRequest> SavedViews, uint ConcurrencyToken,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyDictionary<string, IReadOnlyList<string>> DefaultColumnsByReport);

public sealed record HistoricalSalesCoverageResponse(DateOnly? FirstInsertedDate, DateOnly? LastInsertedDate, int DocumentsWithSourceDate);

public sealed record CostingSummaryResponse(DateOnly From, DateOnly To, Guid? StoreId,
    int SaleLineCount, int VerifiedCostLineCount, int VerifiedZeroCostLineCount, int PartialCostLineCount,
    int UnknownCostLineCount, string CommercialLineValueText, string KnownCostSnapshotAmountText,
    string ReleasedCostText, string SalesReturnCostReversalText, int UnresolvedCostMovementCount,
    string KnownPhysicalInventoryValueText, string KnownSellableInventoryValueText,
    int InventoryPositionCount, int FullyKnownCostPositionCount, int PartialCostPositionCount, int UnknownCostPositionCount,
    bool SaleCostCoverageComplete, string NetCogsText = "0", bool SaleCostMovementReconciliationComplete = false)
{
    public bool HasSaleLines => SaleLineCount > 0;
}

public sealed record CostOfSalesRequest(DateOnly? From, DateOnly? To, Guid? StoreId, string? Search,
    string? Dimension, int Page = 1, int PageSize = 25);
public sealed record CostOfSalesGroupItem(string Key, string Label, int InvoiceCount, int SaleLineCount,
    string CommercialLineValueText, string RecordedDiscountText, int PriceOverrideCount, string PriceOverrideDeltaText, string ReturnedCommercialValueText, string NetCommercialSalesText,
    string KnownCogsText, string ReturnedCogsText, string KnownNetCogsText,
    int UnresolvedReturnCommercialCount, string? GrossProfitText, string? GrossMarginPercentText,
    bool ProfitabilityComplete, int VerifiedLineCount, int VerifiedZeroLineCount, int PartialLineCount,
    int UnknownLineCount, int UnresolvedReturnCostCount);
public sealed record CostOfSalesResponse(DateOnly From, DateOnly To, Guid? StoreId, string Dimension,
    IReadOnlyList<CostOfSalesGroupItem> Items, int Page, int PageSize, int TotalGroupCount,
    int InvoiceCount, int SaleLineCount, string CommercialLineValueText, string? RecordedDiscountText, int PriceOverrideCount, string PriceOverrideDeltaText, string ReturnedCommercialValueText,
    string NetCommercialSalesText, string KnownCogsText,
    string ReturnedCogsText, string KnownNetCogsText, int UnresolvedReturnCommercialCount,
    string DiscountEvidenceStatus, string? GrossProfitText, string? GrossMarginPercentText, bool ProfitabilityComplete,
    int VerifiedLineCount, int VerifiedZeroLineCount, int PartialLineCount, int UnknownLineCount,
    int UnresolvedReturnCostCount, bool CoverageComplete);
public sealed record CostOfSalesGroupDetailsRequest(DateOnly? From, DateOnly? To, Guid? StoreId,
    string? Search, string? Dimension, string GroupKey, int Page = 1, int PageSize = 25);
public sealed record CostOfSalesLineItem(Guid SaleId, long InvoiceNumber, DateTimeOffset PostedAtUtc,
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr, string QuantityNumerator,
    string QuantityDenominator, string QuantityText, string CommercialLineValueText, string RecordedDiscountText, bool IsPriceOverride, string? PriceOverrideReason, string PriceOverrideDeltaText,
    string ReturnedCommercialValueText, int UnresolvedReturnCommercialCount, string CostStatus,
    string? KnownCogsText, string ReturnedCogsText, int ReturnLineCount, int UnresolvedReturnCostCount);
public sealed record CostOfSalesGroupDetailsResponse(DateOnly From, DateOnly To, Guid? StoreId,
    IReadOnlyList<CostOfSalesLineItem> Items, int Page, int PageSize, int TotalCount,
    string CommercialLineValueText, string ReturnedCommercialValueText, int UnresolvedReturnCommercialCount,
    string KnownCogsText, string ReturnedCogsText,
    int VerifiedLineCount, int VerifiedZeroLineCount, int PartialLineCount, int UnknownLineCount,
    int UnresolvedReturnCostCount);
