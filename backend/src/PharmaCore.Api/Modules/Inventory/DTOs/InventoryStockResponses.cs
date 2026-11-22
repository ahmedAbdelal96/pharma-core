using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed class QueryInventoryStockRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public ProductLifecycle? Lifecycle { get; set; }
}

public sealed record InventoryStockItemResponse(
    Guid ProductId,
    string NameAr,
    string? NameEn,
    ProductLifecycle Lifecycle,
    string? PrimaryIdentifier,
    int IdentifierCount,
    bool HasAmbiguousIdentifier,
    UnitEvidenceStatus UnitEvidenceStatus,
    string UnitEvidenceMessage,
    string StockStatus,
    decimal? Quantity,
    string? QuantityUnit,
    string StoreScopeStatus,
    string EvidenceSource,
    IReadOnlyList<string> UnresolvedReasons);

public sealed record InventoryStockDetailResponse(
    InventoryStockItemResponse Item,
    string HistoryStatus,
    string HistoryMessage,
    ProductPackagingSnapshotResponse? ApprovedPackaging);
