using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public interface IInventoryCoreService
{
    Task<PagedResult<StoreLocationResponse>> QueryStoresAsync(QueryStoreLocationsRequest request, CancellationToken cancellationToken = default);
    Task<StoreLocationResponse> CreateStoreDraftAsync(CreateStoreLocationDraftRequest request, CancellationToken cancellationToken = default);
    Task<StoreLocationResponse> ActivateStoreAsync(Guid storeId, uint concurrencyToken, CancellationToken cancellationToken = default);
    Task<StoreLocationResponse> SetPrimaryStoreAsync(Guid storeId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<PagedResult<StockIdentityResponse>> QueryStockIdentitiesAsync(QueryStockIdentitiesRequest request, CancellationToken cancellationToken = default);
    Task<StockIdentityResponse> CreateStockIdentityAsync(CreateStockIdentityRequest request, CancellationToken cancellationToken = default);
    Task<StockIdentityResponse> CreatePurchaseReceivingStockIdentityAsync(InventoryPurchaseStockIdentityRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockIdentityResponse>> GetPurchaseEligibleStockIdentitiesAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<PagedResult<OpeningBaselineResponse>> QueryOpeningBaselinesAsync(QueryOpeningBaselinesRequest request, CancellationToken cancellationToken = default);
    Task<InventoryCostReviewPage> QueryOpeningCostReviewAsync(QueryInventoryCostReviewRequest request, CancellationToken cancellationToken = default);
    Task<InventoryCostApprovalHistoryPage> QueryOpeningCostApprovalHistoryAsync(QueryInventoryCostReviewRequest request, CancellationToken cancellationToken = default);
    Task<InventoryCostReviewResult> ApproveOpeningCostAsync(Guid costLayerId, ApproveOpeningCostRequest request, CancellationToken cancellationToken = default);
    Task<BulkInventoryCostReviewResult> ApproveOpeningCostsAsync(BulkApproveOpeningCostRequest request, CancellationToken cancellationToken = default);
    Task<OpeningCostImportPreview> PreviewOpeningCostImportAsync(IReadOnlyList<OpeningCostImportInput> rows, CancellationToken cancellationToken = default);
    Task<HistoricalCostCorrectionResponse> CorrectHistoricalCostAsync(Guid saleCostMovementId, CorrectHistoricalCostRequest request, CancellationToken cancellationToken = default);
    Task<OpeningBaselineResponse> CreateOpeningBaselineAsync(CreateOpeningBaselineRequest request, CancellationToken cancellationToken = default);
    Task<OpeningBaselineResponse> ApproveOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<OpeningBaselineResponse> ActivateOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<PagedResult<StockMovementResponse>> QueryMovementsAsync(QueryStockMovementsRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostMovementAsync(PostStockMovementRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostPurchaseReceiptAsync(InventoryPurchaseReceiptPostingRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostPurchaseReturnAsync(InventoryPurchaseReturnPostingRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostSaleAsync(InventorySalePostingRequest request, CancellationToken cancellationToken = default);
    Task LockSaleStockIdentitiesAsync(IReadOnlyCollection<Guid> stockIdentityIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockMovementResponse>> PostSalesAsync(IReadOnlyCollection<InventorySalePostingRequest> requests, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostSalesReturnAsync(InventorySalesReturnPostingRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> ReverseMovementAsync(Guid movementId, ReverseStockMovementRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostTransferAsync(PostInventoryTransferRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<StockCountSessionResponse>> QueryCountSessionsAsync(QueryStockCountSessionsRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> GetCountSessionAsync(Guid sessionId, QueryStockCountLinesRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> CreateCountSessionAsync(CreateStockCountSessionRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> AddCountLineAsync(Guid sessionId, AddStockCountLineRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> ApproveCountSessionAsync(Guid sessionId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);
    Task<InventoryReconciliationResponse> GetReconciliationAsync(CancellationToken cancellationToken = default);
}

public sealed record InventoryPurchaseReceiptPostingRequest(
    Guid StockIdentityId,
    Guid UnitDefinitionId,
    string QuantityText,
    Guid PurchaseDocumentId,
    Guid PurchaseLineId,
    Guid ReceiptId,
    Guid ReceiptLineId,
    int PostingVersion,
    string IdempotencyKey,
    string Reason,
    string? BonusQuantityText = null,
    decimal? PurchaseUnitCost = null);

public sealed record InventoryPurchaseReturnPostingRequest(
    Guid StockIdentityId,
    Guid UnitDefinitionId,
    string QuantityText,
    Guid PurchaseReturnDocumentId,
    Guid ReturnLineId,
    Guid OriginalMovementId,
    Guid OriginalReceiptLineId,
    int PostingVersion,
    string IdempotencyKey,
    string Reason);

public sealed record InventorySalePostingRequest(
    Guid StockIdentityId,
    Guid CatalogProductId,
    Guid StoreLocationId,
    Guid UnitDefinitionId,
    string QuantityText,
    Guid PackagingDefinitionId,
    int PackagingVersionNumber,
    Guid SaleId,
    Guid SaleLineId,
    int PostingVersion,
    string IdempotencyKey,
    string Reason);

public sealed record InventorySalesReturnPostingRequest(
    Guid StockIdentityId,
    Guid UnitDefinitionId,
    string QuantityText,
    Guid ReturnId,
    Guid ReturnLineId,
    Guid OriginalMovementId,
    Guid OriginalSaleLineId,
    ReturnStockDisposition ReturnDisposition,
    int PostingVersion,
    string IdempotencyKey,
    string Reason,
    Guid? ExpectedCatalogProductId = null,
    Guid? ExpectedStoreLocationId = null,
    Guid? ExpectedPackagingDefinitionId = null,
    int? ExpectedPackagingVersionNumber = null);

public sealed record InventoryPurchaseStockIdentityRequest(
    Guid PurchaseDocumentId,
    Guid PurchaseLineId,
    DateOnly? ExpiryDate,
    string? BatchReference);
