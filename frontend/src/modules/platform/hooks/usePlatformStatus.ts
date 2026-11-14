import { useQuery } from '@tanstack/react-query'
import { platformApi } from '../services/platform.api'

export function usePlatformStatus() {
  return useQuery({ queryKey: ['platform', 'status'], queryFn: platformApi.getStatus })
}
