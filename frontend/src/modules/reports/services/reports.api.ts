import { apiClient } from '@/common/api/api-client'
import type { ReportDashboard, ReportEmployeePerformance, ReportFinancialSummary, ReportMigrationSummary, ReportStockRow } from '../types/reports.types'
const query = (input: Record<string, string | number | undefined>) => new URLSearchParams(Object.entries(input).filter(([, v]) => v !== undefined && v !== '').map(([k, v]) => [k, String(v)])).toString()
export const reportsApi = {
  dashboard: (from?: string, to?: string, bucket?: string) => apiClient.get<ReportDashboard>(`/reports/dashboard?${query({ from, to, bucket })}`),
  employees: (from?: string, to?: string) => apiClient.get<ReportEmployeePerformance[]>(`/reports/employees?${query({ from, to })}`),
  finance: () => apiClient.get<ReportFinancialSummary>('/reports/financial-summary'),
  migration: () => apiClient.get<ReportMigrationSummary>('/reports/migration-summary'),
  inventory: (search?: string) => apiClient.get<ReportStockRow[]>(`/reports/inventory?${query({ search, limit: 50 })}`),
  exportSales: (from: string, to: string) => apiClient.download(`/reports/sales/export.csv?${query({ from, to })}`, { activity: 'user' }),
}
