using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class InventoryReadService(
    PharmaCoreDbContext dbContext,
    IProductsCatalogReader productsReader,
    IProductPackagingReader packagingReader) : IInventoryReadService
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

        if (request.StoreLocationId.HasValue && !await dbContext.StoreLocations.AsNoTracking().AnyAsync(item => item.Id == request.StoreLocationId.Value, cancellationToken))
            throw new ApplicationNotFoundException("المخزن غير موجود.");

        var productIds = products.Items.Select(item => item.Id).ToArray();
        var positions = productIds.Length == 0
            ? []
            : await LoadPositionsAsync(productIds, request.StoreLocationId, cancellationToken);
        var items = products.Items.Select(product => MapProduct(product, positions.Where(position => position.CatalogProductId == product.Id).ToList(), request.StoreLocationId)).ToList();
        return new PagedResult<InventoryStockItemResponse>(items, products.Page, products.PageSize, products.TotalCount);
    }

    public async Task<InventoryStockDetailResponse> GetStockAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await productsReader.GetAsync(productId, cancellationToken);
        var packaging = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        var positions = await LoadPositionsAsync([productId], null, cancellationToken);
        var item = MapProduct(product, positions, null);
        var hasBalance = positions.Any(position => position.Balance is not null);
        var decisionGates = new[]
        {
            new InventoryDecisionGateResponse("INV-D03", "OPEN", "مصدر رصيد البداية والـcutover لم يُعتمد بعد."),
            new InventoryDecisionGateResponse("INV-D04", "OPEN", "سياسة الدقة والتحويل التشغيلي لم تُعتمد بعد."),
            new InventoryDecisionGateResponse("INV-D06", "OPEN", "سياسة إثبات الوحدة والـbatch/expiry لم تُغلق بعد.")
        };
        var positionTokens = await dbContext.StockIdentities.AsNoTracking().Where(position => positions.Select(item => item.Id).Contains(position.Id)).Select(position => new { position.Id, Token = EF.Property<uint>(position, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new InventoryStockDetailResponse(item, hasBalance ? "ESTABLISHED" : "NOT_ESTABLISHED", hasBalance ? "الرصيد المعروض من قراءة الرصيد المعتمد لكل هوية مخزون، بدون تجميع بين وحدات أو تشغيلات مختلفة." : "لا يوجد رصيد معتمد لكل هوية قبل اعتماد مصدر الرصيد وسياسة الوحدات.", packaging, positions.Select(position => MapPosition(position, positionTokens[position.Id])).ToList(), decisionGates);
    }

    private async Task<List<StockIdentity>> LoadPositionsAsync(Guid[] productIds, Guid? storeLocationId, CancellationToken cancellationToken)
    {
        var query = dbContext.StockIdentities.AsNoTracking().Include(item => item.StoreLocation).Include(item => item.Balance).Where(item => productIds.Contains(item.CatalogProductId));
        if (storeLocationId.HasValue) query = query.Where(item => item.StoreLocationId == storeLocationId.Value);
        return await query.OrderBy(item => item.CatalogProductId).ThenBy(item => item.StoreLocationId).ThenBy(item => item.Id).ToListAsync(cancellationToken);
    }

    private static InventoryStockItemResponse MapProduct(ProductCatalogReferenceResponse product, IReadOnlyList<StockIdentity> positions, Guid? requestedStoreId)
    {
        var reasons = new List<string>();
        var storeScopeStatus = requestedStoreId.HasValue ? "FILTERED_STORE" : "ALL_STORES";
        if (positions.Count == 0)
        {
            reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
            reasons.Add(requestedStoreId.HasValue ? "NO_POSITION_IN_SELECTED_STORE" : "STORE_SCOPE_NOT_ESTABLISHED");
            if (product.UnitEvidenceStatus != UnitEvidenceStatus.Approved) reasons.Add("UNIT_EVIDENCE_UNRESOLVED");
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "NOT_ESTABLISHED", null, null, storeScopeStatus, "NO_APPROVED_OPENING_BALANCE", reasons);
        }

        var distinctUnits = positions.Select(item => item.UnitDefinitionId).Distinct().Count();
        if (positions.Count > 1 && distinctUnits > 1)
        {
            reasons.Add("MULTIPLE_STOCK_POSITIONS_REQUIRE_EXPLICIT_UNIT_OR_BATCH_SCOPE");
            reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "UNRESOLVED_UNIT", null, null, storeScopeStatus, "MULTIPLE_POSITIONS", reasons);
        }

        if (positions.Count > 1)
        {
            reasons.Add("MULTIPLE_STOCK_POSITIONS_REQUIRE_EXPLICIT_BATCH_OR_EXPIRY_SCOPE");
            reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "NOT_ESTABLISHED", null, null, storeScopeStatus, "MULTIPLE_POSITIONS", reasons);
        }

        var position = positions[0];
        var status = position.Provenance == "LEGACY_EVIDENCE" ? InventoryStockStatus.UnresolvedUnit : position.Balance?.Status ?? (position.StoreLocation.Lifecycle == StoreLocationLifecycle.Active ? InventoryStockStatus.NotEstablished : InventoryStockStatus.UnresolvedStore);
        if (position.Balance is null) reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
        if (position.Provenance == "LEGACY_EVIDENCE") reasons.Add("LEGACY_UNIT_MAPPING_REQUIRES_RECONCILIATION");
        return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, status.ToString().ToUpperInvariant(), position.Balance is null ? null : FormatQuantity(position.Balance.ExactQuantityNumerator, position.Balance.ExactQuantityDenominator, position.Balance.Quantity), position.Balance is null ? null : position.UnitDefinitionId.ToString(), requestedStoreId.HasValue ? "FILTERED_STORE" : "SINGLE_POSITION", position.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", reasons, position.StoreLocationId, position.StoreLocation.NameAr, position.Id, position.ExpiryDate, position.BatchIdentityStatus, position.UnitDefinitionId, position.Balance?.AsOfUtc);
    }

    private static StockIdentityResponse MapPosition(StockIdentity item, uint concurrencyToken)
    {
        var status = item.Provenance == "LEGACY_EVIDENCE" ? InventoryStockStatus.UnresolvedUnit : item.Balance?.Status ?? (item.StoreLocation.Lifecycle == StoreLocationLifecycle.Active ? InventoryStockStatus.NotEstablished : InventoryStockStatus.UnresolvedStore);
        return new StockIdentityResponse(item.Id, item.CatalogProductId, item.StoreLocationId, item.UnitDefinitionId, item.ExpiryDate, item.BatchIdentityStatus, item.BatchReference, item.LegacyCounterId, item.Provenance, item.SourceIdentityKey, item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId, status, item.Balance is null ? null : FormatQuantity(item.Balance.ExactQuantityNumerator, item.Balance.ExactQuantityDenominator, item.Balance.Quantity), item.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", item.Balance?.AsOfUtc, concurrencyToken, item.Balance?.ExactQuantityNumerator, item.Balance?.ExactQuantityDenominator);
    }

    private static string FormatDecimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);
    private static string? FormatQuantity(string? numerator, string? denominator, decimal? operational)
        => operational.HasValue ? FormatDecimal(operational.Value) : (numerator is not null && denominator is not null ? null : null);
}
