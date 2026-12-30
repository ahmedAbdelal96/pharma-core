namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class ProductActiveIngredient
{
    public Guid Id { get; set; }
    public Guid CatalogProductId { get; set; }
    public required string IngredientName { get; set; }
    public required string IngredientNormalized { get; set; }
    public decimal? StrengthValue { get; set; }
    public string? StrengthUnitCode { get; set; }
    public required string StrengthText { get; set; }
    /// <summary>Canonical exact key, e.g. ingredient|500|mg. Unknown units remain exact and never match a different unit.</summary>
    public required string MatchKey { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public CatalogProduct CatalogProduct { get; set; } = null!;
}

public enum ProductLabelQueueStatus { Pending, Printed, Cancelled }

public sealed class ProductLabelPrintQueueItem
{
    public Guid Id { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public Guid? ProductSalePriceId { get; set; }
    public required string PriceTextSnapshot { get; set; }
    public string? BarcodeValueSnapshot { get; set; }
    public string? BarcodeKind { get; set; }
    /// <summary>Item code/ID snapshot (legacy ProductCode/InternalCode or source ID). Never the barcode value.</summary>
    public string? ItemCodeSnapshot { get; set; }
    /// <summary>Supplier code snapshot when the pack source supplier is known; null otherwise, never invented.</summary>
    public string? SupplierCodeSnapshot { get; set; }
    public Guid? SupplierIdSnapshot { get; set; }
    public DateOnly? ExpiryDateSnapshot { get; set; }
    public string? BatchReferenceSnapshot { get; set; }
    public int Quantity { get; set; } = 1;
    public ProductLabelQueueStatus Status { get; set; } = ProductLabelQueueStatus.Pending;
    /// <summary>BulkPrice | Purchase | SinglePrice | Manual</summary>
    public required string Source { get; set; }
    public string? SourceReferenceId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? PrintedByUserId { get; set; }
    public DateTimeOffset? PrintedAtUtc { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
}

public sealed class ProductPriceBulkBatch
{
    public Guid Id { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string RequestFingerprint { get; set; }
    public required string Reason { get; set; }
    public int ChangedCount { get; set; }
    public int UnchangedCount { get; set; }
    public required string ResultJson { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
