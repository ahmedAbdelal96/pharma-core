namespace PharmaCore.Api.Modules.Sales.Interfaces;

/// <summary>
/// R9 sales reporting contracts. One definition per number (metric dictionary §9):
/// gross invoice value is the posted invoice total including service charges;
/// product net is gross minus service; discount is line gross minus line total;
/// commercial returns are valued from the original sale-line net allocation by
/// return-event business date; held sales never enter posted totals.
/// </summary>
public sealed record SalesDetailReadQuery(
    DateOnly From, DateOnly To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    string? Settlement, string? PaymentMethod, Guid? AccountId, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize,
    bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity, bool IncludePayments);

public sealed record SalesDetailPayment(string Method, Guid? AccountId, string? AccountName,
    decimal Amount, decimal CustomerFee, decimal PharmacyFee);

public sealed record SalesDetailRow(
    Guid Id, long DocumentNumber, DateTimeOffset PostedAtUtc, Guid StoreId, string StoreNameAr,
    Guid? CustomerId, string? CustomerNameAr, Guid? EmployeeUserId, string? EmployeeName,
    int LineCount, decimal GrossProductValue, decimal LineDiscount, decimal InvoiceDiscount,
    decimal DiscountTotal, decimal ProductNetValue, decimal ServiceIncome, decimal InvoiceTotal,
    string SettlementKind, decimal SettledNowAmount, decimal CreditAmount,
    decimal ReturnsAgainstInvoice, int ReturnDocumentCount, decimal NetAfterReturnsAgainstInvoice,
    IReadOnlyList<SalesDetailPayment>? Payments);

public sealed record SalesDetailBucket(int Key, int InvoiceCount, decimal InvoiceTotal);

public sealed record SalesDetailTotals(
    int InvoiceCount, int LineCount, decimal GrossProductValue, decimal LineDiscount,
    decimal InvoiceDiscount, decimal DiscountTotal, decimal ProductNetValue, decimal ServiceIncome,
    decimal GrossInvoiceValue, decimal SettledNowAmount, decimal CreditAmount,
    int CashInvoiceCount, int CreditInvoiceCount, int MixedInvoiceCount, int UnknownSettlementCount,
    decimal ReturnsAgainstFilteredInvoices, int ReturnsAgainstFilteredInvoiceCount,
    decimal? PeriodCommercialReturns, int? PeriodReturnDocumentCount, int? PeriodUnresolvedReturnCount,
    decimal? NetSalesPeriodBasis, string? NetSalesUnavailableReasonAr);

public sealed record SalesDetailReadResult(
    IReadOnlyList<SalesDetailRow> Items, int Page, int PageSize, int TotalCount,
    SalesDetailTotals Totals, IReadOnlyList<SalesDetailBucket> ByHour,
    IReadOnlyList<SalesDetailBucket> ByDayOfWeek);

public sealed record SalesReturnsReadQuery(
    DateOnly From, DateOnly To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    Guid? ProductId, string? Disposition, string? RefundMethod, bool? HasInvoice, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize,
    bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity, bool IncludeFinancial, bool IncludeCost);

public sealed record SalesReturnLineRow(
    Guid Id, Guid? OriginalSaleLineId, Guid? ProductId, string? ProductNameAr, Guid? UnitId,
    string? UnitNameAr, string QuantityText, string Disposition,
    decimal? CommercialValue, decimal? RefundAmount, bool NoRefund,
    decimal? CostReversal, string CostReversalStatus);

public sealed record SalesReturnRow(
    Guid Id, long DocumentNumber, DateTimeOffset CreatedAtUtc, Guid? OriginalSaleId,
    long? OriginalInvoiceNumber, Guid? StoreId, string? StoreNameAr,
    Guid? CustomerId, string? CustomerNameAr, Guid? EmployeeUserId, string? EmployeeName,
    string Reason, string? RefundMethod, string RefundSettlementKind,
    decimal? RefundAmount, decimal? CustomerCreditAmount, decimal? CashRefundAmount,
    decimal? CommercialValue, int UnknownCommercialLineCount,
    decimal? CostReversal, int UnknownCostLineCount,
    IReadOnlyList<SalesReturnLineRow> Lines);

public sealed record SalesReturnsTotals(
    int ReturnCount, int LineCount, int WithInvoiceCount, int WithoutInvoiceCount,
    decimal? CommercialValue, int UnknownCommercialLineCount,
    decimal? RefundAmount, decimal? CashRefundAmount, decimal? CustomerCreditAmount,
    int NoRefundCount, decimal? CostReversal, int UnknownCostLineCount,
    int AvailableLineCount, int QuarantineLineCount, int RejectedLineCount);

public sealed record SalesReturnsReadResult(
    IReadOnlyList<SalesReturnRow> Items, int Page, int PageSize, int TotalCount,
    SalesReturnsTotals Totals);

public sealed record SalesDiscountReadQuery(
    DateOnly From, DateOnly To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    string GroupBy, string? Search, string? SortBy, string? SortDirection, int Page, int PageSize,
    bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity);

public sealed record SalesDiscountGroupRow(
    string Key, string Label, int InvoiceCount, int SaleLineCount, decimal GrossProductValue,
    decimal LineDiscount, decimal InvoiceDiscount, decimal DiscountTotal,
    int PriceOverrideCount, decimal PriceOverrideDelta,
    decimal? MaxInvoiceDiscountPercent, decimal? CurrentLimitPercent, decimal? CurrentLimitAmount,
    int? InvoicesOverCurrentLimit);

public sealed record SalesDiscountTotals(
    int InvoiceCount, int SaleLineCount, decimal GrossProductValue, decimal LineDiscount,
    decimal InvoiceDiscount, decimal DiscountTotal, int PriceOverrideCount, decimal PriceOverrideDelta);

public sealed record SalesDiscountReadResult(
    string GroupBy, IReadOnlyList<SalesDiscountGroupRow> Items, int Page, int PageSize,
    int TotalGroupCount, SalesDiscountTotals Totals);

public sealed record SalesDiscountLineRow(
    Guid SaleId, long InvoiceNumber, DateTimeOffset PostedAtUtc, Guid ProductId, string ProductNameAr,
    string UnitNameAr, string QuantityText, Guid? CustomerId, string? CustomerNameAr,
    Guid? EmployeeUserId, string? EmployeeName, decimal GrossAmount, decimal LineDiscount,
    decimal InvoiceDiscountAllocated, decimal DiscountTotal, bool IsPriceOverride,
    decimal PriceOverrideDelta, string? DiscountReason, string? PriceOverrideReason);

public sealed record SalesDiscountLinesResult(
    IReadOnlyList<SalesDiscountLineRow> Items, int Page, int PageSize, int TotalCount,
    decimal DiscountTotal, decimal PriceOverrideDelta);

public sealed record PaymentMixReadQuery(
    DateOnly From, DateOnly To, Guid? StoreId, Guid? AccountId, string? Method,
    Guid? EmployeeUserId, Guid? CustomerId, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record PaymentMixRow(
    string Method, Guid? AccountId, string? AccountName, int AllocationCount, int InvoiceCount,
    decimal GrossAllocation, decimal CustomerFee, decimal PharmacyFee, decimal NetSettled,
    decimal RefundsByMethod, decimal NetAfterRefunds);

public sealed record PaymentMixTotals(
    int AllocationCount, int InvoiceCount, decimal GrossAllocation, decimal CustomerFee,
    decimal PharmacyFee, decimal NetSettled, decimal RefundsByMethod, decimal NetAfterRefunds,
    decimal FilteredInvoiceTotal, decimal AllocationMinusInvoiceTotal);

public sealed record PaymentMixReadResult(
    IReadOnlyList<PaymentMixRow> Items, int Page, int PageSize, int TotalGroupCount,
    PaymentMixTotals Totals);

public sealed record HeldSalesReadQuery(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? CustomerId, Guid? EmployeeUserId,
    string? Status, string? Search, string? SortBy, string? SortDirection, int Page, int PageSize,
    bool IncludeCustomerIdentity, bool IncludeEmployeeIdentity);

public sealed record HeldSaleRow(
    Guid Id, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string Status,
    Guid StoreId, string StoreNameAr, Guid? CustomerId, string? CustomerNameAr,
    Guid? EmployeeUserId, string? EmployeeName, int LineCount, decimal? EstimatedTotal,
    string PaymentMethod, string? Notes, Guid? CompletedSaleDocumentId, long? CompletedInvoiceNumber,
    DateTimeOffset? CompletedAtUtc, DateTimeOffset? CancelledAtUtc);

public sealed record HeldSalesTotals(
    int HeldCount, decimal HeldKnownValue, int HeldUnknownValueCount, DateTimeOffset? OldestHeldAtUtc,
    int CreatedInPeriodCount, int CompletedFromPeriodCount, int CancelledFromPeriodCount,
    int StillHeldFromPeriodCount, decimal? ConversionPercent);

public sealed record HeldSalesReadResult(
    IReadOnlyList<HeldSaleRow> Items, int Page, int PageSize, int TotalCount, HeldSalesTotals Totals);
