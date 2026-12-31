namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R11 suppliers/purchases reports. Money is invariant decimal text;
/// null means masked by permission or genuinely unknown — never a hidden
/// zero. Balance basis: علينا/لنا netted per supplier as of the period end
/// (dictionary §11), identical to the owner dashboard for the same as-of.</summary>
public sealed record R11UnitQuantityDto(Guid UnitId, string UnitNameAr, string QuantityText);

public sealed record SuppliersReportRequest(
    DateOnly? From, DateOnly? To, string? Search, string? Status, string? Direction,
    string? LimitState, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record SupplierReportRowDto(
    Guid Id, string Code, string NameAr, string? NameEn, string Lifecycle, string LifecycleLabelAr,
    string? Phone, string? Mobile, string? Telephone, string? Address, DateTimeOffset CreatedAtUtc,
    string? SignedBalanceText, string? DueToSupplierText, string? DueFromSupplierText,
    string? Direction, string? DirectionLabelAr,
    string? MaxPayableLimitText, string? LimitState, string? LimitStateLabelAr,
    string? UtilizationPercentText, int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate,
    DateTimeOffset? LastPurchaseAtUtc, DateTimeOffset? LastPaymentAtUtc,
    DateTimeOffset? LastRefundAtUtc, DateTimeOffset? LastReturnAtUtc, DateTimeOffset? LastActivityAtUtc,
    int PeriodInvoiceCount, string? PeriodPurchasesValueText, string? PeriodPaidOnInvoicesText,
    int PeriodReceiptCount, string? PeriodReceivedValueKnownText, int PeriodReceivedUnknownLines,
    string? PeriodPaymentsGrossText, string? PeriodPaymentReversalsText, string? PeriodPaymentsNetText,
    string? PeriodRefundsText, int PeriodReturnCount, string? PeriodReturnCreditText,
    int PeriodUnresolvedReturns, IReadOnlyList<R11UnitQuantityDto> PeriodBonusQuantities,
    string? PeriodBonusValueKnownText, int PeriodBonusUnknownLines);

public sealed record SuppliersReportTotalsDto(
    int SupplierCount, int ActiveCount, int InactiveCount, int BlockedCount,
    int? DueToCount, int? DueFromCount, int? SettledCount,
    string? DueToTotalText, string? DueFromTotalText, string? NetTotalText,
    int? OverLimitCount, int? NearLimitCount, int? OpenLimitCount, int? WithLimitCount,
    int PeriodInvoiceCount, string? PeriodPurchasesValueText, string? PeriodPaidOnInvoicesText,
    int PeriodReceiptCount, string? PeriodReceivedValueKnownText, int PeriodReceivedUnknownLines,
    string? PeriodPaymentsGrossText, string? PeriodPaymentReversalsText, string? PeriodPaymentsNetText,
    string? PeriodRefundsText, int PeriodReturnCount, string? PeriodReturnCreditText,
    int PeriodUnresolvedReturns, IReadOnlyList<R11UnitQuantityDto> PeriodBonusQuantities,
    string? PeriodBonusValueKnownText, int PeriodBonusUnknownLines,
    int UndatedPaymentCount, string? UndatedPaymentsNetText);

public sealed record SupplierTopEntryDto(Guid Id, string NameAr, string Code, string AmountText);

public sealed record SuppliersReportResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BalanceAsOf,
    IReadOnlyList<SupplierReportRowDto> Items, int Page, int PageSize, int TotalCount,
    SuppliersReportTotalsDto Totals,
    IReadOnlyList<SupplierTopEntryDto>? TopCreditors, IReadOnlyList<SupplierTopEntryDto>? TopSuppliers,
    bool IncludeContact, bool IncludeBalance, bool IncludeCost,
    DateTimeOffset GeneratedAtUtc);

public sealed record SupplierStatementRequest(
    Guid SupplierId, DateOnly? From, DateOnly? To, string? Kind, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record SupplierStatementRowDto(
    string Id, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
    DateOnly? BusinessDate, bool IsUndated, Guid? DocumentId, string? DocumentNumber,
    string? DocumentTotalText, string? EffectText, string? RunningBalanceText,
    string? RunningDirectionLabelAr, string? Method, string? MethodLabelAr,
    string? AccountName, Guid? EmployeeUserId, string? EmployeeName, string? DetailAr);

public sealed record SupplierStatementResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    Guid SupplierId, string SupplierCode, string SupplierNameAr, string LifecycleLabelAr,
    string? Phone, string? Mobile, string? MaxPayableLimitText, string? LimitStateLabelAr,
    string? OpeningBalanceText, string? PeriodEffectText, string? ClosingBalanceText,
    string? ClosingDirectionLabelAr, string? PeriodIncreaseText, string? PeriodDecreaseText,
    int PeriodEventCount, IReadOnlyList<SupplierStatementRowDto> Items,
    int Page, int PageSize, int TotalCount,
    bool IncludeContact, bool IncludeBalance, bool IncludeAccount, bool IncludeEmployee,
    DateTimeOffset GeneratedAtUtc);

public sealed record SupplierAgingRequest(
    DateOnly? AsOf, string? Search, string? Status, string? Direction,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record SupplierAgingBucketDto(
    string Key, string LabelAr, string? DueToAmountText, int? DueToSupplierCount,
    string? DueFromAmountText, int? DueFromSupplierCount);

public sealed record SupplierAgingRowDto(
    Guid Id, string Code, string NameAr, string LifecycleLabelAr,
    string? Direction, string? DirectionLabelAr,
    string? SignedBalanceText, string? DueToSupplierText, string? DueFromSupplierText,
    IReadOnlyList<string?> DueToBucketsText, IReadOnlyList<string?> DueFromBucketsText,
    int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate);

public sealed record SupplierAgingResponse(
    DateOnly AsOf, string TimeZoneId, IReadOnlyList<SupplierAgingBucketDto> Buckets,
    string? DueToTotalText, int? DueToSupplierCount,
    string? DueFromTotalText, int? DueFromSupplierCount, string? NetTotalText,
    IReadOnlyList<SupplierAgingRowDto> Items, int Page, int PageSize, int TotalCount,
    bool IncludeBalance, DateTimeOffset GeneratedAtUtc);

public sealed record PurchasesAnalysisRequest(
    DateOnly? From, DateOnly? To, Guid? SupplierId, Guid? ProductId, Guid? EmployeeUserId,
    Guid? StoreId, string? Status, string? PaymentMode, string? GroupBy, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record PurchaseAnalysisRowDto(
    string Key, Guid? PurchaseId, string LabelAr, string? InvoiceNumber,
    string? SupplierInvoiceNumber, Guid? SupplierId, string? SupplierNameAr, string? SupplierCode,
    Guid? StoreId, string? StoreNameAr, Guid? EmployeeUserId, string? EmployeeName,
    DateOnly? InvoiceDate, DateTimeOffset? PostedAtUtc, string Status, string StatusLabelAr,
    string? PaymentMode, string? PaymentModeLabelAr,
    int InvoiceCount, int LineCount,
    string? ListValueKnownText, int ListUnknownLines, string? LineDiscountKnownText,
    string? DocumentDiscountText, string? ChargesText, string? ValueText, string? PaidAmountText,
    string? PayableRemainingText, int ReceiptCount, string? ReceivedValueKnownText,
    int ReceivedUnknownLines, IReadOnlyList<R11UnitQuantityDto> ReceivedQuantities,
    IReadOnlyList<R11UnitQuantityDto> BonusQuantities,
    string? BonusValueKnownText, int BonusUnknownLines, int? AgeDays);

public sealed record PurchasesAnalysisTotalsDto(
    int InvoiceCount, int LineCount, string? ListValueKnownText, int ListUnknownLines,
    string? LineDiscountKnownText, string? DiscountPercentKnownText,
    string? DocumentDiscountText, string? ChargesText, string? ValueText, string? PaidAmountText,
    string? PayableRemainingText, int ReceiptCount, string? ReceivedValueKnownText,
    int ReceivedUnknownLines, IReadOnlyList<R11UnitQuantityDto> ReceivedQuantities,
    IReadOnlyList<R11UnitQuantityDto> BonusQuantities,
    string? BonusValueKnownText, int BonusUnknownLines,
    int CashCount, string? CashValueText, int CreditCount, string? CreditValueText,
    int PartialCount, string? PartialValueText);

public sealed record PurchasesHeldSummaryDto(
    int HeldCount, string? HeldValueText, int? OldestHeldAgeDays,
    int PostingFailedCount, int? OldestFailedAgeDays);

public sealed record PurchasesAnalysisResponse(
    DateOnly From, DateOnly To, string TimeZoneId, string GroupBy, string ValueLabelAr,
    IReadOnlyList<PurchaseAnalysisRowDto> Items, int Page, int PageSize, int TotalCount,
    PurchasesAnalysisTotalsDto Totals, PurchasesHeldSummaryDto Held,
    bool IncludeSupplier, bool IncludeEmployee, bool IncludeCost, bool IncludeBalance,
    DateTimeOffset GeneratedAtUtc);

public sealed record PurchaseOrdersReportRequest(
    DateOnly? From, DateOnly? To, Guid? SupplierId, Guid? StoreId, string? Status,
    string? Search, string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record PurchaseOrderReportLineDto(
    Guid Id, int LineNumber, Guid ProductId, string ProductNameAr,
    Guid UnitId, string UnitNameAr,
    string OrderedText, string ReservedText, string ReceivedText, string RemainingText,
    string? ExpectedPublicPriceText, string? ExpectedDiscountPercentText,
    string? ExpectedValueText, string? ReceivedExpectedValueText, string? RemainingExpectedValueText,
    string? SupplierProductCode);

public sealed record PurchaseOrderReportRowDto(
    Guid Id, string OrderNumber, Guid? SupplierId, string SupplierNameAr, string? SupplierCode,
    Guid StoreId, string StoreNameAr, string Status, string StatusLabelAr,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? SentAtUtc, DateTimeOffset? ClosedAtUtc,
    int AgeDays, int LineCount, int CompletedLineCount,
    string? ExpectedValueKnownText, int ExpectedUnknownLines,
    string? ReceivedExpectedValueKnownText, string? RemainingExpectedValueKnownText,
    string? FulfillmentPercentText, string? CloseReason,
    IReadOnlyList<PurchaseOrderReportLineDto> Lines);

public sealed record PurchaseOrdersTotalsDto(
    int OrderCount, int DraftCount, int OpenCount, int PartialCount,
    int CompletedCount, int CancelledCount, int ClosedShortCount,
    string? ExpectedValueKnownText, int ExpectedUnknownLines,
    string? ReceivedExpectedValueKnownText, string? RemainingExpectedValueKnownText,
    string? FulfillmentPercentText);

public sealed record PurchaseOrderSupplierFulfillmentDto(
    Guid? SupplierId, string SupplierNameAr, string? SupplierCode, int OrderCount,
    string? ExpectedValueKnownText, string? ReceivedExpectedValueKnownText,
    string? FulfillmentPercentText);

public sealed record PurchaseOrdersReportResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    IReadOnlyList<PurchaseOrderReportRowDto> Items, int Page, int PageSize, int TotalCount,
    PurchaseOrdersTotalsDto Totals,
    IReadOnlyList<PurchaseOrderSupplierFulfillmentDto> BySupplier,
    bool IncludeSupplier, bool IncludeCost, DateTimeOffset GeneratedAtUtc);

public sealed record PurchaseReturnsReportRequest(
    DateOnly? From, DateOnly? To, Guid? SupplierId, Guid? ProductId, Guid? StoreId,
    string? Status, string? FinancialState, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record PurchaseReturnReportLineDto(
    Guid Id, Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    string QuantityText, string? OriginalPublicPriceText, string? OriginalDiscountPercentText,
    string? OriginalUnitCostText, string? OriginalBonusQuantityText,
    string? CostRelievedKnownText, bool CostUnknown);

public sealed record PurchaseReturnReportRowDto(
    Guid Id, Guid PurchaseId, string InvoiceNumber, Guid? SupplierId,
    string SupplierNameAr, string? SupplierCode, Guid StoreId, string StoreNameAr,
    string Status, string StatusLabelAr, string FinancialStatus, string FinancialStatusLabelAr,
    bool FinancialUnresolved, string? Reason,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? PostedAtUtc,
    Guid? EmployeeUserId, string? EmployeeName,
    IReadOnlyList<R11UnitQuantityDto> Quantities,
    string? CostRelievedKnownText, int CostUnknownLines,
    string? SupplierCreditText, string? AttributedCashRefundText,
    IReadOnlyList<PurchaseReturnReportLineDto> Lines);

public sealed record PurchaseReturnsTotalsDto(
    int ReturnCount, int PostedCount, int UnresolvedCount,
    IReadOnlyList<R11UnitQuantityDto> Quantities,
    string? CostRelievedKnownText, int CostUnknownLines,
    string? SupplierCreditText, string? AttributedCashRefundText);

public sealed record PurchaseReturnsReportResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    IReadOnlyList<PurchaseReturnReportRowDto> Items, int Page, int PageSize, int TotalCount,
    PurchaseReturnsTotalsDto Totals,
    bool IncludeSupplier, bool IncludeEmployee, bool IncludeCost, bool IncludeBalance,
    DateTimeOffset GeneratedAtUtc);

public sealed record PriceComparisonRequest(
    DateOnly? From, DateOnly? To, Guid? SupplierId, Guid? ProductId, Guid? UnitId,
    string? Search, string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record PriceComparisonRowDto(
    Guid PurchaseLineId, Guid PurchaseId, string InvoiceNumber, DateOnly InvoiceDate,
    DateTimeOffset? PostedAtUtc, Guid? SupplierId, string SupplierNameAr, string? SupplierCode,
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    Guid? PackagingDefinitionId, int? PackagingVersionNumber,
    string QuantityText, string BonusQuantityText,
    string? PublicPriceText, string? DiscountPercentText, string? DiscountAmountPerUnitText,
    string? NetUnitCostText, string? EffectiveUnitCostText, string? BonusPercentText,
    bool IsLastForGroup, bool IsBestForGroup,
    string? SupplierLastPublicPriceText, string? SupplierLastDiscountPercentText,
    string? SupplierLastBuyPriceText, DateTimeOffset? SupplierLastTermsAtUtc);

public sealed record PriceComparisonGroupDto(
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    Guid? PackagingDefinitionId, int? PackagingVersionNumber,
    int LineCount, int SupplierCount,
    string? LastEffectiveUnitCostText, DateOnly? LastInvoiceDate, string? LastSupplierNameAr,
    string? BestEffectiveUnitCostText, string? BestSupplierNameAr, DateOnly? BestInvoiceDate);

public sealed record PriceComparisonResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    IReadOnlyList<PriceComparisonRowDto> Items, int Page, int PageSize, int TotalCount,
    IReadOnlyList<PriceComparisonGroupDto> Groups, int GroupCount,
    int UnknownPriceLines, int UnknownDiscountLines,
    bool IncludeSupplier, bool IncludeCost, DateTimeOffset GeneratedAtUtc);

public sealed record ReportSupplierOptionDto(Guid Id, string Code, string NameAr, string Lifecycle);
public sealed record ReportProductOptionDto(Guid Id, string NameAr, string? NameEn);
public sealed record ReportUnitOptionDto(Guid Id, string NameAr);
