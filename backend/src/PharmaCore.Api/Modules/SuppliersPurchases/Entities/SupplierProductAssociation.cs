namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class SupplierProductAssociation
{
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public Guid CatalogProductId { get; set; }
    public string? SupplierProductCode { get; set; }
    public decimal? LastBuyPrice { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public string Provenance { get; set; } = "MODERN";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Supplier Supplier { get; set; } = null!;
}
