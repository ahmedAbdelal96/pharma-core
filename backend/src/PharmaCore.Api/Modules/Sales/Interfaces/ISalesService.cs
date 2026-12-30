using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Sales.DTOs;

namespace PharmaCore.Api.Modules.Sales.Interfaces;

public interface ISalesService
{
    Task<ProductSaleResolutionResponse> ResolveIdentifierAsync(string value, string? kind, CancellationToken cancellationToken = default);
    Task<PosContextResponse> GetPosContextAsync(CancellationToken cancellationToken = default);
    Task<PosRecoveryStatusResponse> GetRecoveryStatusAsync(string idempotencyKey, Guid storeLocationId, CancellationToken cancellationToken = default);
    Task<PosRecoveryStatusResponse> PrepareRecoveryAttemptAsync(CheckoutRequest request, CancellationToken cancellationToken = default);
    Task<PosRecoveryStatusResponse> ResolveRecoveryAsync(string idempotencyKey, Guid storeLocationId, string reason, CancellationToken cancellationToken = default);
    Task<PagedResult<PosProductSearchResponse>> SearchPosProductsAsync(QueryPosProductsRequest request, CancellationToken cancellationToken = default);
    Task<PosAlternativesResponse> GetPosAlternativesAsync(Guid productId, Guid storeLocationId, CancellationToken cancellationToken = default);
    Task<PagedResult<SaleSummaryResponse>> QueryAsync(QuerySalesRequest request, CancellationToken cancellationToken = default);
    Task<SaleDetailResponse> GetAsync(Guid saleId, CancellationToken cancellationToken = default);
    Task<SaleCheckoutResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default);
    Task<SalesReturnResponse> CreateReturnAsync(CreateSalesReturnRequest request, CancellationToken cancellationToken = default);
    Task<ReturnEligibilityResponse> GetReturnEligibilityAsync(Guid saleId, CancellationToken cancellationToken = default);
    Task<PrintAttemptRequest> RecordPrintAttemptAsync(Guid saleId, PrintAttemptRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<HeldSaleSummaryResponse>> QueryHeldSalesAsync(QueryHeldSalesRequest request, CancellationToken cancellationToken = default);
    Task<HeldSaleResponse> GetHeldSaleAsync(Guid heldSaleId, CancellationToken cancellationToken = default);
    Task<HeldSaleResponse> CreateHeldSaleAsync(HeldSaleRequest request, CancellationToken cancellationToken = default);
    Task<HeldSaleResponse> UpdateHeldSaleAsync(Guid heldSaleId, HeldSaleRequest request, CancellationToken cancellationToken = default);
    Task<HeldSaleResponse> CancelHeldSaleAsync(Guid heldSaleId, CancellationToken cancellationToken = default);
    Task<SaleCheckoutResponse> CompleteHeldSaleAsync(Guid heldSaleId, CompleteHeldSaleRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<ReturnSearchSaleResponse>> SearchReturnSalesAsync(QueryReturnSearchRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<SalesReturnSummaryResponse>> QueryReturnsAsync(QuerySalesReturnsRequest request, CancellationToken cancellationToken = default);
}
