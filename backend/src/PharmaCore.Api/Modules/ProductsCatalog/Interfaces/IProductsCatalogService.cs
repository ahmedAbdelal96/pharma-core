using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

public interface IProductsCatalogService
{
    Task<PagedResult<ProductListResponse>> QueryAsync(QueryProductsRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> GetAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken = default);

    Task<QuickCreateProductResponse> QuickCreateAsync(QuickCreateProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateAsync(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> RetireAsync(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> RestoreAsync(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken = default);
    Task<ProductResponse> ActivateAsync(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken = default);

    Task<ProductIdentifierResolutionResponse> ResolveIdentifierAsync(string? value, string? kind, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DuplicateProductCandidateResponse>> FindDuplicateCandidatesAsync(string? nameAr, string? nameEn, Guid? excludeId, CancellationToken cancellationToken = default);

    Task<ProductHistoryResponse> GetHistoryAsync(Guid productId, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductSalePriceResponse>> GetPricesAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductSalePriceResponse> CreatePriceAsync(Guid productId, CreateProductSalePriceRequest request, CancellationToken cancellationToken = default);
}
