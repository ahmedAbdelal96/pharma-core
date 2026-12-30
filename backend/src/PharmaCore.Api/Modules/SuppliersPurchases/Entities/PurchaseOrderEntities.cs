namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public enum PurchaseOrderStatus { Draft, Open, PartiallyReceived, Completed, Cancelled, ClosedShort }
public enum PurchaseOrderLineSourceKind { Manual, Automatic, Added }
public enum PurchaseOrderAllocationStatus { Reserved, Posted }

public sealed class PurchaseOrder
{
    public Guid Id { get; set; }
    public required string OrderNumber { get; set; }
    public Guid SupplierId { get; set; }
    public Guid StoreLocationId { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public string? Notes { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string RequestFingerprint { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }
    public string? CloseShortReason { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public ICollection<PurchaseOrderLine> Lines { get; set; } = [];
}

public sealed class PurchaseOrderLine
{
    public Guid Id { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public int LineNumber { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public required string OrderedNumerator { get; set; }
    public required string OrderedDenominator { get; set; }
    public decimal? ExpectedPublicPrice { get; set; }
    public decimal? ExpectedDiscountPercent { get; set; }
    public string? SupplierProductCode { get; set; }
    public PurchaseOrderLineSourceKind SourceKind { get; set; } = PurchaseOrderLineSourceKind.Added;
    public Guid? InventoryShortageId { get; set; }
    public Guid? ProductStoreMinimumStockId { get; set; }
    public Guid? SourceUnitDefinitionId { get; set; }
    public string? SourceQuantityNumerator { get; set; }
    public string? SourceQuantityDenominator { get; set; }
    public string? Notes { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public ICollection<PurchaseOrderAllocation> Allocations { get; set; } = [];
}

public sealed class PurchaseOrderAllocation
{
    public Guid Id { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public Guid PurchaseDocumentId { get; set; }
    /// <summary>Loose historical link: held invoices may replace line rows while preserving the allocation.</summary>
    public Guid? PurchaseLineId { get; set; }
    public required string QuantityNumerator { get; set; }
    public required string QuantityDenominator { get; set; }
    public required string BonusNumerator { get; set; }
    public required string BonusDenominator { get; set; }
    public PurchaseOrderAllocationStatus Status { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public PurchaseOrderLine PurchaseOrderLine { get; set; } = null!;
}
