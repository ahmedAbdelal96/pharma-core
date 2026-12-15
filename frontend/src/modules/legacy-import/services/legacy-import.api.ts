import { apiClient } from '@/common/api/api-client'
import type { LegacyBackup, LegacyImportRun, LegacyProductPromotion, PagedLegacyImportChanges } from '../types/legacy-import.types'

export const legacyImportApi = {
  backups: () => apiClient.get<readonly LegacyBackup[]>('/legacy-import/backups', { activity: 'background' }),
  upload: (file: File) => { const body = new FormData(); body.append('file', file); return apiClient.post<LegacyBackup>('/legacy-import/upload', body, { activity: 'user' }) },
  refresh: (backupFileName: string) => apiClient.post<LegacyImportRun>('/legacy-import/refresh', { backupFileName }, { activity: 'user' }),
  latest: () => apiClient.get<LegacyImportRun>('/legacy-import/runs/latest', { activity: 'background' }),
  changes: (runId: string, page: number, pageSize: number) => apiClient.get<PagedLegacyImportChanges>(`/legacy-import/runs/${runId}/changes?page=${page}&pageSize=${pageSize}`, { activity: 'background' }),
  promoteProducts: (runId: string) => apiClient.post<LegacyProductPromotion>(`/legacy-import/runs/${runId}/products`, {}, { activity: 'user' }),
}
