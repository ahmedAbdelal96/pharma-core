import { apiClient } from '@/common/api/api-client'
import type { LegacyBackup, LegacyBusinessImportResult, LegacyImportRun, LegacyOpeningStockImportResult, LegacyProductArchiveHistory, LegacyProductPromotion, PagedLegacyImportChanges, PagedLegacyProductReadiness, LegacyRefreshMode, UnifiedLegacyRefresh } from '../types/legacy-import.types'

export const legacyImportApi = {
  backups: () => apiClient.get<readonly LegacyBackup[]>('/legacy-import/backups', { activity: 'background' }),
  mode: () => apiClient.get<LegacyRefreshMode>('/legacy-import/mode', { activity: 'background' }),
  latestWorkflow: () => apiClient.get<UnifiedLegacyRefresh | null>('/legacy-import/workflows/latest', { activity: 'background' }),
  startWorkflow: (backupFileName: string) => apiClient.post<UnifiedLegacyRefresh>('/legacy-import/workflows', { backupFileName }, { activity: 'user' }),
  retryWorkflow: (executionId: string) => apiClient.post<UnifiedLegacyRefresh>(`/legacy-import/workflows/${executionId}/retry`, {}, { activity: 'user' }),
  upload: (file: File) => { const body = new FormData(); body.append('file', file); return apiClient.post<LegacyBackup>('/legacy-import/upload', body, { activity: 'user' }) },
  refresh: (backupFileName: string) => apiClient.post<LegacyImportRun>('/legacy-import/refresh', { backupFileName }, { activity: 'user' }),
  latest: () => apiClient.get<LegacyImportRun | null>('/legacy-import/runs/latest', { activity: 'background' }),
  changes: (runId: string, page: number, pageSize: number) => apiClient.get<PagedLegacyImportChanges>(`/legacy-import/runs/${runId}/changes?page=${page}&pageSize=${pageSize}`, { activity: 'background' }),
  productReadiness: (runId: string, page: number, pageSize: number, status: string) => apiClient.get<PagedLegacyProductReadiness>(`/legacy-import/runs/${runId}/products/readiness?page=${page}&pageSize=${pageSize}&status=${encodeURIComponent(status)}`, { activity: 'background' }),
  productArchiveHistory: (productId: string, page: number, pageSize: number) => apiClient.get<LegacyProductArchiveHistory>(`/legacy-import/products/${productId}/archive-history?page=${page}&pageSize=${pageSize}`, { activity: 'background' }),
  promoteProducts: (runId: string) => apiClient.post<LegacyProductPromotion>(`/legacy-import/runs/${runId}/products`, {}, { activity: 'user' }),
  inventoryPreview: (runId: string) => apiClient.get<LegacyOpeningStockImportResult>(`/legacy-import/runs/${runId}/inventory`, { activity: 'background' }),
  importInventory: (runId: string) => apiClient.post<LegacyOpeningStockImportResult>(`/legacy-import/runs/${runId}/inventory`, {}, { activity: 'user' }),
  businessPreview: (runId: string) => apiClient.get<LegacyBusinessImportResult>(`/legacy-import/runs/${runId}/business`, { activity: 'background' }),
  importBusiness: (runId: string) => apiClient.post<LegacyBusinessImportResult>(`/legacy-import/runs/${runId}/business`, {}, { activity: 'user' }),
}
