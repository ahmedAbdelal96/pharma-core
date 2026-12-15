import { apiClient } from '@/common/api/api-client'
import type {
  CheckoutRequest,
  CheckoutFinancialContext,
  PosContextResponse,
  PosProductPage,
  ProductSaleResolution,
  ReturnEligibilityResponse,
  SaleDetailResponse,
  SalesPage,
  CreateSalesReturnRequest,
  PosRecoveryStatusResponse,
  LegacySalesPage,
  LegacySalesDetail,
} from '../types/sales.types'

const queryString = (params: Record<string, string | number | undefined | null>) =>
  new URLSearchParams(Object.entries(params).filter(([, value]) => value !== undefined && value !== null && value !== '').map(([key, value]) => [key, String(value)])).toString()

export const salesApi = {
  context: () =>
    apiClient.get<PosContextResponse>('/sales/pos/context', { activity: 'background' }),
  recoveryStatus: (idempotencyKey: string, storeLocationId: string) =>
    apiClient.get<PosRecoveryStatusResponse>(`/sales/pos/recovery?${queryString({ idempotencyKey, storeLocationId })}`, { activity: 'user' }),
  prepareRecoveryAttempt: (request: CheckoutRequest) =>
    apiClient.post<PosRecoveryStatusResponse>('/sales/pos/recovery/attempt', request, { activity: 'user' }),
  resolveRecovery: (idempotencyKey: string, storeLocationId: string, reason: string) =>
    apiClient.post<PosRecoveryStatusResponse>(`/sales/pos/recovery/resolve?${queryString({ idempotencyKey, storeLocationId })}`, { reason }, { activity: 'user' }),
  checkoutContext: (storeLocationId: string) =>
    apiClient.get<CheckoutFinancialContext>(`/cash-financial/checkout-context/${storeLocationId}`, { activity: 'user' }),
  resolveIdentifier: (value: string, kind?: string) =>
    apiClient.get<ProductSaleResolution>(`/sales/resolve-identifier?${queryString({ value, kind })}`, { activity: 'user' }),
  products: (params: { storeLocationId: string; page?: number; pageSize?: number; search?: string; productId?: string }) =>
    apiClient.get<PosProductPage>(`/sales/pos/products?${queryString(params)}`, { activity: 'user' }),
  checkout: (request: CheckoutRequest) =>
    apiClient.post<import('../types/sales.types').SaleCheckoutResponse>('/sales/checkout', request, { activity: 'user' }),
  list: (params: { page: number; pageSize: number; search?: string }) =>
    apiClient.get<SalesPage>(`/sales?${queryString(params)}`, { activity: 'background' }),
  legacyList: (params: { page: number; pageSize: number; search?: string; kind?: string; from?: string; to?: string; customerSearch?: string }) =>
    apiClient.get<LegacySalesPage>(`/sales/legacy?${queryString(params)}`, { activity: 'background' }),
  legacyDetail: (id: string) => apiClient.get<LegacySalesDetail>(`/sales/legacy/${id}`, { activity: 'background' }),
  detail: (saleId: string) =>
    apiClient.get<SaleDetailResponse>(`/sales/${saleId}`, { activity: 'background' }),
  returnEligibility: (saleId: string) =>
    apiClient.get<ReturnEligibilityResponse>(`/sales/${saleId}/return-eligibility`, { activity: 'user' }),
  createReturn: (request: CreateSalesReturnRequest) =>
    apiClient.post<{ id: string; documentNumber: number }>('/sales/returns', request, { activity: 'user' }),
  printAttempt: (saleId: string, outcome: string, clientReference?: string) =>
    apiClient.post(`/sales/${saleId}/print-attempts`, { outcome, clientReference }, { activity: 'user' }),
}
