import { apiClient } from '@/common/api/api-client'
import type { FieldAcceptanceAttestationRequest, FieldAcceptanceResponse, PlatformBusinessTime, PlatformLogDay, PlatformLogsResponse, PlatformStatusResponse } from '../types/platform.types'

export type PlatformLogsQuery = {
  date: string
  level?: string
  search?: string
  page: number
  pageSize: number
}

function toQueryString(query: PlatformLogsQuery) {
  const params = new URLSearchParams({ date: query.date, page: String(query.page), pageSize: String(query.pageSize) })
  if (query.level) params.set('level', query.level)
  if (query.search) params.set('search', query.search)
  return params.toString()
}

export const platformApi = {
  getStatus: () => apiClient.get<PlatformStatusResponse>('/platform/status', { activity: 'background' }),
  getBusinessTime: () => apiClient.get<PlatformBusinessTime>('/platform/business-time', { activity: 'background' }),
  getLogDays: () => apiClient.get<PlatformLogDay[]>('/platform/logs/days', { activity: 'background' }),
  getFieldAcceptance: () => apiClient.get<FieldAcceptanceResponse>('/platform/field-acceptance', { activity: 'user' }),
  attestFieldAcceptance: (itemCode: string, request: FieldAcceptanceAttestationRequest) => apiClient.put<FieldAcceptanceResponse>(`/platform/field-acceptance/${encodeURIComponent(itemCode)}`, request, { activity: 'user' }),
  getLogs: (query: PlatformLogsQuery) => apiClient.get<PlatformLogsResponse>(`/platform/logs?${toQueryString(query)}`, { activity: 'background' }),
}
