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
    /// <summary>
    /// Posts one purchase-receipt stock movement. With
    /// <paramref name="useExistingTransaction"/> the movement, balance and
    /// audit join the caller's transaction on the shared DbContext (the
    /// one-button purchase save), so a later failure rolls the stock back
    /// with everything else; otherwise Inventory owns its transaction.
    /// </summary>
    Task<StockMovementResponse> PostPurchaseReceiptAsync(InventoryPurchaseReceiptPostingRequest request, CancellationToken cancellationToken = default, bool useExistingTransaction = false);
    /// <summary>
    /// Posts one purchase-return stock movement. With
    /// <paramref name="useExistingTransaction"/> the movement, balance and
    /// audit join the caller's transaction on the shared DbContext (atomic
    /// purchase return / posted-purchase edit), so a later failure rolls
    /// the stock back with everything else; otherwise Inventory owns its
    /// transaction.
    /// </summary>
    Task<StockMovementResponse> PostPurchaseReturnAsync(InventoryPurchaseReturnPostingRequest request, CancellationToken cancellationToken = default, bool useExistingTransaction = false);
    Task<StockMovementResponse> PostSaleAsync(InventorySalePostingRequest request, CancellationToken cancellationToken = default);
    Task LockSaleStockIdentitiesAsync(IReadOnlyCollection<Guid> stockIdentityIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockMovementResponse>> PostSalesAsync(IReadOnlyCollection<InventorySalePostingRequest> requests, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostSalesReturnAsync(InventorySalesReturnPostingRequest request, CancellationToken cancellationToken = default);
    /// <summary>
    /// Customer return without the original sale invoice (item known to be
    /// from this pharmacy). Resolves or establishes the proven stock
    /// position from product/store/expiry/batch, posts Available stock with
    /// an explicit unknown-cost layer, and never invents an original sale.
    /// </summary>
    Task<StockMovementResponse> PostSalesReturnWithoutInvoiceAsync(InventorySalesReturnWithoutInvoicePostingRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// FEFO sale posting for one sale line: allocates the exact quantity
    /// across proven, non-expired stock positions of the product/store,
    /// earliest expiry first, splitting across batches and packaging units.
    /// Runs inside the caller's (Sales) transaction when one is active,
    /// otherwise in its own transaction. Insufficient sellable stock is a
    /// conflict and posts nothing. Sales persists one
    /// SaleLineStockAllocation per returned slice.
    /// </summary>
    Task<InventoryFefoSaleResult> PostFefoSaleAsync(InventoryFefoSalePostingRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// FEFO posting for a whole cart. Advisory locks per (store, product)
    /// and identity/balance row locks are acquired in deterministic order
    /// before any balance changes, so concurrent carts cannot oversell or
    /// deadlock. Results are returned in request order.
    /// </summary>
    Task<IReadOnlyList<InventoryFefoSaleResult>> PostFefoSalesAsync(IReadOnlyCollection<InventoryFefoSalePostingRequest> requests, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> ReverseMovementAsync(Guid movementId, ReverseStockMovementRequest request, CancellationToken cancellationToken = default);
    Task<StockMovementResponse> PostTransferAsync(PostInventoryTransferRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<StockCountSessionResponse>> QueryCountSessionsAsync(QueryStockCountSessionsRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> GetCountSessionAsync(Guid sessionId, QueryStockCountLinesRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> CreateCountSessionAsync(CreateStockCountSessionRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> AddCountLineAsync(Guid sessionId, AddStockCountLineRequest request, CancellationToken cancellationToken = default);
    Task<StockCountSessionResponse> ApproveCountSessionAsync(Guid sessionId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default);

    /// <summary>Grouped expected stock of one product inside a count session, with fingerprint.</summary>
    Task<StockCountProductResponse> GetCountProductAsync(Guid sessionId, Guid catalogProductId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Posts one counted product immediately (the session may stay open and
    /// sales keep running). Throws <see cref="StockCountConflictException"/>
    /// with a refreshed snapshot when stock changed since the read.
    /// </summary>
    Task<StockCountProductPostResponse> PostCountProductAsync(Guid sessionId, Guid catalogProductId, PostStockCountProductRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes a count session. A full count requires every scope product
    /// to have a posted count item; a random count requires at least one.
    /// </summary>
    Task<StockCountSessionResponse> CompleteCountSessionAsync(Guid sessionId, CompleteStockCountSessionRequest request, CancellationToken cancellationToken = default);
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
    decimal? PurchaseUnitCost = null,
    // Optional caller expectations. Inventory always re-derives the
    // authoritative product/store/unit/expiry/batch from the persisted
    // purchase + receipt lines and rejects any mismatch; these fields only
    // add a second cross-check, they are never trusted on their own.
    Guid? ExpectedCatalogProductId = null,
    Guid? ExpectedStoreLocationId = null,
    DateOnly? ExpectedExpiryDate = null,
    bool ExpectedExpirySpecified = false,
    string? ExpectedBatchReference = null,
    bool ExpectedBatchSpecified = false);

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
    string Reason,
    Guid? ExpectedCatalogProductId = null,
    Guid? ExpectedStoreLocationId = null,
    DateOnly? ExpectedExpiryDate = null,
    bool ExpectedExpirySpecified = false,
    string? ExpectedBatchReference = null,
    bool ExpectedBatchSpecified = false);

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

public sealed record InventorySalesReturnWithoutInvoicePostingRequest(
    Guid CatalogProductId,
    Guid StoreLocationId,
    Guid UnitDefinitionId,
    string QuantityText,
    Guid ReturnId,
    Guid ReturnLineId,
    ReturnStockDisposition ReturnDisposition,
    string IdempotencyKey,
    string Reason,
    DateOnly? ExpiryDate = null,
    string? BatchReference = null,
    Guid? PreferredStockIdentityId = null);

public sealed record InventoryPurchaseStockIdentityRequest(
    Guid PurchaseDocumentId,
    Guid PurchaseLineId,
    DateOnly? ExpiryDate,
    string? BatchReference);

/// <summary>
/// One FEFO sale line. QuantityText is invariant decimal text in
/// UnitDefinitionId (the sale unit). PackagingDefinitionId/Version must be
/// the currently approved snapshot the sale was priced from.
/// PreferredStockIdentityId is an optional cashier-selected position: it is
/// validated as sellable for this product/store and only breaks ties within
/// the same expiry date; allocation always remains earliest-expiry first.
/// </summary>
public sealed record InventoryFefoSalePostingRequest(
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
    string Reason,
    Guid? PreferredStockIdentityId = null);

/// <summary>
/// One stock slice consumed by a FEFO sale line. Exact quantities are
/// positive and expressed in the sale unit (ExactQuantity*) and in the
/// product reference unit (ReferenceExact*). The inventory movement itself
/// stores the signed exact effect in the stock identity's unit.
/// </summary>
public sealed record InventoryFefoAllocationResult(
    Guid StockIdentityId,
    Guid MovementId,
    Guid IdentityUnitDefinitionId,
    DateOnly? ExpiryDate,
    string? BatchReference,
    BatchIdentityStatus BatchIdentityStatus,
    string QuantityText,
    string ExactQuantityNumerator,
    string ExactQuantityDenominator,
    string ReferenceExactQuantityNumerator,
    string ReferenceExactQuantityDenominator,
    InventoryCostStatus CostStatus,
    string? CostAmountText,
    string? BalanceBeforeQuantityText,
    string? BalanceAfterQuantityText);

public sealed record InventoryFefoSaleResult(
    Guid SaleId,
    Guid SaleLineId,
    Guid CatalogProductId,
    Guid StoreLocationId,
    IReadOnlyList<InventoryFefoAllocationResult> Allocations,
    string TotalQuantityText,
    string ExactTotalQuantityNumerator,
    string ExactTotalQuantityDenominator,
    bool IdempotentReplay);
