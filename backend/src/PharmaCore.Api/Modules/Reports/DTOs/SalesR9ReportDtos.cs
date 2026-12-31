namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R9 sales reports. Money is invariant decimal text; null means the
/// caller may not see it or it is genuinely unknown — never a hidden zero.</summary>
public sealed record SalesDetailRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    string? Settlement, string? PaymentMethod, Guid? AccountId, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record SalesDetailPaymentDto(string Method, string MethodLabelAr, Guid? AccountId,
    string? AccountName, string AmountText, string CustomerFeeText, string PharmacyFeeText);

public sealed record SalesDetailRowDto(
    Guid Id, long DocumentNumber, DateTimeOffset PostedAtUtc, DateOnly BusinessDate, int Hour, int DayOfWeek,
    Guid StoreId, string StoreNameAr, Guid? CustomerId, string? CustomerNameAr,
    Guid? EmployeeUserId, string? EmployeeName, int LineCount,
    string GrossProductValueText, string LineDiscountText, string InvoiceDiscountText,
    string DiscountTotalText, string ProductNetValueText, string ServiceIncomeText, string InvoiceTotalText,
    string SettlementKind, string SettlementLabelAr, string SettledNowAmountText, string CreditAmountText,
    string ReturnsAgainstInvoiceText, int ReturnDocumentCount, string NetAfterReturnsAgainstInvoiceText,
    IReadOnlyList<SalesDetailPaymentDto>? Payments);

public sealed record SalesDetailBucketDto(int Key, string LabelAr, int InvoiceCount, string InvoiceTotalText);

public sealed record SalesDetailTotalsDto(
    int InvoiceCount, int LineCount, string GrossProductValueText, string LineDiscountText,
    string InvoiceDiscountText, string DiscountTotalText, string ProductNetValueText,
    string ServiceIncomeText, string GrossInvoiceValueText, string SettledNowAmountText,
    string CreditAmountText, int SettledInvoiceCount, int CreditInvoiceCount, int MixedInvoiceCount,
    int UnknownSettlementCount, string ReturnsAgainstFilteredInvoicesText,
    int ReturnsAgainstFilteredInvoiceCount, string? PeriodCommercialReturnsText,
    int? PeriodReturnDocumentCount, int? PeriodUnresolvedReturnCount,
    string? NetSalesPeriodBasisText, string? NetSalesUnavailableReasonAr);

public sealed record SalesDetailResponse(
    DateOnly From, DateOnly To, string TimeZoneId, IReadOnlyList<SalesDetailRowDto> Items,
    int Page, int PageSize, int TotalCount, SalesDetailTotalsDto Totals,
    IReadOnlyList<SalesDetailBucketDto> ByHour, IReadOnlyList<SalesDetailBucketDto> ByDayOfWeek,
    bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity, bool IncludePayments,
    DateTimeOffset GeneratedAtUtc);

public sealed record SalesReturnsRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    Guid? ProductId, string? Disposition, string? RefundMethod, bool? HasInvoice, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record SalesReturnLineDto(
    Guid Id, Guid? OriginalSaleLineId, Guid? ProductId, string? ProductNameAr, Guid? UnitId,
    string? UnitNameAr, string QuantityText, string Disposition, string DispositionLabelAr,
    string? CommercialValueText, string? RefundAmountText, bool NoRefund,
    string? CostReversalText, string CostReversalStatus);

public sealed record SalesReturnRowDto(
    Guid Id, long DocumentNumber, DateTimeOffset CreatedAtUtc, DateOnly BusinessDate,
    Guid? OriginalSaleId, long? OriginalInvoiceNumber, Guid? StoreId, string? StoreNameAr,
    Guid? CustomerId, string? CustomerNameAr, Guid? EmployeeUserId, string? EmployeeName,
    string Reason, string? RefundMethod, string? RefundMethodLabelAr, string RefundSettlementKind,
    string? RefundAmountText, string? CustomerCreditAmountText, string? CashRefundAmountText,
    string? CommercialValueText, int UnknownCommercialLineCount,
    string? CostReversalText, int UnknownCostLineCount, IReadOnlyList<SalesReturnLineDto> Lines);

public sealed record SalesReturnsTotalsDto(
    int ReturnCount, int LineCount, int WithInvoiceCount, int WithoutInvoiceCount,
    string KnownCommercialValueText, int UnknownCommercialLineCount,
    string? RefundAmountText, string? CashRefundAmountText, string? CustomerCreditAmountText,
    int NoRefundCount, string? KnownCostReversalText, int UnknownCostLineCount,
    int AvailableLineCount, int QuarantineLineCount, int RejectedLineCount);

public sealed record SalesReturnsResponse(
    DateOnly From, DateOnly To, string TimeZoneId, IReadOnlyList<SalesReturnRowDto> Items,
    int Page, int PageSize, int TotalCount, SalesReturnsTotalsDto Totals,
    bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity, bool IncludeFinancial, bool IncludeCost,
    DateTimeOffset GeneratedAtUtc);

public sealed record SalesDiscountsRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    string? GroupBy, string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record SalesDiscountGroupDto(
    string Key, string Label, int InvoiceCount, int SaleLineCount, string GrossProductValueText,
    string LineDiscountText, string InvoiceDiscountText, string DiscountTotalText,
    int PriceOverrideCount, string PriceOverrideDeltaText, string? MaxInvoiceDiscountPercentText,
    string? CurrentLimitPercentText, string? CurrentLimitAmountText, int? InvoicesOverCurrentLimit);

public sealed record SalesDiscountTotalsDto(
    int InvoiceCount, int SaleLineCount, string GrossProductValueText, string LineDiscountText,
    string InvoiceDiscountText, string DiscountTotalText, int PriceOverrideCount, string PriceOverrideDeltaText);

public sealed record SalesDiscountsResponse(
    DateOnly From, DateOnly To, string TimeZoneId, string GroupBy,
    IReadOnlyList<SalesDiscountGroupDto> Items, int Page, int PageSize, int TotalGroupCount,
    SalesDiscountTotalsDto Totals, DateTimeOffset GeneratedAtUtc);

public sealed record SalesDiscountLineDto(
    Guid SaleId, long InvoiceNumber, DateTimeOffset PostedAtUtc, Guid ProductId, string ProductNameAr,
    string UnitNameAr, string QuantityText, Guid? CustomerId, string? CustomerNameAr,
    Guid? EmployeeUserId, string? EmployeeName, string GrossAmountText, string LineDiscountText,
    string InvoiceDiscountAllocatedText, string DiscountTotalText, bool IsPriceOverride,
    string PriceOverrideDeltaText, string? DiscountReason, string? PriceOverrideReason);

public sealed record SalesDiscountLinesResponse(
    DateOnly From, DateOnly To, string GroupBy, string? GroupKey,
    IReadOnlyList<SalesDiscountLineDto> Items, int Page, int PageSize, int TotalCount,
    string DiscountTotalText, string PriceOverrideDeltaText, DateTimeOffset GeneratedAtUtc);

public sealed record PaymentMixRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? AccountId, string? Method,
    Guid? EmployeeUserId, Guid? CustomerId, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record PaymentMixRowDto(
    string Method, string MethodLabelAr, Guid? AccountId, string? AccountName,
    int AllocationCount, int InvoiceCount, string GrossAllocationText, string CustomerFeeText,
    string PharmacyFeeText, string NetSettledText, string RefundsByMethodText, string NetAfterRefundsText);

public sealed record PaymentMixTotalsDto(
    int AllocationCount, int InvoiceCount, string GrossAllocationText, string CustomerFeeText,
    string PharmacyFeeText, string NetSettledText, string RefundsByMethodText, string NetAfterRefundsText,
    string FilteredInvoiceTotalText, string AllocationMinusInvoiceTotalText);

public sealed record PaymentMixResponse(
    DateOnly From, DateOnly To, string TimeZoneId, IReadOnlyList<PaymentMixRowDto> Items,
    int Page, int PageSize, int TotalGroupCount, PaymentMixTotalsDto Totals, DateTimeOffset GeneratedAtUtc);

public sealed record HeldSalesRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    string? Status, string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record HeldSaleRowDto(
    Guid Id, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string Status, string StatusLabelAr,
    int AgeDays, Guid StoreId, string StoreNameAr, Guid? CustomerId, string? CustomerNameAr,
    Guid? EmployeeUserId, string? EmployeeName, int LineCount, string? EstimatedTotalText,
    string PaymentMethod, string PaymentMethodLabelAr, string? Notes,
    Guid? CompletedSaleDocumentId, long? CompletedInvoiceNumber,
    DateTimeOffset? CompletedAtUtc, DateTimeOffset? CancelledAtUtc);

public sealed record HeldSalesTotalsDto(
    int HeldCount, string HeldKnownValueText, int HeldUnknownValueCount, DateTimeOffset? OldestHeldAtUtc,
    int? OldestHeldAgeDays, int CreatedInPeriodCount, int CompletedFromPeriodCount,
    int CancelledFromPeriodCount, int StillHeldFromPeriodCount, string? ConversionPercentText);

public sealed record HeldSalesResponse(
    DateOnly? From, DateOnly? To, string TimeZoneId, string Status,
    IReadOnlyList<HeldSaleRowDto> Items, int Page, int PageSize, int TotalCount,
    HeldSalesTotalsDto Totals, bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity,
    DateTimeOffset GeneratedAtUtc);
