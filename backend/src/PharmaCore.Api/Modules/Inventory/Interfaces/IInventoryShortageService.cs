using PharmaCore.Api.Modules.Inventory.DTOs;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface IInventoryShortageService
{
    Task<MinimumStockResponse> SetMinimumStockAsync(SetMinimumStockRequest request, CancellationToken cancellationToken = default);
    Task<MinimumStockResponse?> GetMinimumStockAsync(Guid productId, Guid storeId, CancellationToken cancellationToken = default);
    Task<InventoryShortagesPage> QueryShortagesAsync(QueryInventoryShortagesRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryShortageItem>> QueryShortageSuggestionsAsync(Guid? storeId = null, CancellationToken cancellationToken = default);
    Task<InventoryShortageMutationResponse> CreateShortageAsync(CreateInventoryShortageRequest request, CancellationToken cancellationToken = default);
    Task<InventoryShortageMutationResponse> CreatePosShortageAsync(CreateInventoryShortageRequest request, CancellationToken cancellationToken = default);
    Task<InventoryShortageItem> ResolveShortageAsync(Guid shortageId, string reason, CancellationToken cancellationToken = default);
    Task LinkPurchaseDraftAsync(IReadOnlyList<InventoryShortagePurchaseLinkRequest> links, CancellationToken cancellationToken = default);
}
