namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class PurchaseLine
{
    public Guid Id { get; set; }
    public Guid PurchaseDocumentId { get; set; }
    public int LineNumber { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public Guid? PackagingDefinitionId { get; set; }
    public int? PackagingVersionNumber { get; set; }
    public string? PackagingSnapshotJson { get; set; }
    public required string QuantityText { get; set; }
    public string? BonusQuantityText { get; set; }
    public decimal? PublicPrice { get; set; }
    public decimal? DiscountPercent { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string? BatchReference { get; set; }
    public long? LegacyCounterId { get; set; }
    public string? LegacyQuantityRaw { get; set; }
    public string? LegacyUnitRaw { get; set; }
    public string? Notes { get; set; }
    public PurchaseDocument PurchaseDocument { get; set; } = null!;
    public ICollection<GoodsReceiptLine> ReceiptLines { get; set; } = [];
    public ICollection<PurchaseReturnLine> ReturnLines { get; set; } = [];
}
