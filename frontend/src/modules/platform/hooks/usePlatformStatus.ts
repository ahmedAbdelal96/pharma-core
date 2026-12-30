import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { platformApi } from '../services/platform.api'
import type { PlatformLogsQuery } from '../services/platform.api'

export function usePlatformStatus() {
  return useQuery({ queryKey: ['platform', 'status'], queryFn: platformApi.getStatus })
}

export function usePharmacyTime() {
  return useQuery({ queryKey: ['platform', 'business-time'], queryFn: platformApi.getBusinessTime, staleTime: 60_000 })
}

export function usePlatformLogDays() {
  return useQuery({ queryKey: ['platform', 'logs', 'days'], queryFn: platformApi.getLogDays })
}

export function usePlatformLogs(query: PlatformLogsQuery) {
  return useQuery({ queryKey: ['platform', 'logs', query], queryFn: () => platformApi.getLogs(query) })
}

export function useFieldAcceptance() {
  return useQuery({ queryKey: ['platform', 'field-acceptance'], queryFn: platformApi.getFieldAcceptance, retry: false })
}
export function useAttestFieldAcceptance() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: ({ itemCode, request }: { itemCode: string; request: Parameters<typeof platformApi.attestFieldAcceptance>[1] }) => platformApi.attestFieldAcceptance(itemCode, request),
    onSuccess: (data) => client.setQueryData(['platform', 'field-acceptance'], data),
  })
}
