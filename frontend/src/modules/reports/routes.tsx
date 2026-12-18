import type { ReactNode } from 'react'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const ReportsCenterPage = lazyRoutePage(() => import('./pages/ReportsCenterPage').then((module) => ({ default: module.ReportsCenterPage })))
const ReportsDashboardPage = lazyRoutePage(() => import('./pages/ReportsDashboardPage').then((module) => ({ default: module.ReportsDashboardPage })))
const SalesAnalysisPage = lazyRoutePage(() => import('./pages/SalesAnalysisPage').then((module) => ({ default: module.SalesAnalysisPage })))
const StockAvailabilityPage = lazyRoutePage(() => import('./pages/StockAvailabilityPage').then((module) => ({ default: module.StockAvailabilityPage })))
const HistoricalSalesActivityPage = lazyRoutePage(() => import('./pages/HistoricalSalesActivityPage').then((module) => ({ default: module.HistoricalSalesActivityPage })))
const InventoryLossesPage = lazyRoutePage(() => import('./pages/InventoryLossesPage').then((module) => ({ default: module.InventoryLossesPage })))
const InventoryValuationPage = lazyRoutePage(() => import('./pages/InventoryValuationPage').then((module) => ({ default: module.InventoryValuationPage })))
const CostOfSalesPage = lazyRoutePage(() => import('./pages/CostOfSalesPage').then((module) => ({ default: module.CostOfSalesPage })))
const GrossProfitabilityPage = lazyRoutePage(() => import('./pages/GrossProfitabilityPage').then((module) => ({ default: module.GrossProfitabilityPage })))

const op = (element: ReactNode) => <RequirePermission permission="reports.operational.view">{element}</RequirePermission>
const migrationSales = <RequirePermission permission="employees.list.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="reports.migration.view"><HistoricalSalesActivityPage /></RequirePermission></RequirePermission></RequirePermission>

export const reportsRoutes = [
  { path: '/reports', element: <ReportsCenterPage /> },
  { path: '/reports/dashboard', element: op(<ReportsDashboardPage />) },
  { path: '/reports/sales', element: <RequirePermission permission="sales.receipt.reprint">{op(<SalesAnalysisPage />)}</RequirePermission> },
  { path: '/reports/stock', element: <RequirePermission permission="inventory.stock.view">{op(<StockAvailabilityPage />)}</RequirePermission> },
  { path: '/reports/history', element: migrationSales },
  { path: '/reports/inventory-losses', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="inventory.stock.view">{op(<InventoryLossesPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/inventory-valuation', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="inventory.stock.view">{op(<InventoryValuationPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/cost-of-sales', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<CostOfSalesPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/profitability', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<GrossProfitabilityPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
]
