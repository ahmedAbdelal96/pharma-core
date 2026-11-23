using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed class QueryInventoryStockRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public ProductLifecycle? Lifecycle { get; set; }
    public Guid? StoreLocationId { get; set; }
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
    string? Quantity,
    string? QuantityUnit,
    string StoreScopeStatus,
    string EvidenceSource,
    IReadOnlyList<string> UnresolvedReasons,
    Guid? StoreLocationId = null,
    string? StoreNameAr = null,
    Guid? StockIdentityId = null,
    DateOnly? ExpiryDate = null,
    BatchIdentityStatus BatchIdentityStatus = BatchIdentityStatus.NotSupplied,
    Guid? UnitDefinitionId = null,
    DateTimeOffset? AsOfUtc = null,
    string? QuantityDecimal = null,
    string? QuantityDisplay = null,
    string? ExactQuantityNumerator = null,
    string? ExactQuantityDenominator = null);

public sealed record InventoryStockDetailResponse(
    InventoryStockItemResponse Item,
    string HistoryStatus,
    string HistoryMessage,
    ProductPackagingSnapshotResponse? ApprovedPackaging,
    IReadOnlyList<StockIdentityResponse>? Positions = null,
    IReadOnlyList<InventoryDecisionGateResponse>? DecisionGates = null);
