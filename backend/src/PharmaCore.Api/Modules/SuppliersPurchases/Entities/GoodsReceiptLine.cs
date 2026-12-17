namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class GoodsReceiptLine
{
    public Guid Id { get; set; }
    public Guid GoodsReceiptId { get; set; }
    public Guid PurchaseLineId { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public required string QuantityText { get; set; }
    public string? BonusQuantityText { get; set; }
    public decimal? CostSourceAmount { get; set; }
    public string CostStatus { get; set; } = "Unknown";
    public decimal? CostAmount { get; set; }
    public Guid? InventoryMovementId { get; set; }
    public string? PostingError { get; set; }
    public GoodsReceipt GoodsReceipt { get; set; } = null!;
    public PurchaseLine PurchaseLine { get; set; } = null!;
}
