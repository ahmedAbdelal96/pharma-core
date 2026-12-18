namespace PharmaCore.Api.Modules.Inventory.Entities;

/// <summary>
/// Immutable point-in-time projection of a cost layer after a posted cost event.
/// Snapshot time is the committed observation time; it does not backdate later corrections.
/// </summary>
public sealed class InventoryCostLayerSnapshot
{
    public Guid Id { get; set; }
    public Guid CostLayerId { get; set; }
    public Guid CostMovementId { get; set; }
    public int Sequence { get; set; }
    public DateTimeOffset CapturedAtUtc { get; set; }
    public InventoryCostStatus Status { get; set; }
    public string RemainingQuantityNumerator { get; set; } = "0";
    public string RemainingQuantityDenominator { get; set; } = "1";
    public decimal? RemainingValue { get; set; }
}
