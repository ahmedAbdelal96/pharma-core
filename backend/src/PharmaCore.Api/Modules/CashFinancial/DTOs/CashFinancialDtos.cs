using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.DTOs;

public sealed class CreateFinancialAccountRequest
{
    [Required] public Guid StoreLocationId { get; set; }
    public FinancialAccountType Type { get; set; }
    [Required, StringLength(160)] public string Name { get; set; } = string.Empty;
    [StringLength(120)] public string? ExternalReferenceMasked { get; set; }
    public bool IsDefault { get; set; }
    public bool RequireCashierShift { get; set; }
    public PaymentFeeMode PaymentFeeMode { get; set; }
    public string PaymentFeeValueText { get; set; } = "0";
    public string? PaymentFeeMinimumText { get; set; }
    public string? PaymentFeeMaximumText { get; set; }
    public PaymentFeeBearer PaymentFeeBearer { get; set; }
    public bool AllowCustomerFee { get; set; }
    public Guid? AssignedUserId { get; set; }
}

public sealed class UpdateFinancialAccountRequest
{
    [Required, StringLength(160)] public string Name { get; set; } = string.Empty;
    public bool? IsActive { get; set; }
    public bool? IsDefault { get; set; }
    public bool? RequireCashierShift { get; set; }
    public PaymentFeeMode? PaymentFeeMode { get; set; }
    public string? PaymentFeeValueText { get; set; }
    public string? PaymentFeeMinimumText { get; set; }
    public string? PaymentFeeMaximumText { get; set; }
    public PaymentFeeBearer? PaymentFeeBearer { get; set; }
    public bool? AllowCustomerFee { get; set; }
    public Guid? AssignedUserId { get; set; }
    [Range(1, uint.MaxValue)] public uint ConcurrencyToken { get; set; }
}

public sealed class QueryAccountMovementsRequest { public Guid? AccountId { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public PageRequest ToPageRequest() => new(Page, PageSize); }

public sealed record FinancialAccountResponse(Guid Id, Guid StoreLocationId, FinancialAccountType Type, string Name, string? ExternalReferenceMasked, string Currency, bool IsActive, bool IsDefault, Guid? AssignedUserId, string BalanceText, DateTimeOffset UpdatedAtUtc, uint ConcurrencyToken, bool RequireCashierShift = false, PaymentFeeMode PaymentFeeMode = PaymentFeeMode.None, string PaymentFeeValueText = "0", string? PaymentFeeMinimumText = null, string? PaymentFeeMaximumText = null, PaymentFeeBearer PaymentFeeBearer = PaymentFeeBearer.Pharmacy, bool AllowCustomerFee = false, string TypeLabelAr = "");
public sealed record CheckoutAccountOption(Guid Id, FinancialAccountType Type, string Name, string? ExternalReferenceMasked, bool IsDefault, PaymentFeeMode PaymentFeeMode = PaymentFeeMode.None, string PaymentFeeValueText = "0", string? PaymentFeeMinimumText = null, string? PaymentFeeMaximumText = null, PaymentFeeBearer PaymentFeeBearer = PaymentFeeBearer.Pharmacy, bool AllowCustomerFee = false, string TypeLabelAr = "");
/// <summary>Lightweight account option for comboboxes (expense source, collection destination).</summary>
public sealed record FinancialAccountOption(Guid Id, Guid StoreLocationId, FinancialAccountType Type, string TypeLabelAr, string Name, bool IsDefault);
public sealed record CheckoutFinancialContext(IReadOnlyList<CheckoutAccountOption> Accounts, string Currency, string Policy);
public sealed record AccountMovementResponse(Guid Id, Guid AccountId, FinancialMovementType MovementType, string AmountText, string SourceModule, string SourceDocumentId, string? SourceLineId, ExternalReconciliationStatus ExternalReconciliationStatus, DateTimeOffset CreatedAtUtc, string? Reason = null, Guid? ReversesMovementId = null, Guid? TransferGroupId = null, DateOnly? BusinessDate = null, string? ClassificationCode = null, string? ActorDisplayName = null);
public sealed class QueryFinancialAccountStatementRequest
{
    [Required] public DateOnly From { get; set; }
    [Required] public DateOnly To { get; set; }
    public string? Search { get; set; }
    public FinancialMovementType? MovementType { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
public sealed record FinancialAccountStatementResponse(Guid AccountId, string AccountName, DateOnly From, DateOnly To, string OpeningBalanceText, string IncomingText, string OutgoingText, string ClosingBalanceText, long MovementCount, IReadOnlyList<AccountMovementResponse> Items, int Page, int PageSize, int TotalCount, int TotalPages);
public sealed record CashierShiftResponse(Guid Id, Guid AccountId, string AccountName, Guid CashierUserId, string CashierDisplayName, DateOnly BusinessDate, string OpeningCountText, string? ExpectedClosingText, string? CountedClosingText, string? VarianceText, string Status, string? CloseReason, string? ReviewNote, Guid? HandedOverToUserId, DateTimeOffset OpenedAtUtc, DateTimeOffset? ClosedAtUtc, bool ClosedWithoutCount = false, Guid? ClosedByUserId = null);
public sealed record ShiftCashierOption(Guid UserId, string DisplayName);
public sealed class OpenCashierShiftRequest { [Required] public Guid AccountId { get; set; } [Required, StringLength(40)] public string OpeningCountText { get; set; } = string.Empty; }
public sealed class CloseCashierShiftRequest
{
    /// <summary>Optional: omit to close without count (نسي تقفيل الوردية) — never blocks the next cashier.</summary>
    [StringLength(40)] public string? CountedClosingText { get; set; }
    [StringLength(500)] public string? Reason { get; set; }
    /// <summary>Handover only: the next cashier's own opening count (what they found), independent of the closing count.</summary>
    [StringLength(40)] public string? OpeningCountText { get; set; }
}
public sealed class ReviewCashierShiftRequest { [Required, StringLength(500)] public string ReviewNote { get; set; } = string.Empty; }
public sealed record CashierShiftPolicyRequest(bool Required);
public sealed record CustomerReceivableResponse(Guid Id, Guid CustomerId, string SourceDocumentId, string OriginalAmountText, string OutstandingAmountText, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, IReadOnlyList<CustomerCollectionAllocationResponse> Allocations);
public sealed record CustomerCollectionAllocationResponse(Guid Id, Guid AccountMovementId, Guid CustomerReceivableId, string AmountText, DateTimeOffset CreatedAtUtc);

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SaleTenderMethod
{
    CashDrawer,
    InstaPay,
    Wallet,
    Credit,
    /// <summary>Pay from the customer's credit balance (له رصيد عند الصيدلية); consumed FIFO from CustomerCreditEntry rows, no cash movement.</summary>
    CustomerCredit,
    VodafoneCash,
    Safe
}

public sealed record SaleSettlementAllocation(SaleTenderMethod Method, string AmountText, Guid? AccountId = null, string? OperatorReference = null, string? FeeOverrideText = null, string? FeeOverrideReason = null, bool AcceptCustomerFee = false, string FeeAmountText = "0", string CustomerFeeAmountText = "0", string PharmacyFeeAmountText = "0", string FeePolicySnapshot = "None");
public sealed record SaleSettlementRequest(Guid SaleId, Guid StoreLocationId, Guid? CustomerId, string TotalText, IReadOnlyList<SaleSettlementAllocation> Allocations, string IdempotencyKey, string? CashReceivedText = null);
public sealed record SaleSettlementResult(IReadOnlyList<Guid> MovementIds, Guid? ReceivableId, string CollectedText, string CreditText, string ChangeText, string ExternalReconciliationStatus, string FinancialStatus = "POSTED", IReadOnlyList<CustomerCollectionAllocationResponse>? Allocations = null, IReadOnlyList<SaleSettlementAllocation>? FeeAllocations = null,
    string? CustomerBalanceBeforeText = null, string? CustomerBalanceAfterText = null, string? CustomerBalanceDirectionAfter = null,
    string CustomerCreditUsedText = "0", string CreditCreatedText = "0");
public sealed record SaleRefundRequest(Guid ReturnId, Guid SaleId, Guid StoreLocationId, Guid? CustomerId, SaleTenderMethod Method, string AmountText, string MaximumEligibleAmountText, Guid? AccountId, string IdempotencyKey);

public sealed class CustomerCollectionRequest
{
    [Required] public Guid CustomerId { get; set; }
    [Required] public Guid StoreLocationId { get; set; }
    /// <summary>Any free amount: partial, full, overpayment, or an advance deposit (توريد) at zero balance. Excess becomes customer credit.</summary>
    public string AmountText { get; set; } = string.Empty;
    /// <summary>Alias accepted for AmountText.</summary>
    public string? Amount { get; set; }
    public FinancialAccountType Method { get; set; } = FinancialAccountType.CashDrawer;
    public Guid? AccountId { get; set; }
    [StringLength(200)] public string? OperatorReference { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    /// <summary>Optional explicit FIFO override; when empty the amount is allocated oldest-first and any excess becomes credit.</summary>
    public List<CustomerCollectionAllocationRequest>? Allocations { get; set; } = [];
}

public sealed record CustomerCollectionAllocationRequest(Guid CustomerReceivableId, string AmountText);

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum CashMovementOperation { Deposit, Withdrawal, Expense, OtherIncome, Transfer, OwnerContribution, OwnerWithdrawal }
public sealed record CashMovementRequest(Guid AccountId, Guid? DestinationAccountId, CashMovementOperation Operation, string AmountText, string Reason, string IdempotencyKey, string? OperatorReference = null);
public sealed record CashMovementResult(IReadOnlyList<Guid> MovementIds, string AmountText, string Operation);
public sealed record ReverseCashMovementRequest(string Reason, string IdempotencyKey);
public sealed record SupplierRefundRequest(Guid StoreLocationId, FinancialAccountType Method, Guid? AccountId, string AmountText, string IdempotencyKey, string? OperatorReference = null, IReadOnlyList<SupplierPaymentAllocationRequest>? Allocations = null);

public sealed record SupplierPaymentAllocationRequest(Guid SupplierPayableId, string AmountText);
public sealed record SupplierPaymentRequest(Guid StoreLocationId, FinancialAccountType Method, Guid? AccountId, string AmountText, string IdempotencyKey, string? OperatorReference = null, IReadOnlyList<SupplierPaymentAllocationRequest>? Allocations = null);
public sealed record ReverseSupplierPaymentRequest(string Reason, string IdempotencyKey);
public sealed record SupplierSettlementResult(Guid MovementId, string AmountText, string Status, IReadOnlyList<SupplierPaymentAllocationResponse> Allocations,
    string? SupplierBalanceBeforeText = null, string? SupplierBalanceAfterText = null, string? SupplierBalanceDirectionAfter = null, string CreditCreatedText = "0");
public sealed record SupplierPaymentAllocationResponse(Guid SupplierPayableId, string AmountText, string SourceDocumentId, string? InvoiceNumber, DateOnly? InvoiceDate);
public sealed record SupplierPayableResponse(Guid Id, Guid SupplierId, string SourceDocumentId, string? InvoiceNumber, DateOnly? InvoiceDate, string OriginalAmountText, string OutstandingAmountText, DateTimeOffset CreatedAtUtc);
/// <summary>Signed supplier balance: positive = على الصيدلية للمورد, negative = للمورد رصيد عند الصيدلية (overpayment/return credit), zero = خالص. MaxPayableLimitText null = open/unlimited.</summary>
/// <summary>Items is one server page (Page/PageSize, API max 100) of the
/// filtered payable rows; TotalItemCount is the full filtered count and the
/// balance totals always cover every row, never just the page. Print/export
/// must page through all TotalItemCount rows under the 10,000-row bound.</summary>
public sealed record SupplierStatementResponse(Guid SupplierId, string SupplierNameAr, string TotalDueText, string CreditDueText, IReadOnlyList<SupplierPayableResponse> Items,
    string BalanceText = "0", string Direction = "SETTLED", string DirectionText = "خالص", string? MaxPayableLimitText = null,
    int TotalItemCount = 0, int Page = 1, int PageSize = 25);

public sealed record CreateFinancialOpeningBalanceRequest(FinancialOpeningBalanceTargetType TargetType, Guid TargetId, string AmountText, DateOnly EffectiveDate, string Reason, string IdempotencyKey, IReadOnlyList<Guid>? SourceEvidenceIds = null);
public sealed record ReviewFinancialOpeningBalanceRequest(string Decision, string? ReviewNote = null);
public sealed record FinancialOpeningBalanceResponse(Guid Id, FinancialOpeningBalanceTargetType TargetType, Guid TargetId, string AmountText, DateOnly EffectiveDate, string Reason, IReadOnlyList<Guid> SourceEvidenceIds, FinancialOpeningBalanceStatus Status, Guid CreatedByUserId, Guid? ApprovedByUserId, DateTimeOffset CreatedAtUtc, DateTimeOffset? ApprovedAtUtc, string? ReviewNote);
public sealed record CashBalanceReconciliationRequest(Guid AccountId, DateOnly BusinessDate, string CountedBalanceText, string Reason);
public sealed record CashBalanceReconciliationResponse(Guid Id, Guid AccountId, DateOnly BusinessDate, string BookBalanceText, string CountedBalanceText, string VarianceText, string Status, string Reason, Guid ActorUserId, DateTimeOffset CreatedAtUtc);
public sealed record CustomerFinancialStatementResponse(Guid CustomerId, string CustomerNameAr, string BalanceDueText, IReadOnlyList<CustomerReceivableResponse> Receivables);

/// <summary>
/// Server-aggregated signed customer balance over ALL receivables and credit
/// entries (never a page). Positive BalanceText = عليه (owed by customer),
/// negative = له (pharmacy owes the customer), zero = خالص.
/// CreditLimitText null = open/unlimited.
/// </summary>
public sealed record CustomerBalanceResponse(
    Guid CustomerId,
    string CustomerNameAr,
    string BalanceText,
    string Direction,
    string DirectionText,
    string OwedText,
    string CreditText,
    string? CreditLimitText,
    bool CreditEligible,
    bool IsActive,
    int OpenReceivableCount = 0,
    int OpenCreditEntryCount = 0);
