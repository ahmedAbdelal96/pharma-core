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
  CompleteHeldSaleRequest,
  HeldSaleRequest,
  PosAlternativesResponse,
  SaleCheckoutResponse,
} from '../types/sales.types'
import {
  normalizeCustomerBalance,
  normalizeHeldSale,
  normalizeHeldSales,
  normalizeReturnSearch,
} from '../utils/sales-workflow'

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
  alternatives: (productId: string, storeLocationId: string) => apiClient.get<PosAlternativesResponse>(`/sales/pos/products/${productId}/alternatives?${queryString({ storeLocationId })}`, { activity: 'user' }),
  checkout: (request: CheckoutRequest) =>
    apiClient.post<SaleCheckoutResponse>('/sales/checkout', request, { activity: 'user' }),
  customerBalance: async (customerId: string) =>
    normalizeCustomerBalance(await apiClient.get<unknown>(`/cash-financial/customers/${customerId}/balance`, { activity: 'user' })),
  heldSales: async () =>
    normalizeHeldSales(await apiClient.get<unknown>('/sales/held', { activity: 'background' })),
  heldSale: async (id: string) => {
    const held = normalizeHeldSale(await apiClient.get<unknown>(`/sales/held/${id}`, { activity: 'user' }))
    if (!held) throw new Error('الفاتورة المعلقة اللي رجعت من الخادم ناقصة بيانات.')
    return held
  },
  createHeldSale: async (request: HeldSaleRequest) =>
    normalizeHeldSale(await apiClient.post<unknown>('/sales/held', request, { activity: 'user' })),
  updateHeldSale: async (id: string, request: HeldSaleRequest) =>
    normalizeHeldSale(await apiClient.put<unknown>(`/sales/held/${id}`, request, { activity: 'user' })),
  cancelHeldSale: (id: string) =>
    apiClient.delete<unknown>(`/sales/held/${id}`, { activity: 'user' }),
  completeHeldSale: (id: string, request: CompleteHeldSaleRequest) =>
    apiClient.post<SaleCheckoutResponse>(`/sales/held/${id}/complete`, request, { activity: 'user' }),
  returnSearch: async (search: string) =>
    normalizeReturnSearch(await apiClient.get<unknown>(`/sales/returns/search?${queryString({ search })}`, { activity: 'user' })),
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
