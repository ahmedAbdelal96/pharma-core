import type { ReactNode } from 'react'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const OwnerAlertsPage = lazyRoutePage(() => import('./pages/OwnerAlertsPage').then((module) => ({ default: module.OwnerAlertsPage })))
const ReportsCenterPage = lazyRoutePage(() => import('./pages/ReportsCenterPage').then((module) => ({ default: module.ReportsCenterPage })))
const ReportsDashboardPage = lazyRoutePage(() => import('./pages/ReportsDashboardPage').then((module) => ({ default: module.ReportsDashboardPage })))
const SalesAnalysisPage = lazyRoutePage(() => import('./pages/SalesAnalysisPage').then((module) => ({ default: module.SalesAnalysisPage })))
const StockAvailabilityPage = lazyRoutePage(() => import('./pages/StockAvailabilityPage').then((module) => ({ default: module.StockAvailabilityPage })))
const HistoricalSalesActivityPage = lazyRoutePage(() => import('./pages/HistoricalSalesActivityPage').then((module) => ({ default: module.HistoricalSalesActivityPage })))
const InventoryLossesPage = lazyRoutePage(() => import('./pages/InventoryLossesPage').then((module) => ({ default: module.InventoryLossesPage })))
const InventoryValuationPage = lazyRoutePage(() => import('./pages/InventoryValuationPage').then((module) => ({ default: module.InventoryValuationPage })))
const CostOfSalesPage = lazyRoutePage(() => import('./pages/CostOfSalesPage').then((module) => ({ default: module.CostOfSalesPage })))
const GrossProfitabilityPage = lazyRoutePage(() => import('./pages/GrossProfitabilityPage').then((module) => ({ default: module.GrossProfitabilityPage })))
const OperatingResultPage = lazyRoutePage(() => import('./pages/OperatingResultPage').then((module) => ({ default: module.OperatingResultPage })))
const FinancialActivityPage = lazyRoutePage(() => import('./pages/FinancialActivityPage').then((module) => ({ default: module.FinancialActivityPage })))
const OwnerCapitalReportPage = lazyRoutePage(() => import('./pages/OwnerCapitalReportPage').then((module) => ({ default: module.OwnerCapitalReportPage })))
const PaymentFeesPage = lazyRoutePage(() => import('./pages/PaymentFeesPage').then((module) => ({ default: module.PaymentFeesPage })))
const SalesDiscountOverridesPage = lazyRoutePage(() => import('./pages/SalesDiscountOverridesPage').then((module) => ({ default: module.SalesDiscountOverridesPage })))
const FinancialCategoriesPage = lazyRoutePage(() => import('./pages/FinancialCategoriesPage').then((module) => ({ default: module.FinancialCategoriesPage })))
const CashierShiftReportPage = lazyRoutePage(() => import('./pages/CashierShiftReportPage').then((module) => ({ default: module.CashierShiftReportPage })))
const SlowMovingPage = lazyRoutePage(() => import('./pages/SlowMovingPage').then((module) => ({ default: module.SlowMovingPage })))
const ExpiryReportPage = lazyRoutePage(() => import('./pages/ExpiryReportPage').then((module) => ({ default: module.ExpiryReportPage })))

const op = (element: ReactNode) => <RequirePermission permission="reports.operational.view">{element}</RequirePermission>
const migrationSales = <RequirePermission permission="employees.list.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="reports.migration.view"><HistoricalSalesActivityPage /></RequirePermission></RequirePermission></RequirePermission>

export const reportsRoutes = [
  { path: '/reports', element: <ReportsCenterPage /> },
  { path: '/reports/alerts', element: <RequirePermission permission="reports.owner-alerts.view"><OwnerAlertsPage /></RequirePermission> },
  { path: '/reports/dashboard', element: op(<ReportsDashboardPage />) },
  { path: '/reports/sales', element: <RequirePermission permission="sales.receipt.reprint">{op(<SalesAnalysisPage />)}</RequirePermission> },
  { path: '/reports/stock', element: <RequirePermission permission="inventory.stock.view">{op(<StockAvailabilityPage />)}</RequirePermission> },
  { path: '/reports/expiry', element: <RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<ExpiryReportPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/slow-moving', element: <RequirePermission permission="inventory.stock.view">{op(<SlowMovingPage />)}</RequirePermission> },
  { path: '/reports/history', element: migrationSales },
  { path: '/reports/inventory-losses', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="inventory.stock.view">{op(<InventoryLossesPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/inventory-valuation', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="inventory.stock.view">{op(<InventoryValuationPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/cost-of-sales', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<CostOfSalesPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/profitability', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<GrossProfitabilityPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/operating-result', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view"><RequirePermission permission="employees.salary.view">{op(<OperatingResultPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/financial-activity', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><FinancialActivityPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/owner-capital', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="cash.owner-capital.manage"><RequirePermission permission="inventory.stores.view"><OwnerCapitalReportPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/payment-fees', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.payment-fee.manage"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view"><PaymentFeesPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/sales-discounts-overrides', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="reports.employee.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view">{op(<SalesDiscountOverridesPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/financial-categories', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><FinancialCategoriesPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/financial-shifts', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="cash.shift.review"><RequirePermission permission="inventory.stores.view"><CashierShiftReportPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
]
