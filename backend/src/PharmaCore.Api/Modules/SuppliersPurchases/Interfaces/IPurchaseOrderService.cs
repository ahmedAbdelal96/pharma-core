using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

public interface IPurchaseOrderService
{
    Task<PurchaseOrderSuggestionsResponse> SuggestionsAsync(Guid? storeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PurchaseOrderResponse>> CreateAsync(CreatePurchaseOrdersRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<PurchaseOrderResponse>> QueryAsync(string? status, Guid? supplierId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PurchaseOrderResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
    Task<PurchaseOrderResponse> UpdateAsync(Guid orderId, UpdatePurchaseOrderRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseOrderResponse> SendAsync(Guid orderId, CancellationToken cancellationToken = default);
    Task<PurchaseOrderResponse> CancelAsync(Guid orderId, PurchaseOrderReasonRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseOrderResponse> CloseShortAsync(Guid orderId, PurchaseOrderReasonRequest request, CancellationToken cancellationToken = default);
    Task<ReceivePurchaseOrderResponse> ReceiveAsync(Guid orderId, ReceivePurchaseOrderRequest request, CancellationToken cancellationToken = default);
}
