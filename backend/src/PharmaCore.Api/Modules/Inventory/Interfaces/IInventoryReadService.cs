using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface IInventoryReadService
{
    Task<PagedResult<InventoryStockItemResponse>> QueryStockAsync(QueryInventoryStockRequest request, CancellationToken cancellationToken = default);

    Task<InventoryStockDetailResponse> GetStockAsync(Guid productId, Guid? storeLocationId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, InventoryStockDetailResponse>> GetStockForProductsAsync(IReadOnlyCollection<ProductCatalogReferenceResponse> products, Guid storeLocationId, CancellationToken cancellationToken = default);

    Task<SellableStockQuantityResponse> GetSellableQuantityAsync(Guid productId, Guid storeLocationId, Guid unitDefinitionId, CancellationToken cancellationToken = default);

    Task<StockIdentityResponse> ResolveSaleStockIdentityAsync(Guid productId, Guid storeLocationId, Guid unitDefinitionId, CancellationToken cancellationToken = default);
}

public sealed record SellableStockQuantityResponse(bool IsKnown, string? QuantityText, string Status);
