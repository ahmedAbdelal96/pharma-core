import { useQuery } from '@tanstack/react-query'
import { reportsApi } from '../services/reports.api'
export function useReportDashboard(from?: string, to?: string, bucket?: string) { return useQuery({ queryKey: ['reports', 'dashboard', from, to, bucket], queryFn: () => reportsApi.dashboard(from, to, bucket) }) }
export function useReportEmployees(from: string, to: string, enabled: boolean) { return useQuery({ queryKey: ['reports', 'employees', from, to], queryFn: () => reportsApi.employees(from, to), enabled }) }
export function useReportFinance(enabled: boolean) { return useQuery({ queryKey: ['reports', 'finance'], queryFn: reportsApi.finance, enabled }) }
export function useReportMigration(enabled: boolean) { return useQuery({ queryKey: ['reports', 'migration'], queryFn: reportsApi.migration, enabled }) }
export function useReportInventory(search: string) { return useQuery({ queryKey: ['reports', 'inventory', search], queryFn: () => reportsApi.inventory(search) }) }
