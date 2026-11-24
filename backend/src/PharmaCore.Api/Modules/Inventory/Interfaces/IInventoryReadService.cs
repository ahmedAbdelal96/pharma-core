using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface IInventoryReadService
{
    Task<PagedResult<InventoryStockItemResponse>> QueryStockAsync(QueryInventoryStockRequest request, CancellationToken cancellationToken = default);

    Task<InventoryStockDetailResponse> GetStockAsync(Guid productId, Guid? storeLocationId = null, CancellationToken cancellationToken = default);

    Task<StockIdentityResponse> ResolveSaleStockIdentityAsync(Guid productId, Guid storeLocationId, Guid unitDefinitionId, CancellationToken cancellationToken = default);
}
