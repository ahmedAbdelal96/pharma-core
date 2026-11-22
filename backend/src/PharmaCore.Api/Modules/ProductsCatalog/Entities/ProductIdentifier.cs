namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class ProductIdentifier
{
    public Guid Id { get; set; }

    public Guid CatalogProductId { get; set; }

    public required string Kind { get; set; }

    public required string RawValue { get; set; }

    public required string NormalizedValue { get; set; }

    public string? SourceField { get; set; }

    public string Provenance { get; set; } = "MODERN";

    public string ReviewState { get; set; } = "APPROVED";

    public string? LegacySourceSystem { get; set; }

    public string? LegacySourceTable { get; set; }

    public string? LegacySourceId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public CatalogProduct CatalogProduct { get; set; } = null!;
}
