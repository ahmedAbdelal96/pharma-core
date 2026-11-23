namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class PurchaseReturnLine
{
    public Guid Id { get; set; }
    public Guid PurchaseReturnDocumentId { get; set; }
    public Guid OriginalPurchaseLineId { get; set; }
    public Guid OriginalReceiptLineId { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public required string QuantityText { get; set; }
    public Guid? OriginalInventoryMovementId { get; set; }
    public Guid? InventoryMovementId { get; set; }
    public string? PostingError { get; set; }
    public PurchaseReturnDocument PurchaseReturnDocument { get; set; } = null!;
    public PurchaseLine OriginalPurchaseLine { get; set; } = null!;
}
