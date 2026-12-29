import { apiClient } from '@/common/api/api-client'
import type { BackendPagedResult } from '@/common/types/grid.types'
import type { PackagingConversionResult, PackagingHistoryItem, ProductPackagingDefinition, UnitDefinition } from '../types/packaging.types'

export interface PackagingLevelInput {
  levelOrder: number
  unitDefinitionId: string
  unitsPerReferenceUnit: string
  sellable: boolean
  purchasable: boolean
}

const queryString = (params: Record<string, string | number | undefined>) => new URLSearchParams(Object.entries(params).filter(([, value]) => value !== undefined && value !== '').map(([key, value]) => [key, String(value)])).toString()

export const packagingApi = {
  units: (params: { page: number; pageSize: number; search?: string; lifecycle?: 'Active' | 'Inactive' }) => apiClient.get<BackendPagedResult<UnitDefinition>>(`/products/units?${queryString(params)}`, { activity: 'background' }),
  createUnit: (request: { nameAr: string; nameEn?: string | null; code?: string | null }) => apiClient.post<UnitDefinition>('/products/units', request, { activity: 'user' }),
  updateUnit: (id: string, request: { nameAr: string; nameEn?: string | null; reactivate: boolean; concurrencyToken: number }) => apiClient.put<UnitDefinition>(`/products/units/${id}`, request, { activity: 'user' }),
  deactivateUnit: (id: string, concurrencyToken: number) => apiClient.delete<UnitDefinition>(`/products/units/${id}?concurrencyToken=${concurrencyToken}`, { activity: 'user' }),
  definition: (productId: string, definitionId?: string) => apiClient.get<ProductPackagingDefinition>(`/products/${productId}/packaging?${queryString({ definitionId })}`, { activity: 'background' }),
  history: (productId: string, page = 1, pageSize = 25) => apiClient.get<BackendPagedResult<PackagingHistoryItem>>(`/products/${productId}/packaging/history?${queryString({ page, pageSize })}`, { activity: 'background' }),
  createDraft: (productId: string, request: { levels: PackagingLevelInput[]; reason?: string }) => apiClient.post<ProductPackagingDefinition>(`/products/${productId}/packaging`, request, { activity: 'user' }),
  approve: (productId: string, definitionId: string, request: { concurrencyToken: number; reason: string }) => apiClient.post<ProductPackagingDefinition>(`/products/${productId}/packaging/${definitionId}/approve`, request, { activity: 'user' }),
  preview: (productId: string, request: { definitionId?: string; fromLevel: number; toLevel: number; quantity: string }) => apiClient.post<PackagingConversionResult>(`/products/${productId}/packaging/preview`, request, { activity: 'user' }),
}
