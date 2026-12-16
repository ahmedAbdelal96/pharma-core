import { apiClient } from '@/common/api/api-client'
import type { HistoricalSales, ReportDashboard, ReportDefinition, ReportEmployeePerformance, ReportFinancialSummary, ReportMigrationSummary, ReportStockRow, ReportStoreOption, SalesAnalysis, StockAvailability } from '../types/reports.types'
export interface ReportFilters { from?: string; to?: string; search?: string; storeId?: string; customerId?: string; productId?: string; sourceTable?: string; insertedFrom?: string; insertedTo?: string; status?: string; expiringAfter?: string; expiringBefore?: string; sortBy?: string; sortDirection?: 'asc' | 'desc'; page?: number; pageSize?: number }
const query = (input: object) => new URLSearchParams(Object.entries(input).filter(([, v]) => v !== undefined && v !== null && v !== '').map(([k, v]) => [k, String(v)])).toString()
export const reportsApi = {
  catalog: (signal?: AbortSignal) => apiClient.get<ReportDefinition[]>('/reports/catalog', { signal }),
  stores: (signal?: AbortSignal) => apiClient.get<ReportStoreOption[]>('/reports/stores', { signal }),
  dashboard: (from?: string, to?: string, bucket?: string) => apiClient.get<ReportDashboard>(`/reports/dashboard?${query({ from, to, bucket })}`),
  employees: (from?: string, to?: string) => apiClient.get<ReportEmployeePerformance[]>(`/reports/employees?${query({ from, to })}`),
  finance: () => apiClient.get<ReportFinancialSummary>('/reports/financial-summary'),
  migration: () => apiClient.get<ReportMigrationSummary>('/reports/migration-summary'),
  inventory: (search?: string) => apiClient.get<ReportStockRow[]>(`/reports/inventory?${query({ search, limit: 50 })}`),
  exportSales: (from: string, to: string) => apiClient.download(`/reports/sales/export.csv?${query({ from, to })}`, { activity: 'user' }),
  salesAnalysis: (filters: ReportFilters, signal?: AbortSignal) => apiClient.get<SalesAnalysis>(`/reports/sales-analysis?${query(filters)}`, { signal }),
  stockAvailability: (filters: ReportFilters, signal?: AbortSignal) => apiClient.get<StockAvailability>(`/reports/stock-availability?${query(filters)}`, { signal }),
  historicalSales: (filters: ReportFilters, signal?: AbortSignal) => apiClient.get<HistoricalSales>(`/reports/historical-sales?${query(filters)}`, { signal }),
  exportSalesAnalysis: (filters: ReportFilters) => apiClient.download(`/reports/sales-analysis/export.csv?${query({ ...filters, page: 1, pageSize: 100 })}`, { activity: 'user' }),
  exportStock: (filters: ReportFilters) => apiClient.download(`/reports/stock-availability/export.csv?${query({ ...filters, page: 1, pageSize: 100 })}`, { activity: 'user' }),
  exportHistoricalSales: (filters: ReportFilters) => apiClient.download(`/reports/historical-sales/export.csv?${query({ ...filters, page: 1, pageSize: 100 })}`, { activity: 'user' }),
}
