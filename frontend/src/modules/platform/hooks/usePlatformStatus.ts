import { useQuery } from '@tanstack/react-query'
import { platformApi } from '../services/platform.api'
import type { PlatformLogsQuery } from '../services/platform.api'

export function usePlatformStatus() {
  return useQuery({ queryKey: ['platform', 'status'], queryFn: platformApi.getStatus })
}

export function usePlatformLogDays() {
  return useQuery({ queryKey: ['platform', 'logs', 'days'], queryFn: platformApi.getLogDays })
}

export function usePlatformLogs(query: PlatformLogsQuery) {
  return useQuery({ queryKey: ['platform', 'logs', query], queryFn: () => platformApi.getLogs(query) })
}
