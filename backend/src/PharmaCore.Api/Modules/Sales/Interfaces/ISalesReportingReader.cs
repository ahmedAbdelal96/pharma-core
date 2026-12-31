namespace PharmaCore.Api.Modules.Sales.Interfaces;

public enum SalesReportGroupDimension
{
    BusinessDate,
    Customer,
    Store,
    Product,
    Employee,
    PaymentMethod
}

public enum SalesReportDetailGrain
{
    Invoice,
    SaleLine,
    PaymentAllocation
}

/// <summary>Authorized, bounded facts for posted operational sales reports.</summary>
public sealed record SalesReportReadQuery(
    DateOnly From,
    DateOnly To,
    Guid? StoreId,
    Guid? CustomerId,
    string? Search,
    string? SortBy,
    string? SortDirection,
    int Page,
    int PageSize,
    string GroupBy,
    bool IncludeCustomerIdentity);

public sealed record SalesReportReadRow(
    Guid Id,
    long DocumentNumber,
    DateTimeOffset? PostedAtUtc,
    Guid StoreId,
    string StoreNameAr,
    Guid? CustomerId,
    string CustomerNameAr,
    int LineCount,
    string TotalText,
    string Currency);

public sealed record SalesReportTrendPoint(DateOnly Day, int InvoiceCount, string ValueText, int HeightPercent);

public sealed record SalesReportReadResult(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<SalesReportReadRow> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string TotalValueText,
    int PreviousTotalCount,
    string PreviousTotalValueText,
    string? CountChangePercentText,
    string? ValueChangePercentText,
    string GroupBy,
    IReadOnlyList<SalesReportTrendPoint> DailyTotals,
    string PeakValueText);

public sealed record SalesGroupedReadQuery(
    SalesReportReadQuery Scope,
    SalesReportGroupDimension Dimension,
    int Page,
    int PageSize,
    bool IncludeEmployeeIdentity);

/// <summary>
/// Measures are nullable when that grain cannot attribute them without allocation.
/// Invoice value is absent for product and tender groups; line value is absent for tender groups;
/// payment value is independently summed from payment allocations.
/// </summary>
public sealed record SalesGroupedReadRow(
    string Key,
    string Label,
    int InvoiceCount,
    int SaleLineCount,
    int PaymentAllocationCount,
    string? InvoiceValueText,
    string? LineValueText,
    string? PaymentValueText);

public sealed record SalesGroupedReadResult(
    SalesReportGroupDimension Dimension,
    IReadOnlyList<SalesGroupedReadRow> Items,
    int Page,
    int PageSize,
    int TotalGroupCount,
    int FilteredInvoiceCount,
    int FilteredLineCount,
    int FilteredPaymentAllocationCount,
    string FilteredInvoiceValueText,
    string FilteredLineValueText,
    string FilteredPaymentValueText,
    int PreviousInvoiceCount,
    string PreviousInvoiceValueText,
    int PreviousLineCount,
    string PreviousLineValueText,
    int PreviousPaymentAllocationCount,
    string PreviousPaymentValueText,
    string? InvoiceCountChangePercentText,
    string? InvoiceValueChangePercentText,
    string? LineCountChangePercentText,
    string? LineValueChangePercentText,
    string? PaymentCountChangePercentText,
    string? PaymentValueChangePercentText);

public sealed record SalesGroupDetailReadQuery(
    SalesGroupedReadQuery GroupQuery,
    string GroupKey,
    int Page,
    int PageSize);

public sealed record SalesGroupDetailReadRow(
    SalesReportDetailGrain Grain,
    Guid? SaleId,
    long? InvoiceNumber,
    DateTimeOffset? PostedAtUtc,
    Guid? CustomerId,
    string? CustomerNameAr,
    Guid? StoreId,
    string? StoreNameAr,
    Guid? EmployeeUserId,
    string? EmployeeName,
    Guid? ProductId,
    string? ProductNameAr,
    Guid? UnitId,
    string? UnitNameArSnapshot,
    string? QuantityText,
    string? LineValueText,
    string? PaymentMethod,
    string? PaymentValueText,
    string? InvoiceValueText,
    string? Currency);

public sealed record SalesGroupDetailReadResult(
    SalesReportDetailGrain Grain,
    IReadOnlyList<SalesGroupDetailReadRow> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string? GrainValueText);

public sealed record HistoricalSalesReadQuery(string? SourceTable, DateOnly? InsertedFrom, DateOnly? InsertedTo,
    Guid? CustomerId, Guid? StoreId, Guid? ProductId, string? Search, string? SortBy, string? SortDirection,
    int Page, int PageSize, bool IncludeCustomerIdentity, bool IncludeStoreIdentity, bool IncludeActorIdentity,
    HistoricalSalesGroupDimension? GroupDimension = null, string? GroupKey = null, string? ActorRole = null);

public enum HistoricalSalesGroupDimension { SourceChronology, Product, Customer, Store, Actor }
public sealed record HistoricalSalesGroupedQuery(HistoricalSalesReadQuery Scope, HistoricalSalesGroupDimension Dimension, string? ActorRole, int Page, int PageSize);
public sealed record HistoricalSalesGroupedRow(string Key, string Label, int HeaderCount, int LineCount, int MappedLineCount);
public sealed record HistoricalSalesGroupedResult(HistoricalSalesGroupDimension Dimension, IReadOnlyList<HistoricalSalesGroupedRow> Items,
    int Page, int PageSize, int TotalGroupCount, int FilteredHeaderCount, int FilteredLineCount, int MappedLineCount, int UnmappedLineCount);

public sealed record HistoricalSalesReadRow(Guid Id, string SourceTable, string SourceRecordId, string? SourceDocumentNumber,
    DateTimeOffset? SourceDocumentDate, DateTimeOffset? SourceInsertedAt, string CustomerAttribution, Guid? CustomerId,
    string? CustomerNameAr, Guid? StoreId, string? StoreNameAr, int LineCount, int MappedProductLineCount,
    string? CashierSourceId, bool CashierEmployeeLinked, string? InsertActorSourceId, bool InsertActorEmployeeLinked);

public sealed record HistoricalSalesReadResult(IReadOnlyList<HistoricalSalesReadRow> Items, int Page, int PageSize,
    int TotalCount, int TotalLineCount, int MappedProductLineCount, int UnmappedProductLineCount);
public sealed record HistoricalSalesCoverage(DateTimeOffset? FirstInsertionUtc, DateTimeOffset? LastInsertionUtc, int HeaderCount);
public sealed record SalesCostCoverage(int SaleLineCount, int VerifiedCostLineCount, int VerifiedZeroCostLineCount, int PartialCostLineCount, int UnknownCostLineCount, decimal CommercialLineValue, decimal KnownCostSnapshotAmount);
public enum SalesCostReportGrouping { Invoice, Product }
public sealed record SalesCostReportReadQuery(DateTimeOffset FromUtc, DateTimeOffset UntilUtc, Guid? StoreId,
    SalesCostReportGrouping Grouping, string? Search, int Page, int PageSize);
public sealed record SalesCostGroupedReadRow(string Key, string Label, int InvoiceCount, int SaleLineCount,
    decimal CommercialLineValue, decimal RecordedDiscount, int PriceOverrideCount, decimal PriceOverrideDelta, decimal ReturnedCommercialValue, decimal KnownCogs, decimal ReturnedCogs,
    int UnresolvedReturnCommercialCount, int VerifiedLineCount, int VerifiedZeroLineCount, int PartialLineCount,
    int UnknownLineCount, int UnresolvedReturnCostCount);
public sealed record SalesCostGroupedReadResult(SalesCostReportGrouping Grouping,
    IReadOnlyList<SalesCostGroupedReadRow> Items, int Page, int PageSize, int TotalGroupCount,
    int InvoiceCount, int SaleLineCount, decimal CommercialLineValue, decimal RecordedDiscount, int PriceOverrideCount, decimal PriceOverrideDelta, decimal ReturnedCommercialValue,
    decimal KnownCogs, decimal ReturnedCogs, int UnresolvedReturnCommercialCount, int VerifiedLineCount,
    int VerifiedZeroLineCount, int PartialLineCount, int UnknownLineCount, int UnresolvedReturnCostCount);
public sealed record SalesCostLineReadRow(Guid SaleId, long InvoiceNumber, DateTimeOffset PostedAtUtc,
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr, string QuantityNumerator,
    string QuantityDenominator, string QuantityText, decimal CommercialLineValue, decimal RecordedDiscount, bool IsPriceOverride, string? PriceOverrideReason, decimal PriceOverrideDelta, decimal ReturnedCommercialValue,
    int UnresolvedReturnCommercialCount, string CostStatus, decimal? KnownCogs, decimal ReturnedCogs,
    int ReturnLineCount, int UnresolvedReturnCostCount);
public sealed record SalesCostGroupDetailsReadResult(IReadOnlyList<SalesCostLineReadRow> Items,
    int Page, int PageSize, int TotalCount, decimal CommercialLineValue, decimal ReturnedCommercialValue,
    int UnresolvedReturnCommercialCount, decimal KnownCogs, decimal ReturnedCogs, int VerifiedLineCount,
    int VerifiedZeroLineCount, int PartialLineCount, int UnknownLineCount, int UnresolvedReturnCostCount);
public sealed record SalesPaymentFeeQuery(DateTimeOffset FromUtc, DateTimeOffset UntilUtc, Guid? StoreId, Guid? AccountId, string? Search, int Page, int PageSize);
public sealed record SalesPaymentFeeItem(Guid PaymentAllocationId, Guid SaleId, long InvoiceNumber, DateTimeOffset PostedAtUtc, Guid StoreId,
    Guid? AccountId, string? AccountName, string Method, string AmountText, string FeeAmountText, string CustomerFeeAmountText,
    string PharmacyFeeAmountText, string FeePolicySnapshot, string? FeeOverrideReason, Guid? ActorUserId, string? ActorDisplayName);
public sealed record SalesPaymentFeeResult(DateOnly From, DateOnly To, Guid? StoreId, Guid? AccountId, int TotalCount,
    string FeeAmountText, string CustomerFeeAmountText, string PharmacyFeeAmountText, IReadOnlyList<SalesPaymentFeeItem> Items,
    int Page, int PageSize, int TotalPages);
public sealed record SalesDiscountOverrideQuery(DateTimeOffset FromUtc, DateTimeOffset UntilUtc, Guid? StoreId, string? Search, int Page, int PageSize);
public sealed record SalesDiscountOverrideItem(Guid? ActorUserId, string ActorDisplayName, int InvoiceCount, int SaleLineCount,
    string DiscountAmountText, int PriceOverrideCount, string PriceOverrideDeltaText);
public sealed record SalesDiscountOverrideResult(DateOnly From, DateOnly To, Guid? StoreId, int InvoiceCount, int SaleLineCount,
    string DiscountAmountText, int PriceOverrideCount, string PriceOverrideDeltaText, int TotalActorCount,
    IReadOnlyList<SalesDiscountOverrideItem> Items, int Page, int PageSize, int TotalPages);

/// <summary>Activity-period commercial facts. Returns are dated by their posted return event, not their original sale cohort.</summary>
public sealed record SalesOperatingActivity(DateOnly From, DateOnly To, int InvoiceCount, int SaleLineCount,
    decimal GrossSales, decimal Discounts, decimal CommercialReturns, int UnresolvedReturnCount,
    decimal PharmacyPaymentFees, int PharmacyFeeAllocationCount, decimal ServiceIncome = 0m);

/// <summary>
/// Owner-dashboard sales facts for one business-date period. InvoiceValue is the
/// posted invoice total (product lines after discounts PLUS service charges) and
/// reconciles to the sales-analysis full-filter total; ProductLineValue and
/// ServiceIncome are its two explicit parts. CommercialReturns is the activity-basis
/// return value (return event date), matching the operating-result definition.
/// Held sales are current parked documents, never part of posted totals.
/// </summary>
public sealed record SalesOwnerDashboardActivity(
    int InvoiceCount, decimal InvoiceValue, decimal ProductLineValue, decimal ServiceIncome,
    decimal Discounts, int ReturnsCount, decimal CommercialReturns, int UnresolvedReturnCount,
    int HeldCount, decimal HeldKnownValue, int HeldUnknownValueCount, DateTimeOffset? OldestHeldAtUtc);

public sealed record SalesOwnerProductRow(
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    string QuantityText, decimal LineValue, int InvoiceCount, int SaleLineCount);

public sealed record SalesOwnerProductPage(
    IReadOnlyList<SalesOwnerProductRow> Items, int Page, int PageSize, int TotalCount,
    decimal FilteredLineValue, int FilteredInvoiceCount);
public sealed record SalesProductActivity(Guid ProductId, int SelectedPeriodLineCount, int VerifiedLifetimeLineCount, DateTimeOffset? LastPostedSaleAtUtc);

public interface ISalesReportingReader
{
    Task<SalesReportReadResult> ReadAnalysisAsync(SalesReportReadQuery query, CancellationToken cancellationToken = default);
    Task<SalesGroupedReadResult> ReadGroupsAsync(SalesGroupedReadQuery query, CancellationToken cancellationToken = default);
    Task<SalesGroupDetailReadResult> ReadGroupDetailsAsync(SalesGroupDetailReadQuery query, CancellationToken cancellationToken = default);
    Task<HistoricalSalesReadResult> ReadHistoricalAsync(HistoricalSalesReadQuery query, CancellationToken cancellationToken = default);
    Task<HistoricalSalesCoverage> ReadHistoricalCoverageAsync(CancellationToken cancellationToken = default);
    Task<HistoricalSalesGroupedResult> ReadHistoricalGroupsAsync(HistoricalSalesGroupedQuery query, CancellationToken cancellationToken = default);
    Task<SalesCostCoverage> ReadCostCoverageAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, CancellationToken cancellationToken = default);
    Task<SalesCostGroupedReadResult> ReadCostGroupsAsync(SalesCostReportReadQuery query, CancellationToken cancellationToken = default);
    Task<SalesCostGroupDetailsReadResult> ReadCostGroupDetailsAsync(SalesCostReportReadQuery query, string groupKey, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<SalesPaymentFeeResult> ReadPaymentFeesAsync(SalesPaymentFeeQuery query, CancellationToken cancellationToken = default);
    Task<SalesDiscountOverrideResult> ReadDiscountOverridesAsync(SalesDiscountOverrideQuery query, CancellationToken cancellationToken = default);
    Task<SalesOperatingActivity> ReadOperatingActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SalesProductActivity>> ReadProductActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, CancellationToken cancellationToken = default);
    Task<SalesOwnerDashboardActivity> ReadOwnerDashboardActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, CancellationToken cancellationToken = default);
    Task<SalesOwnerProductPage> ReadOwnerProductPerformanceAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, string? search, string? sortBy, string? sortDirection, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<SalesDetailReadResult> ReadSalesDetailAsync(SalesDetailReadQuery query, CancellationToken cancellationToken = default);
    Task<SalesReturnsReadResult> ReadSalesReturnsAsync(SalesReturnsReadQuery query, CancellationToken cancellationToken = default);
    Task<SalesDiscountReadResult> ReadSalesDiscountsAsync(SalesDiscountReadQuery query, CancellationToken cancellationToken = default);
    Task<SalesDiscountLinesResult> ReadSalesDiscountLinesAsync(SalesDiscountReadQuery query, string? groupKey, CancellationToken cancellationToken = default);
    Task<PaymentMixReadResult> ReadPaymentMixAsync(PaymentMixReadQuery query, CancellationToken cancellationToken = default);
    Task<HeldSalesReadResult> ReadHeldSalesAsync(HeldSalesReadQuery query, CancellationToken cancellationToken = default);
}
