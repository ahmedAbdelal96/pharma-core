namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class ProductPackagingLevel
{
    public Guid Id { get; set; }

    public Guid ProductPackagingDefinitionId { get; set; }

    public Guid UnitDefinitionId { get; set; }

    public int LevelOrder { get; set; }

    // Number of units at this level contained in one reference (level 1) unit.
    // The legacy evidence supports this shape for unit1_2/unit1_3, but it is
    // never inferred automatically; a definition is explicitly authored.
    public decimal UnitsPerReferenceUnit { get; set; }

    public bool Sellable { get; set; }

    public bool Purchasable { get; set; }

    public string? SourceEvidenceStatus { get; set; }

    public ProductPackagingDefinition ProductPackagingDefinition { get; set; } = null!;

    public UnitDefinition UnitDefinition { get; set; } = null!;
}
