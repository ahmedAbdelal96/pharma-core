using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

public interface ISuppliersPurchasesService
{
    Task<PagedResult<SupplierResponse>> QuerySuppliersAsync(QuerySuppliersRequest request, CancellationToken cancellationToken = default);
    Task<SupplierResponse> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default);
    Task<SupplierResponse> GetSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default);
    Task<SupplierResponse> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default);
    Task<BulkSupplierLifecycleResponse> BulkSetSupplierLifecycleAsync(BulkSupplierLifecycleRequest request, CancellationToken cancellationToken = default);
    Task<SupplierAssociationResponse> AddAssociationAsync(Guid supplierId, CreateSupplierAssociationRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<SupplierAssociationResponse>> QueryAssociationsAsync(Guid supplierId, QuerySupplierAssociationsRequest request, CancellationToken cancellationToken = default);
    Task<SupplierAssociationResponse> UpdateAssociationAsync(Guid supplierId, Guid associationId, UpdateSupplierAssociationRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<PurchaseResponse>> QueryPurchasesAsync(QueryPurchasesRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<LegacyPurchaseEvidenceResponse>> QueryLegacyPurchaseEvidenceAsync(QueryLegacyPurchaseEvidenceRequest request, CancellationToken cancellationToken = default);
    Task<LegacyPurchaseEvidenceResponse> GetLegacyPurchaseEvidenceAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> GetPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> UpdateDraftAsync(Guid purchaseId, UpdatePurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> CancelAsync(Guid purchaseId, CancelPurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> SubmitPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> ApprovePurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<ReceiptResponse> ReceiveAsync(Guid purchaseId, CreateReceiptRequest request, CancellationToken cancellationToken = default);
    Task<ReceiptResponse> GetReceiptAsync(Guid purchaseId, Guid receiptId, CancellationToken cancellationToken = default);
    Task<PagedResult<ReceiptResponse>> QueryReceiptsAsync(Guid purchaseId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ReceiptResponse> RecoverReceiptAsync(Guid purchaseId, Guid receiptId, CancellationToken cancellationToken = default);
    Task<StockIdentityResponse> CreatePurchaseStockIdentityAsync(Guid purchaseId, CreatePurchaseStockIdentityRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockIdentityResponse>> GetEligibleStockIdentitiesAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<PurchaseReturnResponse> ReturnAsync(Guid purchaseId, CreateReturnRequest request, CancellationToken cancellationToken = default);
    Task<SupplierProductLookupResponse> SupplierProductLookupAsync(Guid supplierId, string? search, int take = 20, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> SavePurchaseAsync(SavePurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> HoldPurchaseAsync(SavePurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> UpdateHeldPurchaseAsync(Guid purchaseId, SavePurchaseRequest request, CancellationToken cancellationToken = default);
    Task DeleteHeldPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> UpdatePostedPurchaseAsync(Guid purchaseId, UpdatePostedPurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseReturnResponse> GetReturnAsync(Guid purchaseId, Guid returnId, CancellationToken cancellationToken = default);
    Task<PagedResult<PurchaseReturnResponse>> QueryReturnsAsync(Guid purchaseId, int page, int pageSize, CancellationToken cancellationToken = default);
}
