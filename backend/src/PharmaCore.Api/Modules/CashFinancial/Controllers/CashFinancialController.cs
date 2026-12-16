using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;

namespace PharmaCore.Api.Modules.CashFinancial.Controllers;

[ApiController, Route("api/cash-financial")]
public sealed class CashFinancialController(ICashFinancialService service, ILegacyFinancialArchive legacy) : ControllerBase
{
    [HttpGet("checkout-context/{storeLocationId:guid}"), RequirePermission("sales.pos.access")]
    public Task<CheckoutFinancialContext> CheckoutContext(Guid storeLocationId, CancellationToken cancellationToken) => service.GetCheckoutContextAsync(storeLocationId, cancellationToken);
    [HttpGet("accounts"), RequirePermission("cash.balances.view")]
    public Task<PagedResult<FinancialAccountResponse>> Accounts([FromQuery] Guid? storeLocationId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => service.QueryAccountsAsync(storeLocationId, page, pageSize, cancellationToken);
    [HttpGet("movements"), RequirePermission("cash.summary.view")]
    public Task<PagedResult<AccountMovementResponse>> Movements([FromQuery] Guid? accountId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => service.QueryMovementsAsync(accountId, page, pageSize, cancellationToken);
    [HttpGet("customers/{customerId:guid}/receivables"), RequirePermission("customers.financial.view")]
    public Task<PagedResult<CustomerReceivableResponse>> Receivables(Guid customerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => service.QueryReceivablesAsync(customerId, page, pageSize, cancellationToken);
    [HttpPost("accounts"), RequirePermission("cash.movement.record")]
    public Task<FinancialAccountResponse> CreateAccount(CreateFinancialAccountRequest request, CancellationToken cancellationToken) => service.CreateAccountAsync(request, cancellationToken);
    [HttpPut("accounts/{accountId:guid}"), RequirePermission("cash.movement.record")]
    public Task<FinancialAccountResponse> UpdateAccount(Guid accountId, UpdateFinancialAccountRequest request, CancellationToken cancellationToken) => service.UpdateAccountAsync(accountId, request, cancellationToken);
    [HttpPost("collections"), RequirePermission("cash.payment.record")]
    public Task<SaleSettlementResult> Collect(CustomerCollectionRequest request, CancellationToken cancellationToken) => service.CollectCustomerAsync(request, cancellationToken);

    [HttpGet("legacy/evidence"), RequirePermission("cash.balances.view")]
    public Task<PagedResult<LegacyFinancialEvidenceResponse>> LegacyEvidence([FromQuery] QueryLegacyFinancialEvidenceRequest request, CancellationToken cancellationToken) => legacy.QueryAsync(request, cancellationToken);

    [HttpGet("legacy/evidence/{id:guid}"), RequirePermission("cash.balances.view")]
    public Task<LegacyFinancialEvidenceDetailResponse> LegacyEvidenceDetail(Guid id, CancellationToken cancellationToken) => legacy.GetAsync(id, cancellationToken);

    [HttpGet("legacy/reconciliation/{runId:guid}"), RequirePermission("cash.reconcile")]
    public Task<LegacyFinancialReconciliationResponse> LegacyReconciliation(Guid runId, CancellationToken cancellationToken) => legacy.ReconcileAsync(runId, cancellationToken);

    [HttpPut("legacy/evidence/{id:guid}/review"), RequirePermission("cash.reconcile")]
    public Task<LegacyFinancialEvidenceDetailResponse> ReviewLegacyEvidence(Guid id, ReviewLegacyFinancialEvidenceRequest request, CancellationToken cancellationToken) => legacy.ReviewDeferredAsync(id, request, cancellationToken);
}
