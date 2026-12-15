import { apiClient } from '@/common/api/api-client'
import type { LegacyBackup, LegacyImportRun, LegacyOpeningStockImportResult, LegacyProductPromotion, PagedLegacyImportChanges, PagedLegacyProductReadiness } from '../types/legacy-import.types'

export const legacyImportApi = {
  backups: () => apiClient.get<readonly LegacyBackup[]>('/legacy-import/backups', { activity: 'background' }),
  upload: (file: File) => { const body = new FormData(); body.append('file', file); return apiClient.post<LegacyBackup>('/legacy-import/upload', body, { activity: 'user' }) },
  refresh: (backupFileName: string) => apiClient.post<LegacyImportRun>('/legacy-import/refresh', { backupFileName }, { activity: 'user' }),
  latest: () => apiClient.get<LegacyImportRun>('/legacy-import/runs/latest', { activity: 'background' }),
  changes: (runId: string, page: number, pageSize: number) => apiClient.get<PagedLegacyImportChanges>(`/legacy-import/runs/${runId}/changes?page=${page}&pageSize=${pageSize}`, { activity: 'background' }),
  productReadiness: (runId: string, page: number, pageSize: number, status: string) => apiClient.get<PagedLegacyProductReadiness>(`/legacy-import/runs/${runId}/products/readiness?page=${page}&pageSize=${pageSize}&status=${encodeURIComponent(status)}`, { activity: 'background' }),
  promoteProducts: (runId: string) => apiClient.post<LegacyProductPromotion>(`/legacy-import/runs/${runId}/products`, {}, { activity: 'user' }),
  inventoryPreview: (runId: string) => apiClient.get<LegacyOpeningStockImportResult>(`/legacy-import/runs/${runId}/inventory`, { activity: 'background' }),
  importInventory: (runId: string) => apiClient.post<LegacyOpeningStockImportResult>(`/legacy-import/runs/${runId}/inventory`, {}, { activity: 'user' }),
}
