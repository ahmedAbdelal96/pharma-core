using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;

namespace PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

public interface IProductPackagingService
{
    Task<PagedResult<UnitDefinitionResponse>> QueryUnitsAsync(QueryUnitDefinitionsRequest request, CancellationToken cancellationToken = default);

    Task<UnitDefinitionResponse> CreateUnitAsync(CreateUnitDefinitionRequest request, CancellationToken cancellationToken = default);

    Task<UnitDefinitionResponse> UpdateUnitAsync(Guid unitId, UpdateUnitDefinitionRequest request, CancellationToken cancellationToken = default);

    Task<UnitDefinitionResponse> DeactivateUnitAsync(Guid unitId, uint concurrencyToken, CancellationToken cancellationToken = default);

    Task<PagedResult<ProductPackagingHistoryItemResponse>> QueryHistoryAsync(Guid productId, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<ProductPackagingDefinitionResponse> GetAsync(Guid productId, Guid? definitionId = null, CancellationToken cancellationToken = default);

    Task<ProductPackagingDefinitionResponse> CreateDraftAsync(Guid productId, CreatePackagingDefinitionRequest request, CancellationToken cancellationToken = default);

    Task<ProductPackagingDefinitionResponse> ApproveAsync(Guid productId, Guid definitionId, ApprovePackagingDefinitionRequest request, CancellationToken cancellationToken = default);

    Task<LegacyCatalogReadinessResult> OperationalizeLegacyProductsAsync(
        IReadOnlyList<LegacyCatalogUnitCandidate> units,
        IReadOnlyList<LegacyCatalogProductCandidate> products,
        CancellationToken cancellationToken = default);

    Task<PackagingConversionResponse> PreviewAsync(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken = default);
}

public interface IProductPackagingReader
{
    Task<ProductPackagingSnapshotResponse?> GetApprovedSnapshotAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, ProductPackagingSnapshotResponse?>> GetApprovedSnapshotsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    Task<PackagingConversionResponse> ConvertAsync(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken = default);
}
