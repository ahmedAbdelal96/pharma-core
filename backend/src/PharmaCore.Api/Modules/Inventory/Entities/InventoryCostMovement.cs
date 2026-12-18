namespace PharmaCore.Api.Modules.Inventory.Entities;

/// <summary>
/// Current-state projection for a receipt cost layer. The immutable
/// InventoryCostMovement rows are the audit source; this row is updated only
/// while the owning stock identity is locked.
/// </summary>
public sealed class InventoryCostLayer
{
    public Guid Id { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid? SourceStockMovementId { get; set; }
    public Guid? SourceOpeningBaselineId { get; set; }
    public Guid? ParentCostLayerId { get; set; }
    public string SourceDocumentId { get; set; } = string.Empty;
    public string? SourceLineId { get; set; }
    public InventoryCostStatus Status { get; set; }
    public string Currency { get; set; } = "EGP";
    public decimal? SourceAmount { get; set; }
    public decimal? OriginalValue { get; set; }
    public decimal? RemainingValue { get; set; }
    public decimal? UnitCostScale12 { get; set; }
    public string OriginalQuantityNumerator { get; set; } = "0";
    public string OriginalQuantityDenominator { get; set; } = "1";
    public string RemainingQuantityNumerator { get; set; } = "0";
    public string RemainingQuantityDenominator { get; set; } = "1";
    public DateTimeOffset EffectiveAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Append-only valuation evidence for each posted stock movement.</summary>
public sealed class InventoryCostMovement
{
    public Guid Id { get; set; }
    public Guid? StockMovementId { get; set; }
    public Guid? SourceOpeningBaselineId { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid CostLayerId { get; set; }
    public Guid? OriginalCostMovementId { get; set; }
    public int AllocationOrder { get; set; }
    public Guid? ActorUserId { get; set; }
    public InventoryCostMovementKind Kind { get; set; }
    public InventoryCostStatus Status { get; set; }
    public string QuantityNumerator { get; set; } = "0";
    public string QuantityDenominator { get; set; } = "1";
    public decimal? Amount { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? SourceEvidenceReference { get; set; }
    public DateTimeOffset EffectiveAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum InventoryCostStatus
{
    Unknown,
    Verified,
    VerifiedZero,
    Partial,
    Unavailable
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum InventoryCostMovementKind
{
    Opening,
    Receipt,
    SaleIssue,
    SaleReturnRestore,
    PurchaseReturnRelief,
    TransferOut,
    TransferIn,
    Adjustment,
    Reversal,
    OpeningCostApproval,
    HistoricalCostCorrection
}
