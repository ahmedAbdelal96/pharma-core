using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

public interface IProductsCatalogReader
{
    Task<PagedResult<ProductCatalogReferenceResponse>> SearchAsync(QueryProductsRequest request, CancellationToken cancellationToken = default);

    Task<ProductCatalogReferenceResponse> GetAsync(Guid productId, CancellationToken cancellationToken = default);
}
