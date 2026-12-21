using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed class SetMinimumStockRequest
{
    [Required] public Guid ProductId { get; set; }
    [Required] public Guid StoreId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string MinimumQuantityText { get; set; } = string.Empty;
    [StringLength(120)] public string? TargetQuantityText { get; set; }
}

public sealed class QueryInventoryShortagesRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? StoreId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
}

public sealed class CreateInventoryShortageRequest
{
    [Required] public Guid ProductId { get; set; }
    [Required] public Guid StoreId { get; set; }
    [Required] public Guid UnitDefinitionId { get; set; }
    [Required, StringLength(120)] public string RequestedQuantityText { get; set; } = string.Empty;
    public Guid? PreferredSupplierId { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    [Required, StringLength(200)] public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed record ResolveInventoryShortageRequest([Required, StringLength(1000)] string Reason);
public sealed record MinimumStockResponse(Guid Id, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr,
    Guid UnitDefinitionId, string UnitNameAr, string MinimumQuantityText, string? TargetQuantityText, DateTimeOffset UpdatedAtUtc);
public sealed record InventoryShortageItem(Guid Id, string Kind, Guid ProductId, string ProductNameAr, Guid StoreId,
    string StoreNameAr, Guid UnitDefinitionId, string UnitNameAr, string Status, string StockStatus,
    string? SellableQuantityText, string? MinimumQuantityText, string? TargetQuantityText, string? SuggestedQuantityText,
    string? RequestedQuantityText, string? RemainingQuantityText, Guid? PreferredSupplierId, string? PreferredSupplierName,
    string? Notes, string? Source, DateTimeOffset? CreatedAtUtc, Guid? PurchaseDocumentId = null);
public sealed record InventoryShortagesPage(IReadOnlyList<InventoryShortageItem> Items, int Page, int PageSize, int TotalCount,
    int AutomaticCount, int ManualCount, DateTimeOffset AsOfUtc);
public sealed record InventoryShortageMutationResponse(InventoryShortageItem Item, bool AlreadyPending);
public sealed record InventoryShortagePurchaseLinkRequest(Guid ShortageId, Guid PurchaseDocumentId, Guid PurchaseLineId, string QuantityText);
