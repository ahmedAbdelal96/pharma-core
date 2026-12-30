import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { productsApi } from '../services/products.api'
import type { ProductRequest, QuickProductRequest, UpdateProductRequest } from '../types/products.types'

export const productKeys = {
  all: ['products'] as const,
  list: (params: Record<string, unknown>) => ['products', 'list', params] as const,
  detail: (id?: string) => ['products', 'detail', id] as const,
  history: (id?: string) => ['products', 'history', id] as const,
}

export function useProducts(params: { page: number; pageSize: number; search: string; lifecycle?: string; identifierKind?: string }, activity: 'user' | 'background' = 'background') {
  return useQuery({ queryKey: productKeys.list(params), queryFn: () => productsApi.list(params, activity) })
}

export function useProduct(id?: string) {
  return useQuery({ queryKey: productKeys.detail(id), queryFn: () => productsApi.get(id!), enabled: Boolean(id) })
}

export function useProductHistory(id?: string, enabled = true) {
  return useQuery({ queryKey: productKeys.history(id), queryFn: () => productsApi.history(id!), enabled: Boolean(id) && enabled })
}

export function useProductPrices(id?: string, enabled = true) {
  return useQuery({ queryKey: ['products', 'prices', id], queryFn: () => productsApi.prices(id!), enabled: Boolean(id) && enabled })
}

export function useCreateProductPrice() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: ({ id, request }: { id: string; request: { unitDefinitionId: string; priceText: string; priceKind?: 'Derived' | 'Manual'; baseUnitDefinitionId?: string | null } }) => productsApi.createPrice(id, request), onSuccess: (_result, variables) => queryClient.invalidateQueries({ queryKey: ['products', 'prices', variables.id] }) })
}

export function useDuplicateCandidates(nameAr: string, nameEn: string, excludeId?: string, enabled = false) {
  return useQuery({ queryKey: ['products', 'duplicates', nameAr, nameEn, excludeId], queryFn: () => productsApi.duplicates(nameAr, nameEn, excludeId), enabled })
}

function useProductMutation<T, TResult = unknown>(mutationFn: (value: T) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn, onSuccess: () => queryClient.invalidateQueries({ queryKey: productKeys.all }) })
}

export function useCreateProduct() { return useProductMutation((request: ProductRequest) => productsApi.create(request)) }
export function useUpdateProduct() { return useProductMutation(({ id, request }: { id: string; request: UpdateProductRequest }) => productsApi.update(id, request)) }
export function useRetireProduct() { return useProductMutation(({ id, concurrencyToken, reason }: { id: string; concurrencyToken: number; reason: string }) => productsApi.retire(id, concurrencyToken, reason)) }
export function useRestoreProduct() { return useProductMutation(({ id, concurrencyToken, reason }: { id: string; concurrencyToken: number; reason: string }) => productsApi.restore(id, concurrencyToken, reason)) }
export function useActivateProduct() { return useProductMutation(({ id, concurrencyToken, reason }: { id: string; concurrencyToken: number; reason: string }) => productsApi.activate(id, concurrencyToken, reason)) }
export function useResolveProductIdentifier() { return useMutation({ mutationFn: ({ value, kind }: { value: string; kind?: string }) => productsApi.resolve(value, kind) }) }

export function useQuickCreateProduct() { return useProductMutation((request: QuickProductRequest) => productsApi.quickCreate(request)) }
