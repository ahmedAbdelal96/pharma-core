using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

public interface IProductsCatalogReader
{
    Task<PagedResult<ProductCatalogReferenceResponse>> SearchAsync(QueryProductsRequest request, CancellationToken cancellationToken = default);

    Task<ProductCatalogReferenceResponse> GetAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductIdentifierResolutionResponse> ResolveIdentifierAsync(string value, string? kind = null, CancellationToken cancellationToken = default);

    Task<SellablePriceReferenceResponse> GetApprovedPriceAsync(Guid productId, Guid unitDefinitionId, Guid? priceId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductSalePriceResponse>> GetPricesAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, IReadOnlyList<ProductSalePriceResponse>>> GetPricesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SellablePriceReferenceResponse>> GetApprovedPricesAsync(IReadOnlyCollection<ProductSalePriceLookup> lookups, CancellationToken cancellationToken = default);
}

public sealed record ProductSalePriceLookup(Guid ProductId, Guid UnitDefinitionId, Guid? PriceId);
