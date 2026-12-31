import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { reportsApi } from '../services/reports.api'
import type { OwnerDashboardParams } from '../types/owner-dashboard.types'

export function useOwnerDashboard(params: OwnerDashboardParams) {
  return useQuery({
    queryKey: ['reports', 'owner-dashboard', params],
    queryFn: ({ signal }) => reportsApi.ownerDashboard(params, signal),
    placeholderData: keepPreviousData,
    staleTime: 15_000,
  })
}
