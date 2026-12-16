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
    public Guid? AssignedUserId { get; set; }
}

public sealed class UpdateFinancialAccountRequest
{
    [Required, StringLength(160)] public string Name { get; set; } = string.Empty;
    public bool? IsActive { get; set; }
    public bool? IsDefault { get; set; }
    public Guid? AssignedUserId { get; set; }
    [Range(1, uint.MaxValue)] public uint ConcurrencyToken { get; set; }
}

public sealed class QueryAccountMovementsRequest { public Guid? AccountId { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public PageRequest ToPageRequest() => new(Page, PageSize); }

public sealed record FinancialAccountResponse(Guid Id, Guid StoreLocationId, FinancialAccountType Type, string Name, string? ExternalReferenceMasked, string Currency, bool IsActive, bool IsDefault, Guid? AssignedUserId, string BalanceText, DateTimeOffset UpdatedAtUtc, uint ConcurrencyToken);
public sealed record CheckoutAccountOption(Guid Id, FinancialAccountType Type, string Name, string? ExternalReferenceMasked, bool IsDefault);
public sealed record CheckoutFinancialContext(IReadOnlyList<CheckoutAccountOption> Accounts, string Currency, string Policy);
public sealed record AccountMovementResponse(Guid Id, Guid AccountId, FinancialMovementType MovementType, string AmountText, string SourceModule, string SourceDocumentId, string? SourceLineId, ExternalReconciliationStatus ExternalReconciliationStatus, DateTimeOffset CreatedAtUtc, string? Reason = null, Guid? ReversesMovementId = null, Guid? TransferGroupId = null);
public sealed record CustomerReceivableResponse(Guid Id, Guid CustomerId, string SourceDocumentId, string OriginalAmountText, string OutstandingAmountText, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, IReadOnlyList<CustomerCollectionAllocationResponse> Allocations);
public sealed record CustomerCollectionAllocationResponse(Guid Id, Guid AccountMovementId, Guid CustomerReceivableId, string AmountText, DateTimeOffset CreatedAtUtc);

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SaleTenderMethod
{
    CashDrawer,
    InstaPay,
    Wallet,
    Credit
}

public sealed record SaleSettlementAllocation(SaleTenderMethod Method, string AmountText, Guid? AccountId = null, string? OperatorReference = null);
public sealed record SaleSettlementRequest(Guid SaleId, Guid StoreLocationId, Guid? CustomerId, string TotalText, IReadOnlyList<SaleSettlementAllocation> Allocations, string IdempotencyKey, string? CashReceivedText = null);
public sealed record SaleSettlementResult(IReadOnlyList<Guid> MovementIds, Guid? ReceivableId, string CollectedText, string CreditText, string ChangeText, string ExternalReconciliationStatus, string FinancialStatus = "POSTED", IReadOnlyList<CustomerCollectionAllocationResponse>? Allocations = null);
public sealed record SaleRefundRequest(Guid ReturnId, Guid SaleId, Guid StoreLocationId, Guid? CustomerId, SaleTenderMethod Method, string AmountText, string MaximumEligibleAmountText, Guid? AccountId, string IdempotencyKey);

public sealed class CustomerCollectionRequest
{
    [Required] public Guid CustomerId { get; set; }
    [Required] public Guid StoreLocationId { get; set; }
    [Required] public string AmountText { get; set; } = string.Empty;
    [Required] public FinancialAccountType Method { get; set; }
    public Guid? AccountId { get; set; }
    [StringLength(200)] public string? OperatorReference { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    public List<CustomerCollectionAllocationRequest> Allocations { get; set; } = [];
}

public sealed record CustomerCollectionAllocationRequest(Guid CustomerReceivableId, string AmountText);

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum CashMovementOperation { Deposit, Withdrawal, Expense, OtherIncome, Transfer }
public sealed record CashMovementRequest(Guid AccountId, Guid? DestinationAccountId, CashMovementOperation Operation, string AmountText, string Reason, string IdempotencyKey, string? OperatorReference = null);
public sealed record CashMovementResult(IReadOnlyList<Guid> MovementIds, string AmountText, string Operation);
public sealed record ReverseCashMovementRequest(string Reason, string IdempotencyKey);
public sealed record SupplierRefundRequest(Guid StoreLocationId, FinancialAccountType Method, Guid? AccountId, string AmountText, string IdempotencyKey, string? OperatorReference = null, IReadOnlyList<SupplierPaymentAllocationRequest>? Allocations = null);

public sealed record SupplierPaymentAllocationRequest(Guid SupplierPayableId, string AmountText);
public sealed record SupplierPaymentRequest(Guid StoreLocationId, FinancialAccountType Method, Guid? AccountId, string AmountText, string IdempotencyKey, string? OperatorReference = null, IReadOnlyList<SupplierPaymentAllocationRequest>? Allocations = null);
public sealed record ReverseSupplierPaymentRequest(string Reason, string IdempotencyKey);
public sealed record SupplierSettlementResult(Guid MovementId, string AmountText, string Status, IReadOnlyList<SupplierPaymentAllocationResponse> Allocations);
public sealed record SupplierPaymentAllocationResponse(Guid SupplierPayableId, string AmountText, string SourceDocumentId, string? InvoiceNumber, DateOnly? InvoiceDate);
public sealed record SupplierPayableResponse(Guid Id, Guid SupplierId, string SourceDocumentId, string? InvoiceNumber, DateOnly? InvoiceDate, string OriginalAmountText, string OutstandingAmountText, DateTimeOffset CreatedAtUtc);
public sealed record SupplierStatementResponse(Guid SupplierId, string SupplierNameAr, string TotalDueText, string CreditDueText, IReadOnlyList<SupplierPayableResponse> Items);

public sealed record CreateFinancialOpeningBalanceRequest(FinancialOpeningBalanceTargetType TargetType, Guid TargetId, string AmountText, DateOnly EffectiveDate, string Reason, string IdempotencyKey, IReadOnlyList<Guid>? SourceEvidenceIds = null);
public sealed record ReviewFinancialOpeningBalanceRequest(string Decision, string? ReviewNote = null);
public sealed record FinancialOpeningBalanceResponse(Guid Id, FinancialOpeningBalanceTargetType TargetType, Guid TargetId, string AmountText, DateOnly EffectiveDate, string Reason, IReadOnlyList<Guid> SourceEvidenceIds, FinancialOpeningBalanceStatus Status, Guid CreatedByUserId, Guid? ApprovedByUserId, DateTimeOffset CreatedAtUtc, DateTimeOffset? ApprovedAtUtc, string? ReviewNote);
public sealed record CashBalanceReconciliationRequest(Guid AccountId, DateOnly BusinessDate, string CountedBalanceText, string Reason);
public sealed record CashBalanceReconciliationResponse(Guid Id, Guid AccountId, DateOnly BusinessDate, string BookBalanceText, string CountedBalanceText, string VarianceText, string Status, string Reason, Guid ActorUserId, DateTimeOffset CreatedAtUtc);
public sealed record CustomerFinancialStatementResponse(Guid CustomerId, string CustomerNameAr, string BalanceDueText, IReadOnlyList<CustomerReceivableResponse> Receivables);
