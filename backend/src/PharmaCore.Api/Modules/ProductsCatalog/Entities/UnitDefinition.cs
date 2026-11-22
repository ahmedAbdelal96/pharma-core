namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class UnitDefinition
{
    public Guid Id { get; set; }

    public required string NameAr { get; set; }

    public string? NameEn { get; set; }

    public string? Code { get; set; }

    public UnitDefinitionLifecycle Lifecycle { get; set; } = UnitDefinitionLifecycle.Active;

    public string Provenance { get; set; } = "MODERN";

    public string? LegacySourceSystem { get; set; }

    public string? LegacySourceTable { get; set; }

    public string? LegacySourceId { get; set; }

    public string? LegacyDeletedRaw { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<ProductPackagingLevel> PackagingLevels { get; set; } = [];
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum UnitDefinitionLifecycle
{
    Active,
    Inactive
}
