import { apiClient } from '@/common/api/api-client'
import type { CreateCustomerRequest, Customer, CustomerCollectionRequest, CustomerPage, CustomerReceivablePage, UpdateCustomerRequest } from '../types/customers.types'
const qs = (params: Record<string, string | number | boolean | null | undefined>) => new URLSearchParams(Object.entries(params).filter(([, value]) => value !== undefined && value !== null && value !== '').map(([key, value]) => [key, String(value)])).toString()
export const customersApi = {
  list: (params: { page: number; pageSize: number; search?: string; activeOnly?: boolean; includeInactive?: boolean }) => apiClient.get<CustomerPage>(`/customers?${qs(params)}`),
  get: (id: string) => apiClient.get<Customer>(`/customers/${id}`),
  create: (request: CreateCustomerRequest) => apiClient.post<Customer>('/customers', request),
  update: (id: string, request: UpdateCustomerRequest) => apiClient.put<Customer>(`/customers/${id}`, { ...request, clearCreditLimit: request.clearCreditLimit ?? request.creditLimitText === null }),
  bulkLifecycle: (request: { customerIds: string[]; isActive: boolean; reason: string }) => apiClient.post<{ changedCount: number }>('/customers/bulk-lifecycle', request),
  receivables: (id: string, page = 1, pageSize = 25) => apiClient.get<CustomerReceivablePage>(`/cash-financial/customers/${id}/receivables?page=${page}&pageSize=${pageSize}`),
  collect: (request: CustomerCollectionRequest) => apiClient.post('/cash-financial/collections', request),
}
