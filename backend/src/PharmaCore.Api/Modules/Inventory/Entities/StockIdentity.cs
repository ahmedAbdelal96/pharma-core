namespace PharmaCore.Api.Modules.Inventory.Entities;

public sealed class StockIdentity
{
    public Guid Id { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid StoreLocationId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public BatchIdentityStatus BatchIdentityStatus { get; set; } = BatchIdentityStatus.NotSupplied;
    public string? BatchReference { get; set; }
    public long? LegacyCounterId { get; set; }
    public string StockIdentityKey { get; set; } = string.Empty;
    public string? SourceIdentityKey { get; set; }
    public string Provenance { get; set; } = "MODERN";
    public string? LegacySourceSystem { get; set; }
    public string? LegacySourceTable { get; set; }
    public string? LegacySourceId { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public StoreLocation StoreLocation { get; set; } = null!;
    public StockBalance? Balance { get; set; }
    public ICollection<StockMovement> Movements { get; set; } = [];
    public ICollection<OpeningStockBaseline> OpeningBaselines { get; set; } = [];
    public ICollection<StockCountLine> CountLines { get; set; } = [];
}
