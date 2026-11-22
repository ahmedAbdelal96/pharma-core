namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class ProductPackagingDefinition
{
    public Guid Id { get; set; }

    public Guid CatalogProductId { get; set; }

    public int VersionNumber { get; set; }

    public PackagingDefinitionStatus Status { get; set; } = PackagingDefinitionStatus.Draft;

    public PackagingValidationStatus ValidationStatus { get; set; } = PackagingValidationStatus.Unresolved;

    public string Provenance { get; set; } = "MODERN";

    public DateTimeOffset? EffectiveFromUtc { get; set; }

    public DateTimeOffset? EffectiveToUtc { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public string? ApprovalReason { get; set; }

    public CatalogProduct CatalogProduct { get; set; } = null!;

    public ICollection<ProductPackagingLevel> Levels { get; set; } = [];
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum PackagingDefinitionStatus
{
    Draft,
    Approved,
    Superseded,
    Rejected
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum PackagingValidationStatus
{
    Unresolved,
    Valid,
    Invalid,
    Exception
}
