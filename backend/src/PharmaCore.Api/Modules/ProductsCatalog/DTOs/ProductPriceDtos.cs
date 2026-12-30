using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed class CreateProductSalePriceRequest
{
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(40)] public string PriceText { get; set; } = string.Empty;
    [StringLength(3)] public string Currency { get; set; } = "EGP";
    public DateTimeOffset? EffectiveFromUtc { get; set; }
    /// <summary>
    /// Base = full-unit public price (smaller derived prices refresh, manual
    /// fixed prices are preserved with a warning). Derived = computed from the
    /// base price. ManualFixed = fixed smaller-unit price kept as entered.
    /// Null infers: level 1 is Base; a smaller price equal to the derived
    /// value is Derived, otherwise ManualFixed.
    /// </summary>
    [JsonConverter(typeof(SalePriceKindAliasJsonConverter))]
    public SalePriceKind? PriceKind { get; set; }
    public Guid? BaseUnitDefinitionId { get; set; }
}

public sealed record ProductSalePriceResponse(
    Guid Id,
    Guid ProductId,
    Guid UnitDefinitionId,
    string UnitNameAr,
    string PriceText,
    string Currency,
    SalePriceStatus Status,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    Guid? CreatedByUserId,
    DateTimeOffset CreatedAtUtc,
    uint ConcurrencyToken,
    string PriceKind = "Manual",
    Guid? BaseUnitDefinitionId = null,
    string? ExactPriceNumerator = null,
    string? ExactPriceDenominator = null,
    string? DerivedPriceText = null,
    SalePriceKind SalePriceKind = SalePriceKind.ManualFixed,
    bool IsManualFixedDifferentFromDerived = false,
    string? Warning = null,
    IReadOnlyList<string>? Warnings = null);

public sealed record SellablePriceReferenceResponse(
    Guid PriceId,
    Guid ProductId,
    Guid UnitDefinitionId,
    string UnitNameAr,
    string PriceText,
    string Currency,
    Guid PackagingDefinitionId,
    int PackagingVersionNumber,
    string PriceKind = "Manual",
    Guid? BaseUnitDefinitionId = null,
    string? ExactPriceNumerator = null,
    string? ExactPriceDenominator = null,
    string? Warning = null,
    SalePriceKind SalePriceKind = SalePriceKind.ManualFixed);
