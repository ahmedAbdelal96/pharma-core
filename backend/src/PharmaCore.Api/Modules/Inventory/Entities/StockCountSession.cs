namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class StockCountSession
{
    public Guid Id { get; set; }
    public Guid StoreLocationId { get; set; }
    public StockCountSessionStatus Status { get; set; } = StockCountSessionStatus.Draft;
    public string? ScopeReference { get; set; }
    public DateTimeOffset? ExpectedAsOfUtc { get; set; }
    public string? Reason { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<StockCountLine> Lines { get; set; } = [];
}
