namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

/// <summary>
/// R11 suppliers/purchases reporting contract (metric dictionary §11).
/// One definition everywhere: per-supplier signed balance is netted inside
/// the supplier first (علينا = positive part, لنا = magnitude of the negative
/// part), exactly like the owner dashboard; purchases value is each posted
/// invoice GrandTotal once by supplier invoice date; held/posting-failed
/// never enter posted totals. Quantities are exact text plus one explicit
/// unit and are never summed across units. Null money in results means
/// genuinely unknown (never a hidden zero); permission masking happens in
/// the Reports layer on these same rows.
/// </summary>
public sealed record R11UnitQuantity(Guid UnitId, string UnitNameAr, string QuantityText);

public sealed record SuppliersReportQuery(
    DateOnly From, DateOnly To, string? Search, string? Status, string? Direction,
    string? LimitState, string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record SupplierReportRow(
    Guid Id, string Code, string NameAr, string? NameEn, string Lifecycle,
    string? Phone, string? Mobile, string? Telephone, string? Address, DateTimeOffset CreatedAtUtc,
    decimal SignedBalance, decimal DueToSupplier, decimal DueFromSupplier, string Direction,
    decimal? MaxPayableLimit, string LimitState, decimal? UtilizationPercent,
    int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate,
    DateTimeOffset? LastPurchaseAtUtc, DateTimeOffset? LastPaymentAtUtc,
    DateTimeOffset? LastRefundAtUtc, DateTimeOffset? LastReturnAtUtc, DateTimeOffset? LastActivityAtUtc,
    int PeriodInvoiceCount, decimal PeriodPurchasesValue, decimal PeriodPaidOnInvoices,
    int PeriodReceiptCount, decimal PeriodReceivedValueKnown, int PeriodReceivedUnknownLines,
    decimal PeriodPaymentsGross, decimal PeriodPaymentReversals, decimal PeriodPaymentsNet,
    decimal PeriodRefunds, int PeriodReturnCount, decimal PeriodReturnCredit,
    int PeriodUnresolvedReturns, IReadOnlyList<R11UnitQuantity> PeriodBonusQuantities,
    decimal PeriodBonusValueKnown, int PeriodBonusUnknownLines);

public sealed record SuppliersReportTotals(
    int SupplierCount, int ActiveCount, int InactiveCount, int BlockedCount,
    int DueToCount, int DueFromCount, int SettledCount,
    decimal DueToTotal, decimal DueFromTotal, decimal NetTotal,
    int OverLimitCount, int NearLimitCount, int OpenLimitCount, int WithLimitCount,
    int PeriodInvoiceCount, decimal PeriodPurchasesValue, decimal PeriodPaidOnInvoices,
    int PeriodReceiptCount, decimal PeriodReceivedValueKnown, int PeriodReceivedUnknownLines,
    decimal PeriodPaymentsGross, decimal PeriodPaymentReversals, decimal PeriodPaymentsNet,
    decimal PeriodRefunds, int PeriodReturnCount, decimal PeriodReturnCredit,
    int PeriodUnresolvedReturns, IReadOnlyList<R11UnitQuantity> PeriodBonusQuantities,
    decimal PeriodBonusValueKnown, int PeriodBonusUnknownLines,
    int UndatedPaymentCount, decimal UndatedPaymentsNet);

public sealed record SupplierTopEntry(Guid Id, string NameAr, string Code, decimal Amount);

public sealed record SuppliersReportResult(
    IReadOnlyList<SupplierReportRow> Items, int Page, int PageSize, int TotalCount,
    SuppliersReportTotals Totals, IReadOnlyList<SupplierTopEntry> TopCreditors,
    IReadOnlyList<SupplierTopEntry> TopSuppliers);

public sealed record SupplierStatementQuery(
    Guid SupplierId, DateOnly From, DateOnly To, string? Kind, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record SupplierStatementRow(
    string Id, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
    DateOnly? BusinessDate, bool IsUndated, Guid? DocumentId, string? DocumentNumber,
    decimal? DocumentTotal, decimal Effect, decimal RunningBalance,
    string? Method, string? AccountName, Guid? EmployeeUserId, string? EmployeeName,
    string? DetailAr);

public sealed record SupplierStatementResult(
    Guid SupplierId, string SupplierCode, string SupplierNameAr, string Lifecycle,
    string? Phone, string? Mobile, decimal? MaxPayableLimit, string LimitState,
    decimal OpeningBalance, decimal PeriodEffect, decimal ClosingBalance,
    decimal PeriodIncrease, decimal PeriodDecrease, int PeriodEventCount,
    IReadOnlyList<SupplierStatementRow> Items, int Page, int PageSize, int TotalCount);

public sealed record SupplierAgingQuery(
    DateOnly AsOf, string? Search, string? Status, string? Direction,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record SupplierAgingBucket(
    string Key, string LabelAr, decimal DueToAmount, int DueToSupplierCount,
    decimal DueFromAmount, int DueFromSupplierCount);

public sealed record SupplierAgingRow(
    Guid Id, string Code, string NameAr, string Lifecycle, string Direction,
    decimal SignedBalance, decimal DueToSupplier, decimal DueFromSupplier,
    IReadOnlyList<decimal> DueToBuckets, IReadOnlyList<decimal> DueFromBuckets,
    int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate);

public sealed record SupplierAgingResult(
    IReadOnlyList<SupplierAgingBucket> Buckets,
    decimal DueToTotal, int DueToSupplierCount,
    decimal DueFromTotal, int DueFromSupplierCount, decimal NetTotal,
    IReadOnlyList<SupplierAgingRow> Items, int Page, int PageSize, int TotalCount);

public sealed record PurchasesAnalysisQuery(
    DateOnly From, DateOnly To, Guid? SupplierId, Guid? ProductId, Guid? EmployeeUserId,
    Guid? StoreId, string? Status, string? PaymentMode, string? GroupBy, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record PurchaseAnalysisRow(
    string Key, Guid? PurchaseId, string LabelAr, string? InvoiceNumber,
    string? SupplierInvoiceNumber, Guid? SupplierId, string? SupplierNameAr, string? SupplierCode,
    Guid? StoreId, string? StoreNameAr, Guid? EmployeeUserId, string? EmployeeName,
    DateOnly? InvoiceDate, DateTimeOffset? PostedAtUtc, string Status, string? PaymentMode,
    int InvoiceCount, int LineCount,
    decimal? ListValueKnown, int ListUnknownLines, decimal? LineDiscountKnown,
    decimal DocumentDiscount, decimal Charges, decimal Value, decimal? PaidAmount,
    decimal? PayableRemaining, int ReceiptCount, decimal ReceivedValueKnown,
    int ReceivedUnknownLines, IReadOnlyList<R11UnitQuantity> ReceivedQuantities,
    IReadOnlyList<R11UnitQuantity> BonusQuantities,
    decimal BonusValueKnown, int BonusUnknownLines, int? AgeDays);

public sealed record PurchasesAnalysisTotals(
    int InvoiceCount, int LineCount, decimal? ListValueKnown, int ListUnknownLines,
    decimal? LineDiscountKnown, decimal? DiscountPercentKnown,
    decimal DocumentDiscount, decimal Charges, decimal Value, decimal PaidAmount,
    decimal? PayableRemaining, int ReceiptCount, decimal ReceivedValueKnown,
    int ReceivedUnknownLines, IReadOnlyList<R11UnitQuantity> ReceivedQuantities,
    IReadOnlyList<R11UnitQuantity> BonusQuantities,
    decimal BonusValueKnown, int BonusUnknownLines,
    int CashCount, decimal CashValue, int CreditCount, decimal CreditValue,
    int PartialCount, decimal PartialValue);

public sealed record PurchasesHeldSummary(
    int HeldCount, decimal HeldValue, int? OldestHeldAgeDays,
    int PostingFailedCount, int? OldestFailedAgeDays);

public sealed record PurchasesAnalysisResult(
    string GroupBy, string ValueLabelAr,
    IReadOnlyList<PurchaseAnalysisRow> Items, int Page, int PageSize, int TotalCount,
    PurchasesAnalysisTotals Totals, PurchasesHeldSummary Held);

public sealed record PurchaseOrdersReportQuery(
    DateOnly From, DateOnly To, Guid? SupplierId, Guid? StoreId, string? Status,
    string? Search, string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record PurchaseOrderReportLine(
    Guid Id, int LineNumber, Guid ProductId, string ProductNameAr,
    Guid UnitId, string UnitNameAr,
    string OrderedText, string ReservedText, string ReceivedText, string RemainingText,
    decimal? ExpectedPublicPrice, decimal? ExpectedDiscountPercent,
    decimal? ExpectedValue, decimal? ReceivedExpectedValue, decimal? RemainingExpectedValue,
    string? SupplierProductCode);

public sealed record PurchaseOrderReportRow(
    Guid Id, string OrderNumber, Guid SupplierId, string SupplierNameAr, string SupplierCode,
    Guid StoreId, string StoreNameAr, string Status, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SentAtUtc, DateTimeOffset? ClosedAtUtc, int AgeDays,
    int LineCount, int CompletedLineCount,
    decimal? ExpectedValueKnown, int ExpectedUnknownLines,
    decimal? ReceivedExpectedValueKnown, decimal? RemainingExpectedValueKnown,
    decimal? FulfillmentPercent, string? CloseReason,
    IReadOnlyList<PurchaseOrderReportLine> Lines);

public sealed record PurchaseOrdersTotals(
    int OrderCount, int DraftCount, int OpenCount, int PartialCount,
    int CompletedCount, int CancelledCount, int ClosedShortCount,
    decimal? ExpectedValueKnown, int ExpectedUnknownLines,
    decimal? ReceivedExpectedValueKnown, decimal? RemainingExpectedValueKnown,
    decimal? FulfillmentPercent);

public sealed record PurchaseOrderSupplierFulfillment(
    Guid SupplierId, string SupplierNameAr, string SupplierCode, int OrderCount,
    decimal? ExpectedValueKnown, decimal? ReceivedExpectedValueKnown,
    decimal? FulfillmentPercent);

public sealed record PurchaseOrdersReportResult(
    IReadOnlyList<PurchaseOrderReportRow> Items, int Page, int PageSize, int TotalCount,
    PurchaseOrdersTotals Totals, IReadOnlyList<PurchaseOrderSupplierFulfillment> BySupplier);

public sealed record PurchaseReturnsReportQuery(
    DateOnly From, DateOnly To, Guid? SupplierId, Guid? ProductId, Guid? StoreId,
    string? Status, string? FinancialState, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record PurchaseReturnReportLine(
    Guid Id, Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    string QuantityText, decimal? OriginalPublicPrice, decimal? OriginalDiscountPercent,
    decimal? OriginalUnitCost, string? OriginalBonusQuantityText,
    decimal? CostRelievedKnown, bool CostUnknown);

public sealed record PurchaseReturnReportRow(
    Guid Id, Guid PurchaseId, string InvoiceNumber, Guid SupplierId,
    string SupplierNameAr, string SupplierCode, Guid StoreId, string StoreNameAr,
    string Status, string FinancialStatus, bool FinancialUnresolved, string? Reason,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? PostedAtUtc,
    Guid? EmployeeUserId, string? EmployeeName,
    IReadOnlyList<R11UnitQuantity> Quantities,
    decimal? CostRelievedKnown, int CostUnknownLines,
    decimal SupplierCredit, decimal AttributedCashRefund,
    IReadOnlyList<PurchaseReturnReportLine> Lines);

public sealed record PurchaseReturnsTotals(
    int ReturnCount, int PostedCount, int UnresolvedCount,
    IReadOnlyList<R11UnitQuantity> Quantities,
    decimal? CostRelievedKnown, int CostUnknownLines,
    decimal SupplierCredit, decimal AttributedCashRefund);

public sealed record PurchaseReturnsReportResult(
    IReadOnlyList<PurchaseReturnReportRow> Items, int Page, int PageSize, int TotalCount,
    PurchaseReturnsTotals Totals);

public sealed record PriceComparisonQuery(
    DateOnly From, DateOnly To, Guid? SupplierId, Guid? ProductId, Guid? UnitId,
    string? Search, string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record PriceComparisonRow(
    Guid PurchaseLineId, Guid PurchaseId, string InvoiceNumber, DateOnly InvoiceDate,
    DateTimeOffset? PostedAtUtc, Guid SupplierId, string SupplierNameAr, string SupplierCode,
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    Guid? PackagingDefinitionId, int? PackagingVersionNumber,
    string QuantityText, string BonusQuantityText,
    decimal? PublicPrice, decimal? DiscountPercent, decimal? DiscountAmountPerUnit,
    decimal? NetUnitCost, decimal? EffectiveUnitCost, decimal? BonusPercent,
    bool IsLastForGroup, bool IsBestForGroup,
    decimal? SupplierLastPublicPrice, decimal? SupplierLastDiscountPercent,
    decimal? SupplierLastBuyPrice, DateTimeOffset? SupplierLastTermsAtUtc);

public sealed record PriceComparisonGroup(
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    Guid? PackagingDefinitionId, int? PackagingVersionNumber,
    int LineCount, int SupplierCount,
    decimal? LastEffectiveUnitCost, DateOnly? LastInvoiceDate, string? LastSupplierNameAr,
    decimal? BestEffectiveUnitCost, string? BestSupplierNameAr, DateOnly? BestInvoiceDate);

public sealed record PriceComparisonResult(
    IReadOnlyList<PriceComparisonRow> Items, int Page, int PageSize, int TotalCount,
    IReadOnlyList<PriceComparisonGroup> Groups, int GroupCount,
    int UnknownPriceLines, int UnknownDiscountLines);

public sealed record ReportSupplierOption(Guid Id, string Code, string NameAr, string Lifecycle);
public sealed record ReportProductOption(Guid Id, string NameAr, string? NameEn);
public sealed record ReportUnitOption(Guid Id, string NameAr);

public interface ISupplierPurchasesReportingReader
{
    Task<SuppliersReportResult> ReadSuppliersReportAsync(SuppliersReportQuery query, CancellationToken ct = default);
    Task<SupplierStatementResult> ReadSupplierStatementAsync(SupplierStatementQuery query, CancellationToken ct = default);
    Task<SupplierAgingResult> ReadSupplierAgingAsync(SupplierAgingQuery query, CancellationToken ct = default);
    Task<PurchasesAnalysisResult> ReadPurchasesAnalysisAsync(PurchasesAnalysisQuery query, CancellationToken ct = default);
    Task<PurchaseOrdersReportResult> ReadPurchaseOrdersReportAsync(PurchaseOrdersReportQuery query, CancellationToken ct = default);
    Task<PurchaseReturnsReportResult> ReadPurchaseReturnsReportAsync(PurchaseReturnsReportQuery query, CancellationToken ct = default);
    Task<PriceComparisonResult> ReadPriceComparisonAsync(PriceComparisonQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<ReportSupplierOption>> ReadSupplierOptionsAsync(string? search, Guid? selectedId, int limit, CancellationToken ct = default);
    Task<IReadOnlyList<ReportProductOption>> ReadProductOptionsAsync(string? search, Guid? selectedId, int limit, CancellationToken ct = default);
    Task<IReadOnlyList<ReportUnitOption>> ReadUnitOptionsAsync(string? search, Guid? selectedId, int limit, CancellationToken ct = default);
}
