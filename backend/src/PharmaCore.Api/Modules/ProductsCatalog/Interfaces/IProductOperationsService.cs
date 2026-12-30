using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

public interface IProductOperationsService
{
    Task<BulkPricePreviewResponse> PreviewBulkPricesAsync(BulkPricePreviewRequest request, CancellationToken cancellationToken = default);
    Task<BulkPriceApplyResponse> ApplyBulkPricesAsync(BulkPriceApplyRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<ProductLabelQueueItemResponse>> QueryLabelQueueAsync(string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ProductLabelQueueItemResponse> EnqueueLabelAsync(EnqueueLabelRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductLabelQueueItemResponse>> EnqueueLabelsAsync(IReadOnlyList<EnqueueLabelRequest> requests, CancellationToken cancellationToken = default);
    Task<int> MarkLabelsPrintedAsync(LabelQueueActionRequest request, CancellationToken cancellationToken = default);
    Task<int> CancelLabelsAsync(LabelQueueActionRequest request, CancellationToken cancellationToken = default);
    Task<ProductAlternativeDataResponse> GetAlternativeDataAsync(Guid productId, CancellationToken cancellationToken = default);
    Task<ProductAlternativeDataResponse> UpdateAlternativeDataAsync(Guid productId, UpdateAlternativeDataRequest request, CancellationToken cancellationToken = default);
}
