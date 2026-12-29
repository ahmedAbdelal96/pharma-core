import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { packagingApi, type PackagingLevelInput } from '../services/packaging.api'

export const packagingKeys = {
  all: ['product-packaging'] as const,
  units: (params: Record<string, unknown>) => ['product-packaging', 'units', params] as const,
  definition: (productId?: string, definitionId?: string) => ['product-packaging', 'definition', productId, definitionId] as const,
  history: (productId?: string, page = 1, pageSize = 25) => ['product-packaging', 'history', productId, page, pageSize] as const,
}

export function usePackagingUnits(search = '') {
  return useQuery({ queryKey: packagingKeys.units({ search, lifecycle: 'Active' }), queryFn: () => packagingApi.units({ page: 1, pageSize: 100, search, lifecycle: 'Active' }), placeholderData: (previous) => previous })
}

export function useUnitDefinitions(params: { page: number; pageSize: number; search: string; lifecycle?: 'Active' | 'Inactive' }) {
  return useQuery({ queryKey: packagingKeys.units(params), queryFn: () => packagingApi.units(params) })
}

export function usePackagingDefinition(productId?: string, definitionId?: string) {
  return useQuery({ queryKey: packagingKeys.definition(productId, definitionId), queryFn: () => packagingApi.definition(productId!, definitionId), enabled: Boolean(productId) })
}

export function usePackagingHistory(productId?: string, page = 1, pageSize = 25) {
  return useQuery({ queryKey: packagingKeys.history(productId, page, pageSize), queryFn: () => packagingApi.history(productId!, page, pageSize), enabled: Boolean(productId) })
}

function usePackagingMutation<T, TResult>(mutationFn: (request: T) => Promise<TResult>) {
  const client = useQueryClient()
  return useMutation({ mutationFn, onSuccess: () => client.invalidateQueries({ queryKey: packagingKeys.all }) })
}

export function useCreateUnit() { return usePackagingMutation((request: { nameAr: string; nameEn?: string | null; code?: string | null }) => packagingApi.createUnit(request)) }
export function useUpdateUnit() { return usePackagingMutation(({ id, request }: { id: string; request: { nameAr: string; nameEn?: string | null; reactivate: boolean; concurrencyToken: number } }) => packagingApi.updateUnit(id, request)) }
export function useDeactivateUnit() { return usePackagingMutation(({ id, concurrencyToken }: { id: string; concurrencyToken: number }) => packagingApi.deactivateUnit(id, concurrencyToken)) }
export function useCreatePackagingDraft() { return usePackagingMutation(({ productId, request }: { productId: string; request: { levels: PackagingLevelInput[]; reason?: string } }) => packagingApi.createDraft(productId, request)) }
export function useApprovePackaging() { return usePackagingMutation(({ productId, definitionId, request }: { productId: string; definitionId: string; request: { concurrencyToken: number; reason: string } }) => packagingApi.approve(productId, definitionId, request)) }
export function usePreviewPackaging() { return useMutation({ mutationFn: ({ productId, request }: { productId: string; request: { definitionId?: string; fromLevel: number; toLevel: number; quantity: string } }) => packagingApi.preview(productId, request) }) }
