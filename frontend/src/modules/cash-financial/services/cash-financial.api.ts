import { apiClient } from '@/common/api/api-client'
import type { BackendPagedResult } from '@/common/types/grid.types'
import type {
  AccountMovement,
  CheckoutFinancialContext,
  CreateFinancialAccountRequest,
  FinancialAccount,
  UpdateFinancialAccountRequest,
} from '../types/cash-financial.types'

const qs = (params: Record<string, string | number | undefined>) =>
  new URLSearchParams(
    Object.entries(params)
      .filter(([, value]) => value !== undefined && value !== '')
      .map(([key, value]) => [key, String(value)])
  ).toString()

export const cashFinancialApi = {
  checkoutContext: (storeLocationId: string) =>
    apiClient.get<CheckoutFinancialContext>(`/cash-financial/checkout-context/${storeLocationId}`),
  accounts: (params?: { storeLocationId?: string; page?: number; pageSize?: number }) =>
    apiClient.get<BackendPagedResult<FinancialAccount>>(`/cash-financial/accounts?${qs(params ?? {})}`),

  movements: (params?: { accountId?: string; page?: number; pageSize?: number }) =>
    apiClient.get<BackendPagedResult<AccountMovement>>(`/cash-financial/movements?${qs(params ?? {})}`),

  createAccount: (request: CreateFinancialAccountRequest) =>
    apiClient.post<FinancialAccount>('/cash-financial/accounts', request),

  updateAccount: (accountId: string, request: UpdateFinancialAccountRequest) =>
    apiClient.put<FinancialAccount>(`/cash-financial/accounts/${accountId}`, request),
}
