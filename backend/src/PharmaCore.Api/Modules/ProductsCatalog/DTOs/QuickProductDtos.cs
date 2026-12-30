using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

/// <summary>
/// Quick-add from inside a purchase invoice (owner rule): name, optional
/// barcode, flexible units (1-3), full-unit public price and the expiry
/// checkbox, created in one transaction and returned ready to buy/sell.
/// </summary>
public sealed class QuickCreateProductRequest
{
    [Required(ErrorMessage = "اسم الصنف مطلوب.")]
    [StringLength(200, ErrorMessage = "اسم الصنف طويل أكثر من اللازم.")]
    public string NameAr { get; set; } = string.Empty;

    [StringLength(200)]
    public string? NameEn { get; set; }

    /// <summary>Optional barcode on the full unit. A duplicate is rejected with the existing product named.</summary>
    [StringLength(120)]
    public string? Barcode { get; set; }

    public bool IsExpiryTracked { get; set; } = true;

    /// <summary>Public (printed) price of the full/largest unit, EGP. Exact text or number.</summary>
    [Range(typeof(decimal), "0.0001", "9999999999999999")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))]
    public decimal PublicPrice { get; set; }

    [Required, MinLength(1, ErrorMessage = "أضف وحدة واحدة على الأقل."), MaxLength(3, ErrorMessage = "الصنف يدعم حتى 3 وحدات.")]
    public List<QuickProductUnitRequest> Units { get; set; } = [];
}

public sealed class QuickProductUnitRequest
{
    /// <summary>Existing unit id, or omit and send <see cref="NameAr"/> to reuse/create by name.</summary>
    public Guid? UnitDefinitionId { get; set; }

    [StringLength(120)]
    public string? NameAr { get; set; }

    /// <summary>
    /// How many of this unit fit in one full unit (box=1, strip=3, tablet=30).
    /// Alternatively send <see cref="CountInsidePreviousUnit"/> (strip inside
    /// box=3, tablet inside strip=10) and the server multiplies.
    /// </summary>
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? UnitsPerReferenceUnit { get; set; }

    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? CountInsidePreviousUnit { get; set; }

    /// <summary>Frontend contract: exact price text for this unit (Manual smaller / base).</summary>
    [StringLength(60)]
    public string? PriceText { get; set; }

    /// <summary>Frontend contract: Manual | Derived (Base/ManualFixed also accepted).</summary>
    [StringLength(20)]
    public string? PriceKind { get; set; }

    public Guid? BaseUnitDefinitionId { get; set; }

    public bool? Sellable { get; set; }

    public bool? Purchasable { get; set; }

    /// <summary>Optional fixed manual price for this smaller unit; kept unchanged when the base price changes.</summary>
    [Range(typeof(decimal), "0.0001", "9999999999999999")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? ManualPrice { get; set; }
}

public sealed record QuickProductUnitResponse(
    Guid UnitDefinitionId,
    string NameAr,
    int LevelOrder,
    string UnitsPerReferenceUnit,
    string PriceKind,
    Guid? BaseUnitDefinitionId,
    string PriceText,
    string ExactPriceNumerator,
    string ExactPriceDenominator,
    string? Warning,
    string UnitNameAr = "",
    SalePriceKind SalePriceKind = SalePriceKind.ManualFixed,
    bool Sellable = true,
    bool Purchasable = true);

public sealed record QuickCreateProductResponse(
    Guid Id,
    Guid ProductId,
    string NameAr,
    string? NameEn,
    string? Barcode,
    bool IsExpiryTracked,
    ProductLifecycle Lifecycle,
    Guid PackagingDefinitionId,
    int PackagingVersionNumber,
    Guid DefaultUnitDefinitionId,
    string PublicPrice,
    IReadOnlyList<QuickProductUnitResponse> Units,
    IReadOnlyList<string> Warnings,
    decimal PublicPriceValue = 0);
