import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { reportsApi } from '../services/reports.api'
import type { ReportFilters } from '../services/reports.api'
export function useReportDashboard(from?: string, to?: string, bucket?: string) { return useQuery({ queryKey: ['reports', 'dashboard', from, to, bucket], queryFn: () => reportsApi.dashboard(from, to, bucket) }) }
export function useReportEmployees(from: string, to: string, enabled: boolean) { return useQuery({ queryKey: ['reports', 'employees', from, to], queryFn: () => reportsApi.employees(from, to), enabled }) }
export function useReportFinance(enabled: boolean) { return useQuery({ queryKey: ['reports', 'finance'], queryFn: reportsApi.finance, enabled }) }
export function useReportCosting(from: string, to: string, enabled: boolean) { return useQuery({ queryKey: ['reports', 'costing', from, to], queryFn: () => reportsApi.costingSummary(from, to), enabled, staleTime: 15_000 }) }
export function useReportMigration(enabled: boolean) { return useQuery({ queryKey: ['reports', 'migration'], queryFn: reportsApi.migration, enabled }) }
export function useReportInventory(search: string) { return useQuery({ queryKey: ['reports', 'inventory', search], queryFn: () => reportsApi.inventory(search) }) }
export function useReportCatalog() { return useQuery({ queryKey: ['reports', 'catalog'], queryFn: ({ signal }) => reportsApi.catalog(signal), staleTime: 60_000 }) }
export function useReportStores() { return useQuery({ queryKey: ['reports', 'stores'], queryFn: ({ signal }) => reportsApi.stores(signal), staleTime: 60_000 }) }
export function useSalesAnalysis(filters: ReportFilters, enabled = true) { return useQuery({ queryKey: ['reports', 'sales-analysis', filters], queryFn: ({ signal }) => reportsApi.salesAnalysis(filters, signal), enabled, placeholderData: keepPreviousData, staleTime: 15_000 }) }
export function useStockAvailability(filters: ReportFilters, enabled = true) { return useQuery({ queryKey: ['reports', 'stock-availability', filters], queryFn: ({ signal }) => reportsApi.stockAvailability(filters, signal), enabled, placeholderData: keepPreviousData, staleTime: 15_000 }) }
export function useHistoricalSales(filters: ReportFilters, enabled = true) { return useQuery({ queryKey: ['reports', 'historical-sales', filters], queryFn: ({ signal }) => reportsApi.historicalSales(filters, signal), enabled, placeholderData: keepPreviousData, staleTime: 30_000 }) }
export function useSalesGroups(filters: ReportFilters, dimension: string, enabled = true) { return useQuery({ queryKey: ['reports', 'sales-analysis', 'groups', filters, dimension], queryFn: ({ signal }) => reportsApi.salesGroups(filters, dimension, signal), enabled, staleTime: 10_000 }) }
export function useSalesGroupDetails(filters: ReportFilters, dimension: string, groupKey: string, enabled = true) { return useQuery({ queryKey: ['reports', 'sales-analysis', 'group-detail', filters, dimension, groupKey], queryFn: ({ signal }) => reportsApi.salesGroupDetails(filters, dimension, groupKey, signal), enabled, staleTime: 10_000 }) }
export function useStockGroups(filters: ReportFilters, dimension: string, enabled = true) { return useQuery({ queryKey: ['reports', 'stock-availability', 'groups', filters, dimension], queryFn: ({ signal }) => reportsApi.stockGroups(filters, dimension, signal), enabled, staleTime: 10_000 }) }
export function useStockGroupDetails(filters: ReportFilters, dimension: string, groupKey: string, enabled = true) { return useQuery({ queryKey: ['reports', 'stock-availability', 'group-detail', filters, dimension, groupKey], queryFn: ({ signal }) => reportsApi.stockGroupDetails(filters, dimension, groupKey, signal), enabled, staleTime: 10_000 }) }
export function useHistoricalGroups(filters: ReportFilters, dimension: string, actorRole: string | undefined, enabled = true) { return useQuery({ queryKey: ['reports', 'historical-sales', 'groups', filters, dimension, actorRole], queryFn: ({ signal }) => reportsApi.historicalGroups(filters, dimension, actorRole, signal), enabled, staleTime: 10_000 }) }
export function useHistoricalGroupDetails(filters: ReportFilters, dimension: string, groupKey: string, actorRole: string | undefined, enabled = true) { return useQuery({ queryKey: ['reports', 'historical-sales', 'group-detail', filters, dimension, groupKey, actorRole], queryFn: ({ signal }) => reportsApi.historicalGroupDetails(filters, dimension, groupKey, actorRole, signal), enabled, staleTime: 10_000 }) }
export function useHistoricalSalesCoverage() { return useQuery({ queryKey: ['reports', 'historical-sales', 'coverage'], queryFn: ({ signal }) => reportsApi.historicalSalesCoverage(signal), staleTime: 5 * 60_000 }) }
export function useReportPreferences() { return useQuery({ queryKey: ['reports', 'preferences'], queryFn: ({ signal }) => reportsApi.preferences(signal), staleTime: 0 }) }
export function useUpdateReportPreferences() {
  const client = useQueryClient()
  return useMutation({ mutationFn: reportsApi.updatePreferences, onSuccess: value => { client.setQueryData(['reports', 'preferences'], value) } })
}
