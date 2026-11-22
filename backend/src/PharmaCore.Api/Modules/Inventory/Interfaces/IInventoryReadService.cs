using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface IInventoryReadService
{
    Task<PagedResult<InventoryStockItemResponse>> QueryStockAsync(QueryInventoryStockRequest request, CancellationToken cancellationToken = default);

    Task<InventoryStockDetailResponse> GetStockAsync(Guid productId, CancellationToken cancellationToken = default);
}
