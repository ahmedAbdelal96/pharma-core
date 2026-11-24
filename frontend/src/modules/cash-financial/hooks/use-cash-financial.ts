import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { cashFinancialApi } from '../services/cash-financial.api'
import type { CreateFinancialAccountRequest, UpdateFinancialAccountRequest } from '../types/cash-financial.types'

export function useFinancialAccounts(params?: { storeLocationId?: string; page?: number; pageSize?: number }) {
  return useQuery({
    queryKey: ['cash-financial', 'accounts', params],
    queryFn: () => cashFinancialApi.accounts(params),
  })
}

export function useAccountMovements(params?: { accountId?: string; page?: number; pageSize?: number }) {
  return useQuery({
    queryKey: ['cash-financial', 'movements', params],
    queryFn: () => cashFinancialApi.movements(params),
    enabled: Boolean(params?.accountId),
  })
}

export function useCreateFinancialAccount() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateFinancialAccountRequest) => cashFinancialApi.createAccount(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] })
      void queryClient.invalidateQueries({ queryKey: ['cash-financial', 'checkout-context'] })
    },
  })
}

export function useUpdateFinancialAccount() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ accountId, request }: { accountId: string; request: UpdateFinancialAccountRequest }) =>
      cashFinancialApi.updateAccount(accountId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] })
      void queryClient.invalidateQueries({ queryKey: ['cash-financial', 'checkout-context'] })
    },
  })
}
