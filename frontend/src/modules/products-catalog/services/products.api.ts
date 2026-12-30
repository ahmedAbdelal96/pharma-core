import { apiClient } from '@/common/api/api-client'
import type { DuplicateProductCandidate, PagedResult, ProductHistoryEvent, ProductIdentifierResolution, ProductListItem, ProductRequest, ProductResponse, ProductSalePrice, QuickProductRequest, QuickProductResponse, UpdateProductRequest } from '../types/products.types'

const queryString = (params: Record<string, string | number | undefined>) => new URLSearchParams(Object.entries(params).filter(([, value]) => value !== undefined && value !== '').map(([key, value]) => [key, String(value)])).toString()

export const productsApi = {
  list: (params: { page: number; pageSize: number; search?: string; lifecycle?: string; identifierKind?: string }, activity: 'user' | 'background' = 'background') => apiClient.get<PagedResult<ProductListItem>>(`/products?${queryString(params)}`, { activity }),
  get: (id: string) => apiClient.get<ProductResponse>(`/products/${id}`, { activity: 'background' }),
  create: (request: ProductRequest) => apiClient.post<ProductResponse>('/products', request, { activity: 'user' }),
  quickCreate: (request: QuickProductRequest) => apiClient.post<QuickProductResponse>('/products/quick', request, { activity: 'user' }),
  update: (id: string, request: UpdateProductRequest) => apiClient.put<ProductResponse>(`/products/${id}`, request, { activity: 'user' }),
  retire: (id: string, concurrencyToken: number, reason: string) => apiClient.post<ProductResponse>(`/products/${id}/retire`, { concurrencyToken, reason }, { activity: 'user' }),
  restore: (id: string, concurrencyToken: number, reason: string) => apiClient.post<ProductResponse>(`/products/${id}/restore`, { concurrencyToken, reason }, { activity: 'user' }),
  activate: (id: string, concurrencyToken: number, reason: string) => apiClient.post<ProductResponse>(`/products/${id}/activate`, { concurrencyToken, reason }, { activity: 'user' }),
  resolve: (value: string, kind?: string) => apiClient.get<ProductIdentifierResolution>(`/products/resolve?${queryString({ value, kind })}`, { activity: 'user' }),
  duplicates: (nameAr?: string, nameEn?: string, excludeId?: string) => apiClient.get<DuplicateProductCandidate[]>(`/products/duplicates?${queryString({ nameAr, nameEn, excludeId })}`, { activity: 'user' }),
  history: (id: string, page = 1, pageSize = 25) => apiClient.get<PagedResult<ProductHistoryEvent>>(`/products/${id}/history?page=${page}&pageSize=${pageSize}`, { activity: 'background' }),
  prices: (id: string) => apiClient.get<ProductSalePrice[]>(`/products/${id}/prices`, { activity: 'background' }),
  createPrice: (id: string, request: { unitDefinitionId: string; priceText: string; priceKind?: 'Derived' | 'Manual'; baseUnitDefinitionId?: string | null; currency?: string }) => apiClient.post<ProductSalePrice>(`/products/${id}/prices`, request, { activity: 'user' }),
}
