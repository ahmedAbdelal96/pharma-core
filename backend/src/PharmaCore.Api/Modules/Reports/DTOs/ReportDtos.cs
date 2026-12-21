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
public sealed record InventoryLossesRequest(DateOnly? From, DateOnly? To, Guid? StoreId, string? Reason, int Page = 1, int PageSize = 25);
public sealed record InventoryLossItem(string MovementId, DateTimeOffset EffectiveAtUtc, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string QuantityNumerator, string QuantityDenominator, string Reason, string SourceModule, string SourceDocumentId, string? SourceLineId, string CostStatus, string? KnownLossValueText);
public sealed record InventoryLossesResponse(DateOnly From, DateOnly To, Guid? StoreId, string? Reason, IReadOnlyList<InventoryLossItem> Items, int Page, int PageSize, int TotalCount, string KnownLossValueText, int KnownCostCount, int UnknownCostCount);
public sealed record InventoryValuationRequest { public Guid? StoreId { get; set; } public string? Search { get; set; } public string? CostStatus { get; set; } public DateOnly? AsOfBusinessDate { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; }
public sealed record InventoryValuationLayer(string CostLayerId, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string RemainingQuantityNumerator, string RemainingQuantityDenominator, DateOnly? ExpiryDate, string CostStatus, string? RemainingValueText, DateTimeOffset EffectiveAtUtc, string SourceDocumentId, string? SourceLineId, bool? Sellable, string? NonSellableReason);
public sealed record InventoryValuationResponse(DateOnly AsOfBusinessDate, bool IsHistorical, bool HistoricalValuationAvailable, IReadOnlyList<InventoryValuationLayer> Items, int Page, int PageSize, int TotalCount, string KnownValueText, int KnownLayerCount, int UnknownLayerCount, string HistoricalValuationStatus);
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
    int SaleInvoiceCount, int SaleLineCount, int FinancialCategoryCount, int SalaryObligationCount);
public sealed record OperatingResultCategory(Guid CategoryId, string Code, string NameAr, string Kind, string NetAmountText, int DocumentCount, int EntryCount);
public sealed record OperatingResultResponse(OperatingResultPeriod Current, OperatingResultPeriod? Previous,
    bool ComparisonAvailable, string ComparisonStatus, IReadOnlyList<OperatingResultCategory> Categories,
    int CategoryPage, int CategoryPageSize, int TotalCategoryCount);
public sealed record OperatingResultDetail(string EntryId, string FinancialDocumentId, string DocumentNumber,
    DateOnly BusinessDate, string CategoryCode, string CategoryNameAr, string Kind, string Description,
    string EntryKind, string AmountText, string SourceReference);
public sealed record OperatingResultDetailsResponse(Guid CategoryId, IReadOnlyList<OperatingResultDetail> Items,
    int TotalCount, int Page, int PageSize);
