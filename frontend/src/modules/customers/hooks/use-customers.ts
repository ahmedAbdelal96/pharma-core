import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { customersApi } from '../services/customers.api'
import type { CreateCustomerRequest, CustomerCollectionRequest, UpdateCustomerRequest } from '../types/customers.types'
export const customerKeys = { all: ['customers'] as const, list: (p: Record<string, unknown>) => ['customers', 'list', p] as const, receivables: (id?: string) => ['customers', 'receivables', id] as const }
export function useCustomers(params: { page: number; pageSize: number; search?: string; activeOnly?: boolean; includeInactive?: boolean }) { return useQuery({ queryKey: customerKeys.list(params), queryFn: () => customersApi.list(params) }) }
export function useCreateCustomer() { const client = useQueryClient(); return useMutation({ mutationFn: (request: CreateCustomerRequest) => customersApi.create(request), onSuccess: () => client.invalidateQueries({ queryKey: customerKeys.all }) }) }
export function useUpdateCustomer() { const client = useQueryClient(); return useMutation({ mutationFn: ({ id, request }: { id: string; request: UpdateCustomerRequest }) => customersApi.update(id, request), onSuccess: () => client.invalidateQueries({ queryKey: customerKeys.all }) }) }
export function useCustomerReceivables(id?: string, page = 1) { return useQuery({ queryKey: [...customerKeys.receivables(id), page], queryFn: () => customersApi.receivables(id!, page), enabled: Boolean(id) }) }

export function useCollectFromCustomer() { const client = useQueryClient(); return useMutation({ mutationFn: (request: CustomerCollectionRequest) => customersApi.collect(request), onSuccess: (_result, request) => { void client.invalidateQueries({ queryKey: customerKeys.all }); void client.invalidateQueries({ queryKey: ['cash-financial', 'customer-balance', request.customerId] }); void client.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] }) } }) }
