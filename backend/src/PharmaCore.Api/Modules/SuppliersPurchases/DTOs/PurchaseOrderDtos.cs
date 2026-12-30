using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

public sealed record PurchaseOrderSupplierCandidate(
    Guid SupplierId,
    string SupplierNameAr,
    string? SupplierProductCode,
    string? LastPublicPriceText,
    string? LastDiscountPercentText,
    string? LastBuyPriceText,
    DateTimeOffset? LastTermsAtUtc,
    bool IsPreferred,
    bool IsSuggested);

public sealed record PurchaseOrderSuggestionItem(
    string SourceKind,
    Guid? ShortageId,
    Guid? MinimumStockId,
    Guid ProductId,
    string ProductNameAr,
    Guid StoreId,
    string StoreNameAr,
    Guid SourceUnitDefinitionId,
    string SourceUnitNameAr,
    string? SellableQuantityText,
    string SuggestedQuantityText,
    Guid SuggestedUnitDefinitionId,
    string SuggestedUnitNameAr,
    string SuggestedQuantityInOrderUnitText,
    string AlreadyOnOpenOrdersQuantityText,
    Guid? SuggestedSupplierId,
    IReadOnlyList<PurchaseOrderSupplierCandidate> Candidates,
    string? Notes);

public sealed record PurchaseOrderSuggestionsResponse(
    IReadOnlyList<PurchaseOrderSuggestionItem> Items,
    DateTimeOffset AsOfUtc);

public sealed class CreatePurchaseOrderLineRequest
{
    [Required] public Guid CatalogProductId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    [StringLength(20)] public string? SourceKind { get; set; }
    public Guid? ShortageId { get; set; }
    public Guid? MinimumStockId { get; set; }
    public Guid? SourceUnitDefinitionId { get; set; }
    [StringLength(120)] public string? SourceQuantityText { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
}

public sealed class CreatePurchaseOrderGroupRequest
{
    [Required] public Guid SupplierId { get; set; }
    [Required] public Guid StoreLocationId { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    [MaxLength(500)] public List<CreatePurchaseOrderLineRequest> Lines { get; set; } = [];
}

public sealed class CreatePurchaseOrdersRequest
{
    [Required, StringLength(200)] public string IdempotencyKey { get; set; } = string.Empty;
    public bool ForceDuplicate { get; set; }
    [StringLength(1000)] public string? ForceDuplicateReason { get; set; }
    [MaxLength(50)] public List<CreatePurchaseOrderGroupRequest> Groups { get; set; } = [];
}

public sealed class UpdatePurchaseOrderRequest
{
    public Guid? SupplierId { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public uint? ConcurrencyToken { get; set; }
    [MaxLength(500)] public List<CreatePurchaseOrderLineRequest> Lines { get; set; } = [];
}

public sealed class PurchaseOrderReasonRequest
{
    [Required, StringLength(1000)] public string Reason { get; set; } = string.Empty;
}

public sealed class ReceivePurchaseOrderLineRequest
{
    [Required] public Guid OrderLineId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    [StringLength(120)] public string? BonusQuantityText { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(120)] public string? BatchReference { get; set; }
    [StringLength(60)] public string? PublicPriceText { get; set; }
    [StringLength(40)] public string? DiscountPercentText { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
}

public sealed class ReceivePurchaseOrderRequest
{
    [Required, StringLength(200)] public string IdempotencyKey { get; set; } = string.Empty;
    /// <summary>Save = حفظ وترحيل فاتورة شراء. Hold = تعليق فاتورة وحجز الكمية.</summary>
    [Required, StringLength(20)] public string Mode { get; set; } = "Save";
    [StringLength(120)] public string? SupplierInvoiceNumber { get; set; }
    public DateOnly? InvoiceDate { get; set; }
    [StringLength(20)] public string? PaymentMode { get; set; }
    [StringLength(40)] public string? PaidAmountText { get; set; }
    public Guid? CashDrawerAccountId { get; set; }
    public Guid? PaymentAccountId { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    [MaxLength(500)] public List<ReceivePurchaseOrderLineRequest> Lines { get; set; } = [];
}

public sealed record PurchaseOrderAllocationResponse(
    Guid Id,
    Guid PurchaseDocumentId,
    string? PurchaseInvoiceNumber,
    string? PurchaseStatus,
    Guid? PurchaseLineId,
    string QuantityText,
    string BonusQuantityText,
    string Status,
    DateTimeOffset CreatedAtUtc);

public sealed record PurchaseOrderLineResponse(
    Guid Id,
    int LineNumber,
    Guid ProductId,
    string ProductNameAr,
    string? Barcode,
    Guid UnitDefinitionId,
    string UnitNameAr,
    string OrderedQuantityText,
    string ReservedQuantityText,
    string ReceivedQuantityText,
    string RemainingQuantityText,
    string? ExpectedPublicPriceText,
    string? ExpectedDiscountPercentText,
    string? SupplierProductCode,
    string SourceKind,
    Guid? ShortageId,
    Guid? MinimumStockId,
    IReadOnlyList<PurchaseOrderAllocationResponse> Allocations);

public sealed record PurchaseOrderResponse(
    Guid Id,
    string OrderNumber,
    Guid SupplierId,
    string SupplierNameAr,
    Guid StoreLocationId,
    string StoreNameAr,
    string Status,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? SentAtUtc,
    DateTimeOffset? ClosedAtUtc,
    string? CancelReason,
    string? CloseShortReason,
    uint ConcurrencyToken,
    IReadOnlyList<PurchaseOrderLineResponse> Lines);

public sealed record ReceivePurchaseOrderResponse(
    PurchaseOrderResponse Order,
    Guid PurchaseDocumentId,
    string PurchaseInvoiceNumber,
    string PurchaseStatus,
    bool WasReplay);
