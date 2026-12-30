namespace PharmaCore.Api.Modules.ProductsCatalog.Entities;

public sealed class CatalogProduct
{
    public Guid Id { get; set; }

    public string? LegacySourceSystem { get; set; }

    public string? LegacySourceTable { get; set; }

    public string? LegacySourceId { get; set; }

    public required string NameAr { get; set; }

    public string? NameEn { get; set; }

    public string? ScientificNameCandidate { get; set; }
    /// <summary>Documented dosage form code used only for POS alternative matching; never inferred from legacy dose/description.</summary>
    public string? DosageFormCode { get; set; }
    public AlternativeDataStatus AlternativeDataStatus { get; set; } = AlternativeDataStatus.Undocumented;
    public Guid? AlternativeDataVerifiedByUserId { get; set; }
    public DateTimeOffset? AlternativeDataVerifiedAtUtc { get; set; }

    public string? Notes { get; set; }

    public ProductLifecycle Lifecycle { get; set; } = ProductLifecycle.Active;

    // Operational expiry switch. Legacy raw evidence below remains untouched.
    public bool IsExpiryTracked { get; set; } = true;

    // Legacy values are evidence only. They are intentionally not mapped to Lifecycle.
    public string? LegacyActiveRaw { get; set; }

    public string? LegacyDeletedRaw { get; set; }

    public string? LegacyProductDrugRaw { get; set; }

    public string? LegacyProductHasExpireRaw { get; set; }

    public string? LegacyAmountZeroRaw { get; set; }

    public string? LegacyProductMinusRaw { get; set; }

    public string? LegacyProductMadeRaw { get; set; }

    public string? LegacyPrintBarcodeFlagRaw { get; set; }

    public string LegacyOperationalStatus { get; set; } = "UNASSESSED";

    public string? LegacyOperationalReviewReason { get; set; }

    // Unit-like legacy values are preserved without enabling a conversion.
    public string? LegacyUnit1Raw { get; set; }

    public string? LegacyUnit2Raw { get; set; }

    public string? LegacyUnit3Raw { get; set; }

    public string? LegacyUnit1Part2Raw { get; set; }

    public string? LegacyUnit1Part3Raw { get; set; }

    public string? LegacySaleUnitRaw { get; set; }

    public string? LegacyUnit1SaleRaw { get; set; }

    public string? LegacyUnit1NameCandidate { get; set; }

    public string? LegacyUnit2NameCandidate { get; set; }

    public string? LegacyUnit3NameCandidate { get; set; }

    public string? LegacyCompanyNameArCandidate { get; set; }

    public string? LegacyCompanyNameEnCandidate { get; set; }

    public string? LegacyGroupNameArCandidate { get; set; }

    public string? LegacyGroupNameEnCandidate { get; set; }

    public string? LegacyDescriptionNameArCandidate { get; set; }

    public string? LegacyDescriptionNameEnCandidate { get; set; }

    public string? LegacySellPriceCandidate { get; set; }

    public string? LegacyBuyPriceCandidate { get; set; }

    public string? LegacyTaxPriceCandidate { get; set; }

    public string? LegacyUnit2SellPriceCandidate { get; set; }

    public string? LegacyUnit3SellPriceCandidate { get; set; }

    public UnitEvidenceStatus UnitEvidenceStatus { get; set; } = UnitEvidenceStatus.Unresolved;

    public long? LegacyCompanyId { get; set; }

    public long? LegacyGroupId { get; set; }

    public long? LegacyDescriptionId { get; set; }

    public long? LegacyDoseId { get; set; }

    public long? LegacySiteId { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<ProductIdentifier> Identifiers { get; set; } = [];

    public ICollection<ProductPackagingDefinition> PackagingDefinitions { get; set; } = [];
    public ICollection<ProductActiveIngredient> ActiveIngredients { get; set; } = [];
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum ProductLifecycle
{
    Draft,
    Active,
    Retired
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum UnitEvidenceStatus
{
    Unresolved,
    Approved
}

public enum AlternativeDataStatus { Undocumented, Documented }
