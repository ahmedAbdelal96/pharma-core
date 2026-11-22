using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class InventoryReadService(IProductsCatalogReader productsReader, IProductPackagingReader packagingReader) : IInventoryReadService
{
    public async Task<PagedResult<InventoryStockItemResponse>> QueryStockAsync(QueryInventoryStockRequest request, CancellationToken cancellationToken = default)
    {
        var products = await productsReader.SearchAsync(new QueryProductsRequest
        {
            Page = request.Page,
            PageSize = request.PageSize,
            Search = request.Search,
            Lifecycle = request.Lifecycle
        }, cancellationToken);
        return new PagedResult<InventoryStockItemResponse>(products.Items.Select(Map).ToList(), products.Page, products.PageSize, products.TotalCount);
    }

    public async Task<InventoryStockDetailResponse> GetStockAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await productsReader.GetAsync(productId, cancellationToken);
        var packaging = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        return new InventoryStockDetailResponse(Map(product), "NOT_ESTABLISHED", "لا يوجد تاريخ حركة معتمد قبل اعتماد مصدر الرصيد وسياسة الوحدات.", packaging);
    }

    private static InventoryStockItemResponse Map(ProductCatalogReferenceResponse product)
    {
        var reasons = new List<string> { "INVENTORY_BASELINE_NOT_APPROVED", "STORE_SCOPE_NOT_ESTABLISHED" };
        if (product.UnitEvidenceStatus != UnitEvidenceStatus.Approved) reasons.Add("UNIT_EVIDENCE_UNRESOLVED");
        return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "NOT_ESTABLISHED", null, null, "NOT_ESTABLISHED", "NO_APPROVED_OPENING_BALANCE", reasons);
    }
}
