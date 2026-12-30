import { useQuery } from '@tanstack/react-query'
import { ownerAlertsApi } from '../services/owner-alerts.api'
export function useOwnerAlerts() { return useQuery({ queryKey: ['reports','owner-alerts'], queryFn: ownerAlertsApi.get, retry:false, staleTime:30_000 }) }
