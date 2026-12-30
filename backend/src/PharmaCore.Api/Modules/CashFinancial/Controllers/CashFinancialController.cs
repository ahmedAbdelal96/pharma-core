using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;

namespace PharmaCore.Api.Modules.CashFinancial.Controllers;

[ApiController, Route("api/cash-financial")]
public sealed class CashFinancialController(ICashFinancialService service, IFinancialDocumentsService documents, ICashierShiftService shifts, ILegacyFinancialArchive legacy) : ControllerBase
{
    [HttpGet("categories"), RequireAnyPermission("cash.summary.view", "cash.expense.record", "cash.income.record", "cash.expense.category.manage")]
    public Task<PagedResult<FinancialCategoryResponse>> Categories([FromQuery] QueryFinancialCategoriesRequest request, CancellationToken ct) => documents.QueryCategoriesAsync(request, ct);
    [HttpPost("categories"), RequirePermission("cash.expense.category.manage")]
    public Task<FinancialCategoryResponse> CreateCategory(CreateFinancialCategoryRequest request, CancellationToken ct) => documents.CreateCategoryAsync(request, ct);
    [HttpPut("categories/{id:guid}"), RequirePermission("cash.expense.category.manage")]
    public Task<FinancialCategoryResponse> UpdateCategory(Guid id, UpdateFinancialCategoryRequest request, CancellationToken ct) => documents.UpdateCategoryAsync(id, request, ct);
    [HttpDelete("categories/{id:guid}"), RequirePermission("cash.expense.category.manage")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct) { await documents.DeleteCategoryAsync(id, ct); return NoContent(); }
    [HttpGet("documents"), RequirePermission("cash.summary.view")]
    public Task<PagedResult<FinancialDocumentResponse>> Documents([FromQuery] QueryFinancialDocumentsRequest request, CancellationToken ct) => documents.QueryDocumentsAsync(request, ct);
    [HttpPost("documents"), RequireAnyPermission("cash.expense.record", "cash.income.record")] // service narrows by document kind
    public Task<FinancialDocumentResponse> CreateDocument(CreateFinancialDocumentRequest request, CancellationToken ct) => documents.CreateDocumentAsync(request, ct);
    [HttpPut("documents/{id:guid}"), RequireAnyPermission("cash.expense.record", "cash.income.record")] // service narrows by document kind
    public Task<FinancialDocumentResponse> UpdateDocument(Guid id, UpdateFinancialDocumentRequest request, CancellationToken ct) => documents.UpdateDraftAsync(id, request, ct);
    [HttpPost("documents/{id:guid}/post"), RequireAnyPermission("cash.expense.post", "cash.income.post")] // service narrows by document kind
    public Task<FinancialDocumentResponse> PostDocument(Guid id, CancellationToken ct) => documents.PostDocumentAsync(id, ct);
    [HttpPost("documents/{id:guid}/reverse"), RequireAnyPermission("cash.expense.reverse", "cash.income.reverse")] // service narrows by document kind
    public Task<FinancialDocumentResponse> ReverseDocument(Guid id, ReverseFinancialDocumentRequest request, CancellationToken ct) => documents.ReverseDocumentAsync(id, request, ct);
    [HttpGet("recurring-expenses"), RequirePermission("cash.summary.view")]
    public Task<IReadOnlyList<RecurringExpenseResponse>> RecurringExpenses(CancellationToken ct) => documents.QueryRecurringExpensesAsync(ct);
    [HttpPost("recurring-expenses"), RequirePermission("cash.recurring.manage")]
    public Task<RecurringExpenseResponse> CreateRecurringExpense(CreateRecurringExpenseRequest request, CancellationToken ct) => documents.CreateRecurringExpenseAsync(request, ct);
    [HttpPut("recurring-expenses/{id:guid}/status"), RequirePermission("cash.recurring.manage")]
    public Task<RecurringExpenseResponse> SetRecurringExpenseStatus(Guid id, [FromBody] bool isActive, CancellationToken ct) => documents.SetRecurringExpenseActiveAsync(id, isActive, ct);
    [HttpPost("recurring-expenses/reminders"), RequirePermission("cash.recurring.manage")]
    public Task<IReadOnlyList<RecurringExpenseOccurrenceResponse>> GenerateRecurringReminders([FromQuery] DateOnly throughDate, CancellationToken ct) => documents.GenerateRecurringRemindersAsync(throughDate, ct);
    [HttpPost("recurring-expenses/reminders/{id:guid}/draft"), RequirePermission("cash.expense.record")]
    public Task<FinancialDocumentResponse> CreateExpenseDraftFromReminder(Guid id, CreateRecurringExpenseDraftRequest request, CancellationToken ct) => documents.CreateDraftFromOccurrenceAsync(id, request.AccountId, request.AmountText, ct);

    [HttpGet("checkout-context/{storeLocationId:guid}"), RequirePermission("sales.pos.access")]
    public Task<CheckoutFinancialContext> CheckoutContext(Guid storeLocationId, CancellationToken cancellationToken) => service.GetCheckoutContextAsync(storeLocationId, cancellationToken);
    [HttpGet("accounts"), RequirePermission("cash.balances.view")]
    public Task<PagedResult<FinancialAccountResponse>> Accounts([FromQuery] Guid? storeLocationId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string? search = null, CancellationToken cancellationToken = default) => service.QueryAccountsAsync(storeLocationId, page, pageSize, search, cancellationToken);
    [HttpGet("movements"), RequirePermission("cash.summary.view")]
    public Task<PagedResult<AccountMovementResponse>> Movements([FromQuery] Guid? accountId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => service.QueryMovementsAsync(accountId, page, pageSize, cancellationToken);
    [HttpGet("accounts/{accountId:guid}/statement"), RequirePermission("cash.balances.view")]
    public Task<FinancialAccountStatementResponse> AccountStatement(Guid accountId, [FromQuery] QueryFinancialAccountStatementRequest request, CancellationToken ct) => service.GetAccountStatementAsync(accountId, request, ct);
    [HttpGet("accounts/{accountId:guid}/statement/print"), RequirePermission("cash.balances.view"), RequirePermission("reports.export.standard")]
    public Task<FinancialAccountStatementResponse> PrintAccountStatement(Guid accountId, [FromQuery] QueryFinancialAccountStatementRequest request, CancellationToken ct) => service.GetAccountStatementForPrintAsync(accountId, request, ct);
    [HttpGet("accounts/{accountId:guid}/statement/export.csv"), RequirePermission("cash.balances.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportAccountStatementCsv(Guid accountId, [FromQuery] QueryFinancialAccountStatementRequest request, CancellationToken ct)
    {
        var bytes = await service.ExportAccountStatementCsvAsync(accountId, request, ct);
        return File(bytes, "text/csv; charset=utf-8", $"pharmacore-account-statement-{accountId:N}.csv");
    }
    [HttpGet("accounts/{accountId:guid}/statement/export.xlsx"), RequirePermission("cash.balances.view"), RequirePermission("reports.export.standard")]
    public async Task<IActionResult> ExportAccountStatementXlsx(Guid accountId, [FromQuery] QueryFinancialAccountStatementRequest request, CancellationToken ct)
    {
        var bytes = await service.ExportAccountStatementXlsxAsync(accountId, request, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"pharmacore-account-statement-{accountId:N}.xlsx");
    }
    [HttpGet("customers/{customerId:guid}/balance"), RequirePermission("customers.financial.view")]
    public Task<CustomerBalanceResponse> CustomerBalance(Guid customerId, CancellationToken cancellationToken) => service.GetCustomerBalanceAsync(customerId, cancellationToken);
    [HttpGet("accounts/options"), RequireAnyPermission("cash.expense.record", "cash.income.record", "cash.payment.record", "cash.balances.view", "sales.pos.access", "cash.summary.view")]
    public Task<IReadOnlyList<FinancialAccountOption>> AccountOptions([FromQuery] Guid? storeLocationId, CancellationToken cancellationToken) => service.QueryAccountOptionsAsync(storeLocationId, cancellationToken);
    [HttpGet("customers/{customerId:guid}/receivables"), RequirePermission("customers.financial.view")]
    public Task<PagedResult<CustomerReceivableResponse>> Receivables(Guid customerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => service.QueryReceivablesAsync(customerId, page, pageSize, cancellationToken);
    [HttpPost("accounts"), RequirePermission("cash.account.manage")]
    public Task<FinancialAccountResponse> CreateAccount(CreateFinancialAccountRequest request, CancellationToken cancellationToken) => service.CreateAccountAsync(request, cancellationToken);
    [HttpPut("accounts/{accountId:guid}"), RequirePermission("cash.account.manage")]
    public Task<FinancialAccountResponse> UpdateAccount(Guid accountId, UpdateFinancialAccountRequest request, CancellationToken cancellationToken) => service.UpdateAccountAsync(accountId, request, cancellationToken);
    [HttpGet("shifts"), RequirePermission("cash.shift.open")]
    public Task<IReadOnlyList<CashierShiftResponse>> Shifts([FromQuery] Guid? accountId, [FromQuery] bool openOnly = false, CancellationToken ct = default) => shifts.QueryShiftsAsync(accountId, openOnly, ct);
    [HttpGet("shifts/cashiers"), RequirePermission("cash.shift.review"), RequirePermission("cash.balances.view")]
    public Task<IReadOnlyList<ShiftCashierOption>> ShiftCashiers([FromQuery] Guid accountId, CancellationToken ct) => shifts.QueryEligibleCashiersAsync(accountId, ct);
    [HttpPost("shifts"), RequirePermission("cash.shift.open")]
    public Task<CashierShiftResponse> OpenShift(OpenCashierShiftRequest request, CancellationToken ct) => shifts.OpenAsync(request, ct);
    [HttpPost("shifts/{id:guid}/close"), RequirePermission("cash.shift.close")]
    public Task<CashierShiftResponse> CloseShift(Guid id, CloseCashierShiftRequest request, CancellationToken ct) => shifts.CloseAsync(id, request, ct);
    [HttpPost("shifts/{id:guid}/handover"), RequirePermission("cash.shift.close")]
    public Task<CashierShiftResponse> HandoverShift(Guid id, [FromQuery] Guid newCashierUserId, CloseCashierShiftRequest request, CancellationToken ct) => shifts.HandoverAsync(id, newCashierUserId, request, ct);
    [HttpPost("shifts/{id:guid}/review"), RequirePermission("cash.shift.review")]
    public Task<CashierShiftResponse> ReviewShift(Guid id, ReviewCashierShiftRequest request, CancellationToken ct) => shifts.ReviewAsync(id, request, ct);
    [HttpPost("collections"), RequirePermission("cash.payment.record")]
    public Task<SaleSettlementResult> Collect(CustomerCollectionRequest request, CancellationToken cancellationToken) => service.CollectCustomerAsync(request, cancellationToken);

    [HttpPost("movements"), RequirePermission("cash.movement.record")]
    public Task<CashMovementResult> PostMovement(CashMovementRequest request, CancellationToken cancellationToken) => service.PostCashMovementAsync(request, cancellationToken);
    [HttpPost("movements/{movementId:guid}/reverse"), RequirePermission("cash.adjustment.approve")]
    public Task<CashMovementResult> ReverseMovement(Guid movementId, ReverseCashMovementRequest request, CancellationToken cancellationToken) => service.ReverseCashMovementAsync(movementId, request, cancellationToken);
    [HttpGet("suppliers/{supplierId:guid}/statement"), RequirePermission("purchases.financial.view")]
    public Task<SupplierStatementResponse> SupplierStatement(Guid supplierId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string? search = null, CancellationToken cancellationToken = default) => service.GetSupplierStatementAsync(supplierId, page, pageSize, search, cancellationToken);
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
