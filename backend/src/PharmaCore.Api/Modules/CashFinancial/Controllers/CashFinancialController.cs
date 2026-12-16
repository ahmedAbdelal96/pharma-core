using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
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

    [HttpPost("movements"), RequirePermission("cash.movement.record")]
    public Task<CashMovementResult> PostMovement(CashMovementRequest request, CancellationToken cancellationToken) => service.PostCashMovementAsync(request, cancellationToken);
    [HttpPost("movements/{movementId:guid}/reverse"), RequirePermission("cash.adjustment.approve")]
    public Task<CashMovementResult> ReverseMovement(Guid movementId, ReverseCashMovementRequest request, CancellationToken cancellationToken) => service.ReverseCashMovementAsync(movementId, request, cancellationToken);
    [HttpGet("suppliers/{supplierId:guid}/statement"), RequirePermission("purchases.financial.view")]
    public Task<SupplierStatementResponse> SupplierStatement(Guid supplierId, CancellationToken cancellationToken) => service.GetSupplierStatementAsync(supplierId, cancellationToken);
    [HttpPost("suppliers/{supplierId:guid}/payments"), RequirePermission("cash.payment.record")]
    public Task<SupplierSettlementResult> PaySupplier(Guid supplierId, SupplierPaymentRequest request, CancellationToken cancellationToken) => service.PaySupplierAsync(supplierId, request, cancellationToken);
    [HttpPost("supplier-payments/{movementId:guid}/reverse"), RequirePermission("cash.adjustment.approve")]
    public Task<SupplierSettlementResult> ReverseSupplierPayment(Guid movementId, ReverseSupplierPaymentRequest request, CancellationToken cancellationToken) => service.ReverseSupplierPaymentAsync(movementId, request, cancellationToken);
    [HttpPost("suppliers/{supplierId:guid}/refunds"), RequirePermission("cash.refund")]
    public Task<SupplierSettlementResult> RefundSupplier(Guid supplierId, SupplierRefundRequest request, CancellationToken cancellationToken) => service.RefundSupplierAsync(supplierId, request, cancellationToken);
    [HttpGet("opening-balances"), RequirePermission("cash.balances.view")]
    public Task<IReadOnlyList<FinancialOpeningBalanceResponse>> OpeningBalances([FromQuery] FinancialOpeningBalanceStatus? status, CancellationToken cancellationToken) => service.QueryOpeningBalancesAsync(status, cancellationToken);
    [HttpPost("opening-balances"), RequirePermission("cash.adjustment.approve")]
    public Task<FinancialOpeningBalanceResponse> CreateOpeningBalance(CreateFinancialOpeningBalanceRequest request, CancellationToken cancellationToken) => service.CreateOpeningBalanceAsync(request, cancellationToken);
    [HttpPost("opening-balances/{id:guid}/review"), RequirePermission("cash.adjustment.approve")]
    public Task<FinancialOpeningBalanceResponse> ReviewOpeningBalance(Guid id, ReviewFinancialOpeningBalanceRequest request, CancellationToken cancellationToken) => service.ReviewOpeningBalanceAsync(id, request, cancellationToken);
    [HttpPost("reconciliations"), RequirePermission("cash.reconcile")]
    public Task<CashBalanceReconciliationResponse> Reconcile(CashBalanceReconciliationRequest request, CancellationToken cancellationToken) => service.ReconcileCashAsync(request, cancellationToken);
    [HttpGet("reconciliations"), RequirePermission("cash.reconcile")]
    public Task<IReadOnlyList<CashBalanceReconciliationResponse>> Reconciliations([FromQuery] Guid? accountId, CancellationToken cancellationToken) => service.QueryReconciliationsAsync(accountId, cancellationToken);

    [HttpGet("legacy/evidence"), RequirePermission("cash.balances.view")]
    public Task<PagedResult<LegacyFinancialEvidenceResponse>> LegacyEvidence([FromQuery] QueryLegacyFinancialEvidenceRequest request, CancellationToken cancellationToken) => legacy.QueryAsync(request, cancellationToken);

    [HttpGet("legacy/evidence/{id:guid}"), RequirePermission("cash.balances.view")]
    public Task<LegacyFinancialEvidenceDetailResponse> LegacyEvidenceDetail(Guid id, CancellationToken cancellationToken) => legacy.GetAsync(id, cancellationToken);

    [HttpGet("legacy/reconciliation/{runId:guid}"), RequirePermission("cash.reconcile")]
    public Task<LegacyFinancialReconciliationResponse> LegacyReconciliation(Guid runId, CancellationToken cancellationToken) => legacy.ReconcileAsync(runId, cancellationToken);

    [HttpPut("legacy/evidence/{id:guid}/review"), RequirePermission("cash.reconcile")]
    public Task<LegacyFinancialEvidenceDetailResponse> ReviewLegacyEvidence(Guid id, ReviewLegacyFinancialEvidenceRequest request, CancellationToken cancellationToken) => legacy.ReviewDeferredAsync(id, request, cancellationToken);
}
