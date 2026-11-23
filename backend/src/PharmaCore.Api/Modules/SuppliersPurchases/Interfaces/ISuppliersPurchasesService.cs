using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

public interface ISuppliersPurchasesService
{
    Task<PagedResult<SupplierResponse>> QuerySuppliersAsync(QuerySuppliersRequest request, CancellationToken cancellationToken = default);
    Task<SupplierResponse> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default);
    Task<SupplierResponse> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default);
    Task<SupplierAssociationResponse> AddAssociationAsync(Guid supplierId, CreateSupplierAssociationRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<PurchaseResponse>> QueryPurchasesAsync(QueryPurchasesRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> SubmitPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<PurchaseResponse> ApprovePurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default);
    Task<ReceiptResponse> ReceiveAsync(Guid purchaseId, CreateReceiptRequest request, CancellationToken cancellationToken = default);
    Task<PurchaseReturnResponse> ReturnAsync(Guid purchaseId, CreateReturnRequest request, CancellationToken cancellationToken = default);
}
