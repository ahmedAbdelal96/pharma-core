import { apiClient } from '@/common/api/api-client'
import type { OwnerAlertsResponse } from '../types/owner-alerts.types'
export const ownerAlertsApi = { get: () => apiClient.get<OwnerAlertsResponse>('/reports/owner-alerts', { activity: 'user' }) }
