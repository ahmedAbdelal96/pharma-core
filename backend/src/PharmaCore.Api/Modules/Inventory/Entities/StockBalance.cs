namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class StockBalance
{
    public Guid Id { get; set; }
    public Guid StockIdentityId { get; set; }
    public decimal? Quantity { get; set; }
    public string? ExactQuantityNumerator { get; set; }
    public string? ExactQuantityDenominator { get; set; }
    public InventoryStockStatus Status { get; set; } = InventoryStockStatus.NotEstablished;
    public string EvidenceSource { get; set; } = "NO_APPROVED_OPENING_BALANCE";
    public DateTimeOffset? AsOfUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public StockIdentity StockIdentity { get; set; } = null!;
}
