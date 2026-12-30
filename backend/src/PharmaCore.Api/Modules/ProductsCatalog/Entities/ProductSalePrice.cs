namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class ProductSalePrice
{
    public Guid Id { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public decimal Price { get; set; }
    public SalePriceKind PriceKind { get; set; } = SalePriceKind.ManualFixed;
    public Guid? BaseUnitDefinitionId { get; set; }
    public string Currency { get; set; } = "EGP";
    public SalePriceStatus Status { get; set; } = SalePriceStatus.Active;
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public CatalogProduct CatalogProduct { get; set; } = null!;
    public UnitDefinition UnitDefinition { get; set; } = null!;
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SalePriceStatus
{
    Active,
    Retired
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SalePriceKind
{
    Base,
    Derived,
    ManualFixed
}
