using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

public sealed class QuerySuppliersRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public SupplierLifecycle? Lifecycle { get; set; }
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class QuerySupplierAssociationsRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public bool? IsActive { get; set; }
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public class CreateSupplierRequest
{
    [Required, StringLength(50)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(200)] public string NameAr { get; set; } = string.Empty;
    [StringLength(200)] public string? NameEn { get; set; }
    [StringLength(80)] public string? Phone { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    /// <summary>Optional maximum payable to this supplier; null = open/unlimited.</summary>
    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? MaxPayableLimit { get; set; }
}

public sealed class UpdateSupplierRequest : CreateSupplierRequest
{
    public SupplierLifecycle Lifecycle { get; set; } = SupplierLifecycle.Active;
    public uint ConcurrencyToken { get; set; }
}

public sealed record BulkSupplierLifecycleRequest(IReadOnlyList<Guid> SupplierIds, SupplierLifecycle Lifecycle, string Reason);
public sealed record BulkSupplierLifecycleResponse(int ChangedCount, IReadOnlyList<Guid> SupplierIds, SupplierLifecycle Lifecycle);

public sealed class CreateSupplierAssociationRequest
{
    [Required] public Guid CatalogProductId { get; set; }
    [StringLength(120)] public string? SupplierProductCode { get; set; }
    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? LastBuyPrice { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    // LastPublicPrice/LastDiscountPercent are memory written only when a
    // purchase posts; they are intentionally not editable here.
}

public sealed class UpdateSupplierAssociationRequest
{
    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))]
    public decimal? LastBuyPrice { get; set; }
    [StringLength(120)] public string? SupplierProductCode { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public uint ConcurrencyToken { get; set; }
}
