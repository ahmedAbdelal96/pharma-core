import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { reportsApi } from '../services/reports.api'
import type { ReportFilters } from '../services/reports.api'
export function useReportDashboard(from?: string, to?: string, bucket?: string) { return useQuery({ queryKey: ['reports', 'dashboard', from, to, bucket], queryFn: () => reportsApi.dashboard(from, to, bucket) }) }
export function useReportEmployees(from: string, to: string, enabled: boolean) { return useQuery({ queryKey: ['reports', 'employees', from, to], queryFn: () => reportsApi.employees(from, to), enabled }) }
export function useReportFinance(enabled: boolean) { return useQuery({ queryKey: ['reports', 'finance'], queryFn: reportsApi.finance, enabled }) }
export function useReportMigration(enabled: boolean) { return useQuery({ queryKey: ['reports', 'migration'], queryFn: reportsApi.migration, enabled }) }
export function useReportInventory(search: string) { return useQuery({ queryKey: ['reports', 'inventory', search], queryFn: () => reportsApi.inventory(search) }) }
export function useReportCatalog() { return useQuery({ queryKey: ['reports', 'catalog'], queryFn: ({ signal }) => reportsApi.catalog(signal), staleTime: 60_000 }) }
export function useReportStores() { return useQuery({ queryKey: ['reports', 'stores'], queryFn: ({ signal }) => reportsApi.stores(signal), staleTime: 60_000 }) }
export function useSalesAnalysis(filters: ReportFilters) { return useQuery({ queryKey: ['reports', 'sales-analysis', filters], queryFn: ({ signal }) => reportsApi.salesAnalysis(filters, signal), placeholderData: keepPreviousData, staleTime: 15_000 }) }
export function useStockAvailability(filters: ReportFilters) { return useQuery({ queryKey: ['reports', 'stock-availability', filters], queryFn: ({ signal }) => reportsApi.stockAvailability(filters, signal), placeholderData: keepPreviousData, staleTime: 15_000 }) }
export function useHistoricalSales(filters: ReportFilters, enabled = true) { return useQuery({ queryKey: ['reports', 'historical-sales', filters], queryFn: ({ signal }) => reportsApi.historicalSales(filters, signal), enabled, placeholderData: keepPreviousData, staleTime: 30_000 }) }
export function useHistoricalSalesCoverage() { return useQuery({ queryKey: ['reports', 'historical-sales', 'coverage'], queryFn: ({ signal }) => reportsApi.historicalSalesCoverage(signal), staleTime: 5 * 60_000 }) }
export function useReportPreferences() { return useQuery({ queryKey: ['reports', 'preferences'], queryFn: ({ signal }) => reportsApi.preferences(signal), staleTime: 0 }) }
export function useUpdateReportPreferences() {
  const client = useQueryClient()
  return useMutation({ mutationFn: reportsApi.updatePreferences, onSuccess: value => { client.setQueryData(['reports', 'preferences'], value) } })
}
