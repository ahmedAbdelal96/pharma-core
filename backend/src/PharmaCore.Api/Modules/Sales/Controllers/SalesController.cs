using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.Sales.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Controllers;

[ApiController, Route("api/sales")]
public sealed class SalesController(ISalesService service, ILegacySalesArchive legacy) : ControllerBase
{
    [HttpGet("legacy"), RequirePermission("sales.receipt.reprint")]
    public Task<PagedResult<LegacySalesSummaryResponse>> QueryLegacy([FromQuery] QueryLegacySalesRequest request, CancellationToken cancellationToken) => legacy.QueryAsync(request, cancellationToken);
    [HttpGet("legacy/{id:guid}"), RequirePermission("sales.receipt.reprint")]
    public Task<LegacySalesDetailResponse> GetLegacy(Guid id, CancellationToken cancellationToken) => legacy.GetAsync(id, cancellationToken);
    [HttpGet("resolve-identifier"), RequirePermission("sales.pos.access")]
    public Task<ProductSaleResolutionResponse> ResolveIdentifier([FromQuery] string value, [FromQuery] string? kind, CancellationToken cancellationToken) => service.ResolveIdentifierAsync(value, kind, cancellationToken);
    [HttpGet("pos/context"), RequirePermission("sales.pos.access")]
    public Task<PosContextResponse> PosContext(CancellationToken cancellationToken) => service.GetPosContextAsync(cancellationToken);
    [HttpGet("pos/recovery"), RequirePermission("sales.confirm")]
    public Task<PosRecoveryStatusResponse> PosRecovery([FromQuery] string idempotencyKey, [FromQuery] Guid storeLocationId, CancellationToken cancellationToken) => service.GetRecoveryStatusAsync(idempotencyKey, storeLocationId, cancellationToken);
    [HttpPost("pos/recovery/attempt"), RequirePermission("sales.confirm")]
    public Task<PosRecoveryStatusResponse> PrepareRecoveryAttempt(CheckoutRequest request, CancellationToken cancellationToken) => service.PrepareRecoveryAttemptAsync(request, cancellationToken);
    [HttpPost("pos/recovery/resolve"), RequirePermission("sales.recovery.resolve")]
    public Task<PosRecoveryStatusResponse> ResolveRecovery([FromQuery] string idempotencyKey, [FromQuery] Guid storeLocationId, PosRecoveryResolveRequest request, CancellationToken cancellationToken) => service.ResolveRecoveryAsync(idempotencyKey, storeLocationId, request.Reason, cancellationToken);
    [HttpGet("pos/products"), RequirePermission("sales.pos.access")]
    public Task<PagedResult<PosProductSearchResponse>> PosProducts([FromQuery] QueryPosProductsRequest request, CancellationToken cancellationToken) => service.SearchPosProductsAsync(request, cancellationToken);
    [HttpGet("pos/products/{productId:guid}/alternatives"), RequirePermission("sales.pos.access")]
    public Task<PosAlternativesResponse> PosAlternatives(Guid productId, [FromQuery] Guid storeLocationId, CancellationToken cancellationToken) => service.GetPosAlternativesAsync(productId, storeLocationId, cancellationToken);
    [HttpGet, RequirePermission("sales.receipt.reprint")]
    public Task<PagedResult<SaleSummaryResponse>> Query([FromQuery] QuerySalesRequest request, CancellationToken cancellationToken) => service.QueryAsync(request, cancellationToken);
    [HttpGet("{saleId:guid}"), RequirePermission("sales.receipt.reprint")]
    public Task<SaleDetailResponse> Get(Guid saleId, CancellationToken cancellationToken) => service.GetAsync(saleId, cancellationToken);
    [HttpPost("checkout"), RequirePermission("sales.confirm")]
    public Task<SaleCheckoutResponse> Checkout(CheckoutRequest request, CancellationToken cancellationToken) => service.CheckoutAsync(request, cancellationToken);
    [HttpPost("returns"), RequirePermission("sales.return")]
    public Task<SalesReturnResponse> Return(CreateSalesReturnRequest request, CancellationToken cancellationToken) => service.CreateReturnAsync(request, cancellationToken);
    [HttpGet("{saleId:guid}/return-eligibility"), RequirePermission("sales.return")]
    public Task<ReturnEligibilityResponse> ReturnEligibility(Guid saleId, CancellationToken cancellationToken) => service.GetReturnEligibilityAsync(saleId, cancellationToken);
    [HttpPost("{saleId:guid}/print-attempts"), RequirePermission("sales.receipt.reprint")]
    public Task<PrintAttemptRequest> PrintAttempt(Guid saleId, PrintAttemptRequest request, CancellationToken cancellationToken) => service.RecordPrintAttemptAsync(saleId, request, cancellationToken);
    [HttpGet("held"), RequirePermission("sales.pos.access")]
    public Task<PagedResult<HeldSaleSummaryResponse>> QueryHeld([FromQuery] QueryHeldSalesRequest request, CancellationToken cancellationToken) => service.QueryHeldSalesAsync(request, cancellationToken);
    [HttpPost("held"), RequirePermission("sales.create")]
    public Task<HeldSaleResponse> CreateHeld(HeldSaleRequest request, CancellationToken cancellationToken) => service.CreateHeldSaleAsync(request, cancellationToken);
    [HttpGet("held/{heldSaleId:guid}"), RequirePermission("sales.pos.access")]
    public Task<HeldSaleResponse> GetHeld(Guid heldSaleId, CancellationToken cancellationToken) => service.GetHeldSaleAsync(heldSaleId, cancellationToken);
    [HttpPut("held/{heldSaleId:guid}"), RequirePermission("sales.create")]
    public Task<HeldSaleResponse> UpdateHeld(Guid heldSaleId, HeldSaleRequest request, CancellationToken cancellationToken) => service.UpdateHeldSaleAsync(heldSaleId, request, cancellationToken);
    [HttpDelete("held/{heldSaleId:guid}"), RequirePermission("sales.create")]
    public Task<HeldSaleResponse> CancelHeld(Guid heldSaleId, CancellationToken cancellationToken) => service.CancelHeldSaleAsync(heldSaleId, cancellationToken);
    [HttpPost("held/{heldSaleId:guid}/complete"), RequirePermission("sales.confirm")]
    public Task<SaleCheckoutResponse> CompleteHeld(Guid heldSaleId, CompleteHeldSaleRequest request, CancellationToken cancellationToken) => service.CompleteHeldSaleAsync(heldSaleId, request, cancellationToken);
    [HttpGet("returns/search"), RequirePermission("sales.return")]
    public Task<PagedResult<ReturnSearchSaleResponse>> SearchReturnSales([FromQuery] QueryReturnSearchRequest request, CancellationToken cancellationToken) => service.SearchReturnSalesAsync(request, cancellationToken);
    [HttpGet("returns"), RequirePermission("sales.return")]
    public Task<PagedResult<SalesReturnSummaryResponse>> QueryReturns([FromQuery] QuerySalesReturnsRequest request, CancellationToken cancellationToken) => service.QueryReturnsAsync(request, cancellationToken);
}
