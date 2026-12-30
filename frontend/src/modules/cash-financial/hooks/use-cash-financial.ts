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

export function useLegacyFinancialEvidence(params: { search?: string; sourceTable?: string; customerId?: string; supplierId?: string; fromDate?: string; toDate?: string; page?: number; pageSize?: number }) {
  return useQuery({ queryKey: ['cash-financial', 'legacy-evidence', params], queryFn: () => cashFinancialApi.legacyEvidence(params), retry: false })
}

export function useLegacyFinancialEvidenceDetail(id: string | null) {
  return useQuery({ queryKey: ['cash-financial', 'legacy-evidence-detail', id], queryFn: () => cashFinancialApi.legacyEvidenceDetail(id!), enabled: Boolean(id), retry: false })
}

export function useReviewLegacyFinancialEvidence() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, reviewNote }: { id: string; reviewNote: string }) => cashFinancialApi.reviewLegacyEvidence(id, { reviewNote }),
    onSuccess: (_detail, variables) => {
      void queryClient.invalidateQueries({ queryKey: ['cash-financial', 'legacy-evidence'] })
      void queryClient.invalidateQueries({ queryKey: ['cash-financial', 'legacy-evidence-detail', variables.id] })
    },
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

export const customerBalanceKey = (customerId?: string) => ['cash-financial', 'customer-balance', customerId] as const

export function useCustomerBalance(customerId?: string, enabled = true) {
  return useQuery({
    queryKey: customerBalanceKey(customerId),
    queryFn: () => cashFinancialApi.customerBalance(customerId!),
    enabled: Boolean(customerId) && enabled,
    retry: false,
  })
}
