using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

public interface ICashFinancialService
{
    Task<CheckoutFinancialContext> GetCheckoutContextAsync(Guid storeLocationId, CancellationToken cancellationToken = default);
    Task<FinancialAccountResponse> CreateAccountAsync(CreateFinancialAccountRequest request, CancellationToken cancellationToken = default);
    Task<FinancialAccountResponse> UpdateAccountAsync(Guid accountId, UpdateFinancialAccountRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<FinancialAccountResponse>> QueryAccountsAsync(Guid? storeLocationId, int page, int pageSize, string? search = null, CancellationToken cancellationToken = default);
    Task<PagedResult<AccountMovementResponse>> QueryMovementsAsync(Guid? accountId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<FinancialAccountStatementResponse> GetAccountStatementAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default);
    Task<FinancialAccountStatementResponse> GetAccountStatementForPrintAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default);
    Task<byte[]> ExportAccountStatementCsvAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default);
    Task<byte[]> ExportAccountStatementXlsxAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<CustomerReceivableResponse>> QueryReceivablesAsync(Guid customerId, int page, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>Server-aggregated signed balance over all receivables + credit entries (عليه/له/خالص). Permission: customers.financial.view.</summary>
    Task<CustomerBalanceResponse> GetCustomerBalanceAsync(Guid customerId, CancellationToken cancellationToken = default);
    /// <summary>Active account options for comboboxes (drawer/safe/InstaPay/VodafoneCash/...). Permission: cash.expense.record, cash.payment.record, cash.balances.view or sales.pos.access.</summary>
    Task<IReadOnlyList<FinancialAccountOption>> QueryAccountOptionsAsync(Guid? storeLocationId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Sales tender contract: allocations may mix CashDrawer/InstaPay/VodafoneCash/Wallet/Safe,
    /// Credit (آجل, creates a receivable; optional customer limit, null = open), and
    /// CustomerCredit (pay from the customer's له balance, consumed FIFO, no cash movement).
    /// </summary>
    Task<SaleSettlementResult> PostSaleSettlementAsync(SaleSettlementRequest request, CancellationToken cancellationToken = default);
    Task<SaleSettlementResult> GetSaleSettlementAsync(Guid saleId, CancellationToken cancellationToken = default);
    Task<SaleSettlementResult> PostSaleRefundAsync(SaleRefundRequest request, CancellationToken cancellationToken = default);
    Task<SaleSettlementResult> CollectCustomerAsync(CustomerCollectionRequest request, CancellationToken cancellationToken = default);
    Task<CashMovementResult> PostCashMovementAsync(CashMovementRequest request, CancellationToken cancellationToken = default);
    Task<SupplierStatementResponse> GetSupplierStatementAsync(Guid supplierId, int page = 1, int pageSize = 25, string? search = null, CancellationToken cancellationToken = default);
    Task<SupplierSettlementResult> PaySupplierAsync(Guid supplierId, SupplierPaymentRequest request, CancellationToken cancellationToken = default);
    Task<SupplierSettlementResult> ReverseSupplierPaymentAsync(Guid movementId, ReverseSupplierPaymentRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FinancialOpeningBalanceResponse>> QueryOpeningBalancesAsync(FinancialOpeningBalanceStatus? status, CancellationToken cancellationToken = default);
    Task<FinancialOpeningBalanceResponse> CreateOpeningBalanceAsync(CreateFinancialOpeningBalanceRequest request, CancellationToken cancellationToken = default);
    Task<FinancialOpeningBalanceResponse> ReviewOpeningBalanceAsync(Guid id, ReviewFinancialOpeningBalanceRequest request, CancellationToken cancellationToken = default);
    Task<CashBalanceReconciliationResponse> ReconcileCashAsync(CashBalanceReconciliationRequest request, CancellationToken cancellationToken = default);
    /// <summary>
    /// Posts the supplier payable for a received purchase. The optional
    /// supplier limit is checked against the balance after any payment made
    /// immediately with the invoice (<paramref name="immediatePaymentAmount"/>),
    /// so a cash invoice does not trip a limit it never increases. Runs in
    /// the caller's transaction when one is active on the shared DbContext.
    /// </summary>
    Task PostReceivedPurchasePayableAsync(Guid purchaseId, Guid supplierId, DateOnly businessDate, decimal amount, CancellationToken cancellationToken = default, decimal immediatePaymentAmount = 0m);
    Task PostPurchaseReturnCreditAsync(Guid purchaseId, Guid supplierId, Guid returnId, DateOnly businessDate, decimal amount, CancellationToken cancellationToken = default);
    Task<CashMovementResult> ReverseCashMovementAsync(Guid movementId, ReverseCashMovementRequest request, CancellationToken cancellationToken = default);
    Task<SupplierSettlementResult> RefundSupplierAsync(Guid supplierId, SupplierRefundRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CashBalanceReconciliationResponse>> QueryReconciliationsAsync(Guid? accountId, CancellationToken cancellationToken = default);
}
