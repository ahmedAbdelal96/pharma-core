import { apiClient } from '@/common/api/api-client'
import type { PlatformStatusResponse } from '../types/platform.types'

export const platformApi = {
  getStatus: () => apiClient.get<PlatformStatusResponse>('/platform/status', { activity: 'background' }),
}
