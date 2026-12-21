namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class ProductStoreMinimumStock
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid StoreId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public string MinimumNumerator { get; set; } = "0";
    public string MinimumDenominator { get; set; } = "1";
    public string? TargetNumerator { get; set; }
    public string? TargetDenominator { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public enum InventoryShortageStatus { Pending, PartiallyFulfilled, Resolved, Cancelled }
public enum InventoryShortageSource { Manual, Pos }

public sealed class InventoryShortage
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid StoreId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public string RequestedNumerator { get; set; } = "0";
    public string RequestedDenominator { get; set; } = "1";
    public Guid? PreferredSupplierId { get; set; }
    public string? Notes { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public InventoryShortageSource Source { get; set; }
    public InventoryShortageStatus Status { get; set; } = InventoryShortageStatus.Pending;
    public string? ResolutionReason { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
}

public sealed class InventoryShortagePurchaseLink
{
    public Guid Id { get; set; }
    public Guid ShortageId { get; set; }
    public Guid PurchaseDocumentId { get; set; }
    public Guid PurchaseLineId { get; set; }
    public string PreparedQuantityNumerator { get; set; } = "0";
    public string PreparedQuantityDenominator { get; set; } = "1";
    public DateTimeOffset CreatedAtUtc { get; set; }
}
