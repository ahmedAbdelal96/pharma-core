using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed class CreateProductSalePriceRequest
{
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(40)] public string PriceText { get; set; } = string.Empty;
    [StringLength(3)] public string Currency { get; set; } = "EGP";
    public DateTimeOffset? EffectiveFromUtc { get; set; }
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
    uint ConcurrencyToken);

public sealed record SellablePriceReferenceResponse(
    Guid PriceId,
    Guid ProductId,
    Guid UnitDefinitionId,
    string UnitNameAr,
    string PriceText,
    string Currency,
    Guid PackagingDefinitionId,
    int PackagingVersionNumber);
