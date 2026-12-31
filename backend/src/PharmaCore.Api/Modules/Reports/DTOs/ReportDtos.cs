namespace PharmaCore.Api.Modules.Reports.DTOs;

public sealed record ReportDashboardResponse(
    DateOnly From, DateOnly To, string Bucket, DateTimeOffset GeneratedAtUtc,
    int PostedSalesCount, string PostedSalesValueText, int PostedSalesLines,
    int PreviousSalesCount, string PreviousSalesValueText,
    int PostedReturnsCount, int PostedPurchaseReceiptsCount,
    int AvailableStockPositions, int SellableStockPositions, int ZeroStockPositions, int ExpiredPositions, int NearExpiryPositions,
    IReadOnlyList<ReportDailySalesPoint> DailySales,
    IReadOnlyList<ReportTopProduct> TopProducts,
    IReadOnlyList<string> UnavailableMetrics,
    string PeakSalesValueText = "0");

public sealed record ReportDailySalesPoint(DateOnly Day, int InvoiceCount, string ValueText, int HeightPercent);
public sealed record ReportDailyAggregateProjection(DateOnly Day, int Count, decimal Value);
public sealed record ReportTopProduct(Guid ProductId, string NameAr, int LineCount, string ValueText);
public sealed record ReportStockRow(Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string QuantityText, string? ExactNumerator, string? ExactDenominator, DateOnly? ExpiryDate, string Status, string? SourceKind, bool Sellable, string? NonSellableReason);
public sealed record ReportAccountRow(Guid AccountId, string Name, string Type, string Currency, string BalanceText);
public sealed record ReportSupplierPayableRow(Guid SupplierId, string SupplierNameAr, string BalanceText);
public sealed record ReportCustomerReceivableRow(Guid CustomerId, string CustomerNameAr, string BalanceText);
public sealed record ReportFinancialSummary(int ActiveCashAccounts, int InactiveAccountsWithBalance, string ConfirmedCashBalanceText, string CustomerReceivableText, string SupplierPayableText, int PendingOpeningBalances, int ReconciliationExceptions);
public sealed record ReportMigrationSummary(int LegacyFinancialEvidenceRows, int LegacyFinancialReviewRows, int SourceSalesRows, int SourcePurchaseRows, DateTimeOffset? LastSuccessfulLegacyRefreshUtc);
public sealed record ReportEmployeePerformance(Guid? UserId, string Name, int SalesCount, string SalesValueText, int ReturnsCount);
public sealed record InventoryLossesRequest(DateOnly? From, DateOnly? To, Guid? StoreId, string? Reason, int Page = 1, int PageSize = 25,
    string? Search = null, Guid? ProductId = null, string? SortBy = null, string? SortDirection = null);
public sealed record InventoryLossItem(string MovementId, DateTimeOffset EffectiveAtUtc, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string QuantityNumerator, string QuantityDenominator, string Reason, string SourceModule, string SourceDocumentId, string? SourceLineId, string CostStatus, string? KnownLossValueText,
    string? ReasonLabelAr = null, DateOnly? ExpiryDate = null, string? BatchReference = null,
    Guid? ActorUserId = null, string? ActorName = null, IReadOnlyList<R13ActionDto>? Actions = null);
public sealed record InventoryLossReasonTotal(string Reason, string ReasonLabelAr, int Count, string KnownLossValueText, int UnknownCostCount);
public sealed record InventoryLossesResponse(DateOnly From, DateOnly To, Guid? StoreId, string? Reason, IReadOnlyList<InventoryLossItem> Items, int Page, int PageSize, int TotalCount, string KnownLossValueText, int KnownCostCount, int UnknownCostCount,
    IReadOnlyList<InventoryLossReasonTotal>? ByReason = null,
    int CountCorrectionCount = 0, string? CountCorrectionKnownValueText = null, int CountCorrectionUnknownCount = 0,
    bool IncludeEmployee = false, string TimeZoneId = "Africa/Cairo");
public sealed record InventoryValuationRequest { public Guid? StoreId { get; set; } public string? Search { get; set; } public string? CostStatus { get; set; } public DateOnly? AsOfBusinessDate { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public string? SortBy { get; set; } public string? SortDirection { get; set; } public Guid? ProductId { get; set; } }
public sealed record InventoryValuationLayer(string CostLayerId, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string RemainingQuantityNumerator, string RemainingQuantityDenominator, DateOnly? ExpiryDate, string CostStatus, string? RemainingValueText, DateTimeOffset EffectiveAtUtc, string SourceDocumentId, string? SourceLineId, bool? Sellable, string? NonSellableReason,
    string? PublicPriceValueText = null, string? BatchReference = null, IReadOnlyList<R13ActionDto>? Actions = null);
public sealed record InventoryValuationResponse(DateOnly AsOfBusinessDate, bool IsHistorical, bool HistoricalValuationAvailable, IReadOnlyList<InventoryValuationLayer> Items, int Page, int PageSize, int TotalCount, string KnownValueText, int KnownLayerCount, int UnknownLayerCount, string HistoricalValuationStatus,
    string? KnownSellableValueText = null, string? KnownPublicPriceValueText = null,
    int UnknownPublicPriceLayerCount = 0, string TimeZoneId = "Africa/Cairo");
public sealed record OperatingResultRequest(int Year, int Month, int Page = 1, int PageSize = 25);
public sealed record OperatingResultPeriod(
    int Year, int Month, DateOnly From, DateOnly To, bool IsCompleteCalendarMonth,
    string GrossSalesText, string SalesDiscountsText, string CommercialReturnsText, string NetSalesText,
    string KnownNetCogsText, string? GrossProfitText, string? GrossProfitMarginPercentText,
    string ClassifiedOperatingExpensesText, string PharmacyPaymentFeesText, string TotalOperatingExpensesText,
    string MonthlySalaryObligationsText, string SalaryPaymentsText, string UnpaidSalaryText,
    string KnownInventoryLossesText, string OtherOperatingIncomeText, string? OperatingResultText,
    bool CostCoverageComplete, bool GrossProfitComplete, bool OperatingResultComplete,
    int UnknownOrPartialCostLineCount, int UnresolvedCostMovementCount,
    int UnresolvedReturnCount, int UnknownLossCostCount, int ActiveUnknownSalaryCount, int UnpreparedSalaryCount,
    int SaleInvoiceCount, int SaleLineCount, int FinancialCategoryCount, int SalaryObligationCount,
    string ServiceIncomeText = "0");
public sealed record OperatingResultCategory(Guid CategoryId, string Code, string NameAr, string Kind, string NetAmountText, int DocumentCount, int EntryCount);
public sealed record OperatingResultResponse(OperatingResultPeriod Current, OperatingResultPeriod? Previous,
    bool ComparisonAvailable, string ComparisonStatus, IReadOnlyList<OperatingResultCategory> Categories,
    int CategoryPage, int CategoryPageSize, int TotalCategoryCount);
public sealed record OperatingResultDetail(string EntryId, string FinancialDocumentId, string DocumentNumber,
    DateOnly BusinessDate, string CategoryCode, string CategoryNameAr, string Kind, string Description,
    string EntryKind, string AmountText, string SourceReference);
public sealed record OperatingResultDetailsResponse(Guid CategoryId, IReadOnlyList<OperatingResultDetail> Items,
    int TotalCount, int Page, int PageSize);
