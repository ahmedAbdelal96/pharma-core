import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { legacyImportApi } from '../services/legacy-import.api'

export const legacyImportKeys = {
  backups: ['legacy-import', 'backups'] as const,
  latest: ['legacy-import', 'latest'] as const,
  changes: (runId: string, page: number) => ['legacy-import', 'changes', runId, page] as const,
}

export function useLegacyBackups() {
  return useQuery({ queryKey: legacyImportKeys.backups, queryFn: legacyImportApi.backups, retry: false })
}

export function useLatestLegacyImport() {
  return useQuery({ queryKey: legacyImportKeys.latest, queryFn: legacyImportApi.latest, retry: false })
}

export function useLegacyImportChanges(runId: string | undefined, page: number) {
  return useQuery({ queryKey: runId ? legacyImportKeys.changes(runId, page) : ['legacy-import', 'changes', 'empty'], queryFn: () => legacyImportApi.changes(runId!, page, 25), enabled: Boolean(runId), retry: false })
}

export function useRefreshLegacyImport() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (backupFileName: string) => legacyImportApi.refresh(backupFileName), onSuccess: (data) => { queryClient.setQueryData(legacyImportKeys.latest, data); void queryClient.invalidateQueries({ queryKey: legacyImportKeys.backups }); void queryClient.invalidateQueries({ queryKey: ['legacy-import', 'changes', data.id] }) } })
}
