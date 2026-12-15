import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { salesApi } from '../services/sales.api'
import type { CheckoutRequest, CreateSalesReturnRequest } from '../types/sales.types'

export const salesKeys = {
  all: ['sales'] as const,
  context: () => ['sales', 'pos-context'] as const,
  products: (params: Record<string, unknown>) => ['sales', 'pos-products', params] as const,
  list: (params: Record<string, unknown>) => ['sales', 'list', params] as const,
  detail: (id?: string) => ['sales', 'detail', id] as const,
  eligibility: (id?: string) => ['sales', 'return-eligibility', id] as const,
}

export function usePosContext() {
  return useQuery({
    queryKey: salesKeys.context(),
    queryFn: () => salesApi.context(),
    retry: false,
  })
}

export function usePosProducts(params: { storeLocationId?: string; page: number; pageSize: number; search?: string }) {
  return useQuery({
    queryKey: salesKeys.products(params),
    queryFn: () => salesApi.products({ storeLocationId: params.storeLocationId!, page: params.page, pageSize: params.pageSize, search: params.search }),
    enabled: Boolean(params.storeLocationId),
    placeholderData: (previous) => previous,
  })
}

export function useResolveIdentifier() {
  return useMutation({ mutationFn: ({ value, kind }: { value: string; kind?: string }) => salesApi.resolveIdentifier(value, kind) })
}

export function useCheckout() {
  const client = useQueryClient()
  return useMutation({ mutationFn: (request: CheckoutRequest) => salesApi.checkout(request), onSuccess: () => client.invalidateQueries({ queryKey: salesKeys.all }) })
}
export function useSales(params: { page: number; pageSize: number; search?: string }) {
  return useQuery({ queryKey: salesKeys.list(params), queryFn: () => salesApi.list(params) })
}
export function useLegacySales(params: { page: number; pageSize: number; search?: string; kind?: string; from?: string; to?: string; customerSearch?: string }) {
  return useQuery({ queryKey: ['sales', 'legacy', params], queryFn: () => salesApi.legacyList(params) })
}
export function useLegacySale(id?: string) {
  return useQuery({ queryKey: ['sales', 'legacy-detail', id], queryFn: () => salesApi.legacyDetail(id!), enabled: Boolean(id) })
}
export function useSale(id?: string) {
  return useQuery({ queryKey: salesKeys.detail(id), queryFn: () => salesApi.detail(id!), enabled: Boolean(id) })
}
export function useReturnEligibility(id?: string) {
  return useQuery({ queryKey: salesKeys.eligibility(id), queryFn: () => salesApi.returnEligibility(id!), enabled: Boolean(id) })
}
export function useCreateSalesReturn() {
  const client = useQueryClient()
  return useMutation({ mutationFn: (request: CreateSalesReturnRequest) => salesApi.createReturn(request), onSuccess: () => client.invalidateQueries({ queryKey: salesKeys.all }) })
}
