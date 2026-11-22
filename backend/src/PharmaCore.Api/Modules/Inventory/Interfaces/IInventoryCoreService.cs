using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface IInventoryCoreService
{
    Task<PagedResult<StoreLocationResponse>> QueryStoresAsync(QueryStoreLocationsRequest request, CancellationToken cancellationToken = default);
    Task<StoreLocationResponse> CreateStoreDraftAsync(CreateStoreLocationDraftRequest request, CancellationToken cancellationToken = default);
    Task<StoreLocationResponse> ActivateStoreAsync(Guid storeId, uint concurrencyToken, CancellationToken cancellationToken = default);
    Task<PagedResult<StockIdentityResponse>> QueryStockIdentitiesAsync(QueryStockIdentitiesRequest request, CancellationToken cancellationToken = default);
    Task<StockIdentityResponse> CreateStockIdentityAsync(CreateStockIdentityRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<OpeningBaselineResponse>> QueryOpeningBaselinesAsync(QueryOpeningBaselinesRequest request, CancellationToken cancellationToken = default);
    Task<OpeningBaselineResponse> CreateOpeningBaselineAsync(CreateOpeningBaselineRequest request, CancellationToken cancellationToken = default);
    Task<OpeningBaselineResponse> ApproveOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<OpeningBaselineResponse> ActivateOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<PagedResult<StockMovementResponse>> QueryMovementsAsync(QueryStockMovementsRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostMovementAsync(PostStockMovementRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> ReverseMovementAsync(Guid movementId, ReverseStockMovementRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostTransferAsync(PostInventoryTransferRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<StockCountSessionResponse>> QueryCountSessionsAsync(QueryStockCountSessionsRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> GetCountSessionAsync(Guid sessionId, QueryStockCountLinesRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> CreateCountSessionAsync(CreateStockCountSessionRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> AddCountLineAsync(Guid sessionId, AddStockCountLineRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> ApproveCountSessionAsync(Guid sessionId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<InventoryReconciliationResponse> GetReconciliationAsync(CancellationToken cancellationToken = default);
}
