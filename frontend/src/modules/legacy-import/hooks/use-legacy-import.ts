import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { legacyImportApi } from '../services/legacy-import.api'
import type { LegacyBackup } from '../types/legacy-import.types'

export const legacyImportKeys = {
  backups: ['legacy-import', 'backups'] as const,
  latest: ['legacy-import', 'latest'] as const,
  workflow: ['legacy-import', 'workflow'] as const,
  changes: (runId: string, page: number) => ['legacy-import', 'changes', runId, page] as const,
  productReadiness: (runId: string, page: number, status: string) => ['legacy-import', 'product-readiness', runId, page, status] as const,
}

export function useLegacyProductArchiveHistory(productId: string | undefined, page: number, pageSize: number, enabled = true) {
  return useQuery({ queryKey: ['legacy-import', 'product-archive-history', productId, page, pageSize], queryFn: () => legacyImportApi.productArchiveHistory(productId!, page, pageSize), enabled: Boolean(productId) && enabled, retry: false })
}

export function useLegacyBackups() {
  return useQuery({ queryKey: legacyImportKeys.backups, queryFn: legacyImportApi.backups, retry: false })
}

export function useLatestLegacyImport() {
  return useQuery({ queryKey: legacyImportKeys.latest, queryFn: legacyImportApi.latest, retry: false })
}

export function useLegacyRefreshMode() {
  return useQuery({ queryKey: ['legacy-import', 'mode'], queryFn: legacyImportApi.mode, retry: false })
}

export function useUnifiedLegacyRefresh(pollWhileStarting = false) {
  return useQuery({ queryKey: legacyImportKeys.workflow, queryFn: legacyImportApi.latestWorkflow, retry: false, refetchInterval: (query) => query.state.data?.status === 'Running' || pollWhileStarting ? 1500 : false })
}

export function useStartUnifiedLegacyRefresh() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (backupFileName: string) => legacyImportApi.startWorkflow(backupFileName), onSuccess: (data) => { queryClient.setQueryData(legacyImportKeys.workflow, data); void queryClient.invalidateQueries({ queryKey: legacyImportKeys.latest }) } })
}

export function useRetryUnifiedLegacyRefresh() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (executionId: string) => legacyImportApi.retryWorkflow(executionId), onSuccess: (data) => { queryClient.setQueryData(legacyImportKeys.workflow, data); void queryClient.invalidateQueries({ queryKey: legacyImportKeys.latest }) } })
}

export function useLegacyImportChanges(runId: string | undefined, page: number) {
  return useQuery({ queryKey: runId ? legacyImportKeys.changes(runId, page) : ['legacy-import', 'changes', 'empty'], queryFn: () => legacyImportApi.changes(runId!, page, 25), enabled: Boolean(runId), retry: false })
}

export function useLegacyProductReadiness(runId: string | undefined, page: number, status: string) {
  return useQuery({ queryKey: runId ? legacyImportKeys.productReadiness(runId, page, status) : ['legacy-import', 'product-readiness', 'empty'], queryFn: () => legacyImportApi.productReadiness(runId!, page, 25, status), enabled: Boolean(runId), retry: false })
}

export function useRefreshLegacyImport() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (backupFileName: string) => legacyImportApi.refresh(backupFileName), onSuccess: (data) => { queryClient.setQueryData(legacyImportKeys.latest, data); void queryClient.invalidateQueries({ queryKey: legacyImportKeys.backups }); void queryClient.invalidateQueries({ queryKey: ['legacy-import', 'changes', data.id] }) } })
}

export function useUploadLegacyImport() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (file: File) => legacyImportApi.upload(file), onSuccess: (data) => { void queryClient.invalidateQueries({ queryKey: legacyImportKeys.backups }); queryClient.setQueryData(legacyImportKeys.backups, (items: readonly LegacyBackup[] | undefined) => [data, ...(items ?? [])]) } })
}

export function usePromoteLegacyProducts() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (runId: string) => legacyImportApi.promoteProducts(runId), onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ['products'] }); void queryClient.invalidateQueries({ queryKey: legacyImportKeys.latest }) } })
}

export function useLegacyInventoryPreview(runId: string | undefined) {
  return useQuery({ queryKey: ['legacy-import', 'inventory', runId], queryFn: () => legacyImportApi.inventoryPreview(runId!), enabled: Boolean(runId), retry: false })
}

export function useLegacyBusinessPreview(runId: string | undefined) {
  return useQuery({ queryKey: ['legacy-import', 'business', runId], queryFn: () => legacyImportApi.businessPreview(runId!), enabled: Boolean(runId), retry: false })
}

export function useImportLegacyBusiness() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (runId: string) => legacyImportApi.importBusiness(runId), onSuccess: (data) => { queryClient.setQueryData(['legacy-import', 'business', data.runId], data); void queryClient.invalidateQueries({ queryKey: ['customers'] }); void queryClient.invalidateQueries({ queryKey: ['suppliers'] }) } })
}

export function useImportLegacyInventory() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (runId: string) => legacyImportApi.importInventory(runId), onSuccess: (data) => { queryClient.setQueryData(['legacy-import', 'inventory', data.runId], data); void queryClient.invalidateQueries({ queryKey: ['inventory'] }); void queryClient.invalidateQueries({ queryKey: ['products'] }) } })
}
