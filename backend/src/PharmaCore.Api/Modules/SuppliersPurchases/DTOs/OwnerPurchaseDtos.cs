using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

/// <summary>
/// Owner one-button purchase contract (2026-12-30): supplier first, then
/// lines. «حفظ» posts stock + supplier account in one operation;
/// «تعليق الفاتورة» stores the same shape with no stock/financial effect.
/// </summary>
public class SavePurchaseRequest
{
    /// <summary>Held purchase id to complete/edit; omit for a new invoice.</summary>
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "اختر المورد أولًا.")]
    public Guid SupplierId { get; set; }

    /// <summary>Omit to use the primary active store.</summary>
    public Guid? StoreLocationId { get; set; }

    /// <summary>System invoice number; generated when omitted.</summary>
    [StringLength(120)]
    public string? InvoiceNumber { get; set; }

    /// <summary>Supplier's own invoice number printed on the goods invoice.</summary>
    [StringLength(120)]
    public string? SupplierInvoiceNumber { get; set; }

    /// <summary>Omit for today's pharmacy business date.</summary>
    public DateOnly? InvoiceDate { get; set; }

    /// <summary>Credit (آجل, default) | Cash (كاش) | Partial (جزئي). Arabic values are accepted too.</summary>
    [StringLength(20)]
    public string? PaymentMode { get; set; }

    /// <summary>Cash: omit/0 means pay the full total. Partial: amount paid now. Credit: must be 0.</summary>
    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))]
    public decimal PaidAmount { get; set; }

    /// <summary>Drawer/account the payment came from; omit to use the store default cash drawer.</summary>
    public Guid? CashDrawerAccountId { get; set; }

    public Guid? PaymentAccountId { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))]
    public decimal DiscountTotal { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))]
    public decimal ChargesTotal { get; set; }

    [StringLength(500)]
    public string? IdempotencyKey { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public uint? ConcurrencyToken { get; set; }

    [MaxLength(1000)]
    public List<SavePurchaseLineRequest> Lines { get; set; } = [];
}

public sealed class SavePurchaseLineRequest
{
    /// <summary>Existing line id when editing a held/posted invoice.</summary>
    public Guid? Id { get; set; }

    [Required]
    public Guid CatalogProductId { get; set; }

    /// <summary>Omit for the full/largest purchasable unit.</summary>
    public Guid? UnitDefinitionId { get; set; }

    [StringLength(120)]
    public string? QuantityText { get; set; }

    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? Quantity { get; set; }

    [StringLength(120)]
    public string? BonusQuantityText { get; set; }

    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? BonusQuantity { get; set; }

    /// <summary>
    /// Public price of the selected unit. Omit to use supplier-item memory /
    /// catalog price (exact derived for smaller units).
    /// </summary>
    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? PublicPrice { get; set; }

    /// <summary>Exact public price text, decimal or fraction (e.g. "100/3"). Wins over PublicPrice.</summary>
    [StringLength(60)]
    public string? PublicPriceText { get; set; }

    /// <summary>Supplier discount percent for this supplier-item. Omit to use memory.</summary>
    [Range(typeof(decimal), "0", "100")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? DiscountPercent { get; set; }

    /// <summary>Legacy fallback only when neither public price nor discount is known.</summary>
    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? UnitCost { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    [StringLength(120)]
    public string? BatchReference { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

public sealed class UpdatePostedPurchaseRequest : SavePurchaseRequest
{
    [StringLength(1000)]
    public string? Reason { get; set; }
}

public sealed record SupplierProductLookupUnitResponse(
    Guid UnitDefinitionId,
    string NameAr,
    int LevelOrder,
    string UnitsPerReferenceUnit,
    bool Sellable,
    bool Purchasable,
    string? PriceKind,
    Guid? BaseUnitDefinitionId,
    string? PublicPriceText,
    string? ExactPriceNumerator,
    string? ExactPriceDenominator,
    string? Warning,
    string UnitNameAr = "",
    string? PublicPrice = null,
    SalePriceKind? SalePriceKind = null);

public sealed record SupplierProductLookupItemResponse(
    Guid ProductId,
    string NameAr,
    string? NameEn,
    bool IsExpiryTracked,
    string? Barcode,
    Guid? DefaultUnitDefinitionId,
    decimal? LastPublicPrice,
    string? LastDiscountPercent,
    decimal? LastBuyPrice,
    DateTimeOffset? LastTermsAtUtc,
    IReadOnlyList<SupplierProductLookupUnitResponse> Units,
    string? Warning,
    Guid CatalogProductId = default,
    string? PublicPrice = null,
    Guid? UnitDefinitionId = null,
    string? UnitNameAr = null,
    decimal? LastDiscountPercentValue = null);

public sealed record SupplierProductLookupResponse(
    Guid SupplierId,
    string SupplierNameAr,
    string? SupplierBalance,
    string? MaxPayableLimit,
    IReadOnlyList<SupplierProductLookupItemResponse> Items,
    decimal? SupplierBalanceValue = null,
    decimal? MaxPayableLimitValue = null);
