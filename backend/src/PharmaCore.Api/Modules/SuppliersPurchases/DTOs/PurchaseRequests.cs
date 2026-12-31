using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

public sealed class QueryPurchasesRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? SupplierId { get; set; }
    public string? Status { get; set; }
    /// <summary>Supplier invoice-date range (owner-dashboard purchases drilldown basis).</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public class CreatePurchaseRequest
{
    [Required] public Guid SupplierId { get; set; }
    [Required] public Guid StoreLocationId { get; set; }
    [Required, StringLength(120)] public string InvoiceNumber { get; set; } = string.Empty;
    [Required] public DateOnly InvoiceDate { get; set; }
    [StringLength(120)] public string? SupplierInvoiceNumber { get; set; }
    /// <summary>Credit (default, آجل) | Cash (كاش) | Partial (جزئي).</summary>
    [StringLength(20)] public string? PaymentMode { get; set; }
    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))] public decimal PaidAmount { get; set; }
    /// <summary>Document-level supplier discount allocated by line net value.</summary>
    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))] public decimal DiscountTotal { get; set; }
    /// <summary>Verified freight/other acquisition cost allocated by line net value.</summary>
    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))] public decimal ChargesTotal { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    [StringLength(1000)] public string? Notes { get; set; }
    [MinLength(1), MaxLength(1000)] public List<CreatePurchaseLineRequest> Lines { get; set; } = [];
}

public sealed class UpdatePurchaseRequest : CreatePurchaseRequest
{
    public uint ConcurrencyToken { get; set; }
}

public sealed class CancelPurchaseRequest
{
    [Required, StringLength(1000)] public string Reason { get; set; } = string.Empty;
    public uint ConcurrencyToken { get; set; }
}

public sealed class CreatePurchaseLineRequest
{
    [Required] public Guid CatalogProductId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    public Guid? PackagingDefinitionId { get; set; }
    public int? PackagingVersionNumber { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    [StringLength(120)] public string? BonusQuantityText { get; set; }
    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    [JsonConverter(typeof(ExactDecimalJsonConverter))] public decimal UnitCost { get; set; }
    /// <summary>Public price of the selected unit; with DiscountPercent the server computes net cost.</summary>
    [Range(typeof(decimal), "0", "9999999999999999")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))] public decimal? PublicPrice { get; set; }
    [Range(typeof(decimal), "0", "100")]
    [JsonConverter(typeof(NullableExactDecimalJsonConverter))] public decimal? DiscountPercent { get; set; }
    [StringLength(500)] public string? PackagingSnapshotJson { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(120)] public string? BatchReference { get; set; }
    public long? LegacyCounterId { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
}

public sealed class CreateReceiptRequest
{
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    [MinLength(1), MaxLength(1000)] public List<CreateReceiptLineRequest> Lines { get; set; } = [];
    public Guid? CashDrawerAccountId { get; set; }
    [StringLength(120)] public string? PaymentAmountText { get; set; }
}

public sealed class CreateReceiptLineRequest
{
    [Required] public Guid PurchaseLineId { get; set; }
    [Required] public Guid StockIdentityId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    [Required, StringLength(120)] public string? BonusQuantityText { get; set; }
}

public sealed class CreateReturnRequest
{
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Reason { get; set; } = string.Empty;
    [MinLength(1), MaxLength(1000)] public List<CreateReturnLineRequest> Lines { get; set; } = [];
}

public sealed class CreateReturnLineRequest
{
    [Required] public Guid OriginalPurchaseLineId { get; set; }
    [Required] public Guid OriginalReceiptLineId { get; set; }
    [Required] public Guid StockIdentityId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string QuantityText { get; set; } = string.Empty;
    public Guid? OriginalInventoryMovementId { get; set; }
}

public sealed class CreatePurchaseStockIdentityRequest
{
    [Required] public Guid PurchaseLineId { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(120)] public string? BatchReference { get; set; }
}
