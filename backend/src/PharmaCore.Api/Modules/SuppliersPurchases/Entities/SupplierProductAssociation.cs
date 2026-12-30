namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class SupplierProductAssociation
{
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public Guid CatalogProductId { get; set; }
    public string? SupplierProductCode { get; set; }
    public decimal? LastBuyPrice { get; set; }
    public decimal? LastPublicPrice { get; set; }
    public decimal? LastDiscountPercent { get; set; }
    public DateTimeOffset? LastTermsAtUtc { get; set; }
    public Guid? LastPurchaseLineId { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public string Provenance { get; set; } = "MODERN";
    public string? LegacySourceSystem { get; set; }
    public string? LegacySourceTable { get; set; }
    public string? LegacySourceId { get; set; }
    public string? LegacySourceFingerprint { get; set; }
    public string? LegacyBuyPriceRaw { get; set; }
    public string? LegacyTaxPriceRaw { get; set; }
    public string? LegacySellPriceRaw { get; set; }
    public string? LegacyDiscount1Raw { get; set; }
    public string? LegacyDiscount2Raw { get; set; }
    public string? LegacyDiscount3Raw { get; set; }
    public string? LegacyReviewReason { get; set; }
    public string? LegacyImportedProfileJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Supplier Supplier { get; set; } = null!;
}
