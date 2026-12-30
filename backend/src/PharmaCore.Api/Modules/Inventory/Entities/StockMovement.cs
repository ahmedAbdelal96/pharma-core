namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class StockMovement
{
    public Guid Id { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid StoreLocationId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public Guid? PackagingDefinitionId { get; set; }
    public int? PackagingVersionNumber { get; set; }
    public string? ConversionOutcome { get; set; }
    public decimal? Quantity { get; set; }
    public string? ExactQuantityNumerator { get; set; }
    public string? ExactQuantityDenominator { get; set; }
    public string? RequestedQuantityText { get; set; }
    public InventoryCostStatus CostStatus { get; set; } = InventoryCostStatus.Unknown;
    public decimal? CostAmount { get; set; }
    public ReturnStockDisposition? ReturnDisposition { get; set; }
    public InventoryLossReason? LossReason { get; set; }
    public Guid? ReturnOfMovementId { get; set; }
    public Guid? TransferId { get; set; }
    public Guid? PairedMovementId { get; set; }
    public Guid? ReversalOfTransferId { get; set; }
    public StockMovementType MovementType { get; set; }
    public StockMovementState State { get; set; } = StockMovementState.Intent;
    public string SourceModule { get; set; } = string.Empty;
    public string SourceDocumentId { get; set; } = string.Empty;
    public string? SourceLineId { get; set; }
    public int PostingVersion { get; set; } = 1;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? CorrelationId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? BalanceBeforeExactNumerator { get; set; }
    public string? BalanceBeforeExactDenominator { get; set; }
    public string? BalanceAfterExactNumerator { get; set; }
    public string? BalanceAfterExactDenominator { get; set; }
    public Guid? StockCountItemId { get; set; }
    public Guid? ReversalOfMovementId { get; set; }
    public DateTimeOffset EffectiveAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }

    public StockIdentity StockIdentity { get; set; } = null!;
}
