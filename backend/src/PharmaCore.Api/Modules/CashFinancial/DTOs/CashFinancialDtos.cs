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
public sealed record AccountMovementResponse(Guid Id, Guid AccountId, FinancialMovementType MovementType, string AmountText, string SourceModule, string SourceDocumentId, string? SourceLineId, ExternalReconciliationStatus ExternalReconciliationStatus, DateTimeOffset CreatedAtUtc);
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
