import { apiClient } from '@/common/api/api-client'
import type { BackendPagedResult } from '@/common/types/grid.types'
import { normalizeCustomerBalance, normalizeSupplierStatement } from '../utils/financial-labels'
import type {
  AccountMovement,
  CheckoutFinancialContext,
  CreateFinancialAccountRequest,
  FinancialAccount,
  UpdateFinancialAccountRequest,
  LegacyFinancialEvidence,
  LegacyFinancialEvidenceDetail,
  ReviewLegacyFinancialEvidenceRequest,
  CashMovementRequest,
  SupplierStatement,
  FinancialOpeningBalance,
  CreateOpeningBalanceRequest,
  CashReconciliationRequest,
  CashReconciliationResponse,
  FinancialAccountStatement,
  FinancialCategory,
  FinancialCategoryKind,
  FinancialDocument,
  FinancialDocumentKind,
  FinancialDocumentStatus,
  RecurringExpense,
  RecurringExpenseOccurrence,
  CashierShift,
  ShiftCashierOption,
  CustomerBalance,
  CreateFinancialCategoryRequest,
  UpdateFinancialCategoryRequest,
  CreateFinancialDocumentRequest,
  UpdateFinancialDocumentRequest,
} from '../types/cash-financial.types'

const qs = (params: Record<string, string | number | boolean | undefined>) =>
  new URLSearchParams(
    Object.entries(params)
      .filter(([, value]) => value !== undefined && value !== '')
      .map(([key, value]) => [key, String(value)])
  ).toString()

export const cashFinancialApi = {
  checkoutContext: (storeLocationId: string) =>
    apiClient.get<CheckoutFinancialContext>(`/cash-financial/checkout-context/${storeLocationId}`),
  accounts: (params?: { storeLocationId?: string; page?: number; pageSize?: number; search?: string }) =>
    apiClient.get<BackendPagedResult<FinancialAccount>>(`/cash-financial/accounts?${qs(params ?? {})}`),

  movements: (params?: { accountId?: string; page?: number; pageSize?: number }) =>
    apiClient.get<BackendPagedResult<AccountMovement>>(`/cash-financial/movements?${qs(params ?? {})}`),
  accountStatement: (accountId: string, params: { from: string; to: string; search?: string; movementType?: string; page?: number; pageSize?: number }) =>
    apiClient.get<FinancialAccountStatement>(`/cash-financial/accounts/${accountId}/statement?${qs(params)}`),
  exportAccountStatement: (accountId: string, params: { from: string; to: string; search?: string; movementType?: string }, format: 'csv' | 'xlsx') =>
    apiClient.download(`/cash-financial/accounts/${accountId}/statement/export.${format}?${qs(params)}`, { activity: 'user' }),
  printAccountStatement: (accountId: string, params: { from: string; to: string; search?: string; movementType?: string }) =>
    apiClient.get<FinancialAccountStatement>(`/cash-financial/accounts/${accountId}/statement/print?${qs(params)}`),
  shifts: (params?: { accountId?: string; openOnly?: boolean }) => apiClient.get<CashierShift[]>(`/cash-financial/shifts?${qs(params ?? {})}`),
  shiftCashiers: (accountId: string) => apiClient.get<ShiftCashierOption[]>(`/cash-financial/shifts/cashiers?${qs({ accountId })}`),
  openShift: (request: { accountId: string; openingCountText: string }) => apiClient.post<CashierShift>('/cash-financial/shifts', request),
  closeShift: (id: string, request: { countedClosingText: string | null; reason?: string }) => apiClient.post<CashierShift>(`/cash-financial/shifts/${id}/close`, request),
  handoverShift: (id: string, newCashierUserId: string, request: { countedClosingText: string | null; reason?: string }) => apiClient.post<CashierShift>(`/cash-financial/shifts/${id}/handover?${qs({ newCashierUserId })}`, request),
  reviewShift: (id: string, reviewNote: string) => apiClient.post<CashierShift>(`/cash-financial/shifts/${id}/review`, { reviewNote }),

  createAccount: (request: CreateFinancialAccountRequest) =>
    apiClient.post<FinancialAccount>('/cash-financial/accounts', request),

  updateAccount: (accountId: string, request: UpdateFinancialAccountRequest) =>
    apiClient.put<FinancialAccount>(`/cash-financial/accounts/${accountId}`, request),

  legacyEvidence: (params: { search?: string; sourceTable?: string; customerId?: string; supplierId?: string; fromDate?: string; toDate?: string; page?: number; pageSize?: number }) =>
    apiClient.get<BackendPagedResult<LegacyFinancialEvidence>>(`/cash-financial/legacy/evidence?${qs(params)}`, { activity: 'background' }),
  legacyEvidenceDetail: (id: string) => apiClient.get<LegacyFinancialEvidenceDetail>(`/cash-financial/legacy/evidence/${id}`, { activity: 'background' }),
  reviewLegacyEvidence: (id: string, request: ReviewLegacyFinancialEvidenceRequest) => apiClient.put<LegacyFinancialEvidenceDetail>(`/cash-financial/legacy/evidence/${id}/review`, request),
  postMovement: (request: CashMovementRequest) => apiClient.post<{ movementIds: string[]; amountText: string; operation: string }>('/cash-financial/movements', request),
  customerBalance: async (id: string): Promise<CustomerBalance> => normalizeCustomerBalance(await apiClient.get<unknown>(`/cash-financial/customers/${id}/balance`), id),
  supplierStatement: async (id: string, params?: { page?: number; pageSize?: number; search?: string }): Promise<SupplierStatement> => normalizeSupplierStatement(await apiClient.get<unknown>(`/cash-financial/suppliers/${id}/statement?${qs(params ?? {})}`)),
  paySupplier: (id: string, request: { storeLocationId: string; method: 'CashDrawer' | 'InstaPay' | 'VodafoneCash' | 'Wallet'; accountId?: string; amountText: string; idempotencyKey: string }) => apiClient.post('/cash-financial/suppliers/' + id + '/payments', request),
  openingBalances: (status?: string) => apiClient.get<FinancialOpeningBalance[]>(`/cash-financial/opening-balances?${qs({ status })}`),
  createOpeningBalance: (request: CreateOpeningBalanceRequest) => apiClient.post<FinancialOpeningBalance>('/cash-financial/opening-balances', request),
  reviewOpeningBalance: (id: string, decision: 'approve' | 'reject', reviewNote?: string) => apiClient.post<FinancialOpeningBalance>(`/cash-financial/opening-balances/${id}/review`, { decision, reviewNote }),
  reconcileCash: (request: CashReconciliationRequest) => apiClient.post<CashReconciliationResponse>('/cash-financial/reconciliations', request),
  reconciliations: (accountId?: string) => apiClient.get<CashReconciliationResponse[]>(`/cash-financial/reconciliations?${qs({ accountId })}`),
  refundSupplier: (id: string, request: { storeLocationId: string; method: 'CashDrawer' | 'InstaPay' | 'VodafoneCash' | 'Wallet'; accountId?: string; amountText: string; idempotencyKey: string }) => apiClient.post(`/cash-financial/suppliers/${id}/refunds`, request),
  categories: (params?: { kind?: FinancialCategoryKind; isActive?: boolean; search?: string; page?: number; pageSize?: number }) =>
    apiClient.get<BackendPagedResult<FinancialCategory>>(`/cash-financial/categories?${qs(params ?? {})}`),
  createCategory: (request: CreateFinancialCategoryRequest) =>
    apiClient.post<FinancialCategory>('/cash-financial/categories', request),
  updateCategory: (id: string, request: UpdateFinancialCategoryRequest) =>
    apiClient.put<FinancialCategory>(`/cash-financial/categories/${id}`, request),
  deleteCategory: (id: string) => apiClient.delete<void>(`/cash-financial/categories/${id}`),
  documents: (params?: { kind?: FinancialDocumentKind; status?: FinancialDocumentStatus; categoryId?: string; accountId?: string; from?: string; to?: string; search?: string; page?: number; pageSize?: number }) =>
    apiClient.get<BackendPagedResult<FinancialDocument>>(`/cash-financial/documents?${qs(params ?? {})}`),
  createDocument: (request: CreateFinancialDocumentRequest) =>
    apiClient.post<FinancialDocument>('/cash-financial/documents', request),
  updateDocument: (id: string, request: UpdateFinancialDocumentRequest) =>
    apiClient.put<FinancialDocument>(`/cash-financial/documents/${id}`, request),
  postDocument: (id: string) => apiClient.post<FinancialDocument>(`/cash-financial/documents/${id}/post`, {}),
  reverseDocument: (id: string, request: { reason: string; idempotencyKey: string }) => apiClient.post<FinancialDocument>(`/cash-financial/documents/${id}/reverse`, request),
  recurringExpenses: () => apiClient.get<RecurringExpense[]>('/cash-financial/recurring-expenses'),
  createRecurringExpense: (request: { name: string; categoryId: string; suggestedAccountId?: string | null; expectedAmountText?: string | null; cadence: 'Monthly' | 'Weekly'; dueDay: number; startsOn: string; endsOn?: string | null }) => apiClient.post<RecurringExpense>('/cash-financial/recurring-expenses', request),
  setRecurringExpenseActive: (id: string, isActive: boolean) => apiClient.put<RecurringExpense>(`/cash-financial/recurring-expenses/${id}/status`, isActive),
  generateRecurringReminders: (throughDate: string) => apiClient.post<RecurringExpenseOccurrence[]>(`/cash-financial/recurring-expenses/reminders?${qs({ throughDate })}`, {}),
  createDraftFromReminder: (id: string, request: { accountId: string; amountText?: string | null }) => apiClient.post<FinancialDocument>(`/cash-financial/recurring-expenses/reminders/${id}/draft`, request),
}
