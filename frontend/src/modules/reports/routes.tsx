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
const ProfitCashBridgePage = lazyRoutePage(() => import('./pages/ProfitCashBridgePage').then((module) => ({ default: module.ProfitCashBridgePage })))
const FinancialActivityPage = lazyRoutePage(() => import('./pages/FinancialActivityPage').then((module) => ({ default: module.FinancialActivityPage })))
const OwnerCapitalReportPage = lazyRoutePage(() => import('./pages/OwnerCapitalReportPage').then((module) => ({ default: module.OwnerCapitalReportPage })))
const PaymentFeesPage = lazyRoutePage(() => import('./pages/PaymentFeesPage').then((module) => ({ default: module.PaymentFeesPage })))
const SalesDiscountOverridesPage = lazyRoutePage(() => import('./pages/SalesDiscountOverridesPage').then((module) => ({ default: module.SalesDiscountOverridesPage })))
const FinancialCategoriesPage = lazyRoutePage(() => import('./pages/FinancialCategoriesPage').then((module) => ({ default: module.FinancialCategoriesPage })))
const CashierShiftReportPage = lazyRoutePage(() => import('./pages/CashierShiftReportPage').then((module) => ({ default: module.CashierShiftReportPage })))
const SlowMovingPage = lazyRoutePage(() => import('./pages/SlowMovingPage').then((module) => ({ default: module.SlowMovingPage })))
const ExpiryReportPage = lazyRoutePage(() => import('./pages/ExpiryReportPage').then((module) => ({ default: module.ExpiryReportPage })))
const SalesDetailPage = lazyRoutePage(() => import('./pages/SalesDetailPage').then((module) => ({ default: module.SalesDetailPage })))
const SalesReturnsPage = lazyRoutePage(() => import('./pages/SalesReturnsPage').then((module) => ({ default: module.SalesReturnsPage })))
const PaymentMixPage = lazyRoutePage(() => import('./pages/PaymentMixPage').then((module) => ({ default: module.PaymentMixPage })))
const HeldSalesPage = lazyRoutePage(() => import('./pages/HeldSalesPage').then((module) => ({ default: module.HeldSalesPage })))
const CustomersReportPage = lazyRoutePage(() => import('./pages/CustomersReportPage').then((module) => ({ default: module.CustomersReportPage })))
const CustomerStatementPage = lazyRoutePage(() => import('./pages/CustomerStatementPage').then((module) => ({ default: module.CustomerStatementPage })))
const CustomerAgingPage = lazyRoutePage(() => import('./pages/CustomerAgingPage').then((module) => ({ default: module.CustomerAgingPage })))
const CustomerCollectionsPage = lazyRoutePage(() => import('./pages/CustomerCollectionsPage').then((module) => ({ default: module.CustomerCollectionsPage })))
const SuppliersReportPage = lazyRoutePage(() => import('./pages/SuppliersReportPage').then((module) => ({ default: module.SuppliersReportPage })))
const SupplierStatementPage = lazyRoutePage(() => import('./pages/SupplierStatementPage').then((module) => ({ default: module.SupplierStatementPage })))
const SupplierAgingPage = lazyRoutePage(() => import('./pages/SupplierAgingPage').then((module) => ({ default: module.SupplierAgingPage })))
const PurchasesAnalysisPage = lazyRoutePage(() => import('./pages/PurchasesAnalysisPage').then((module) => ({ default: module.PurchasesAnalysisPage })))
const PurchaseOrdersReportPage = lazyRoutePage(() => import('./pages/PurchaseOrdersReportPage').then((module) => ({ default: module.PurchaseOrdersReportPage })))
const PurchaseReturnsReportPage = lazyRoutePage(() => import('./pages/PurchaseReturnsReportPage').then((module) => ({ default: module.PurchaseReturnsReportPage })))
const PriceComparisonPage = lazyRoutePage(() => import('./pages/PriceComparisonPage').then((module) => ({ default: module.PriceComparisonPage })))
const Product360Page = lazyRoutePage(() => import('./pages/Product360Page').then((module) => ({ default: module.Product360Page })))
const CatalogQualityPage = lazyRoutePage(() => import('./pages/CatalogQualityPage').then((module) => ({ default: module.CatalogQualityPage })))
const PriceChangesPage = lazyRoutePage(() => import('./pages/PriceChangesPage').then((module) => ({ default: module.PriceChangesPage })))
const StockMovementsPage = lazyRoutePage(() => import('./pages/StockMovementsPage').then((module) => ({ default: module.StockMovementsPage })))
const StocktakeVariancesPage = lazyRoutePage(() => import('./pages/StocktakeVariancesPage').then((module) => ({ default: module.StocktakeVariancesPage })))
const ShortagesReportPage = lazyRoutePage(() => import('./pages/ShortagesReportPage').then((module) => ({ default: module.ShortagesReportPage })))

const CashPositionPage = lazyRoutePage(() => import('./pages/CashPositionPage').then((module) => ({ default: module.CashPositionPage })))
const CashflowPage = lazyRoutePage(() => import('./pages/CashflowPage').then((module) => ({ default: module.CashflowPage })))
const AccountStatementPage = lazyRoutePage(() => import('./pages/AccountStatementPage').then((module) => ({ default: module.AccountStatementPage })))
const ExpensesIncomePage = lazyRoutePage(() => import('./pages/ExpensesIncomePage').then((module) => ({ default: module.ExpensesIncomePage })))
const EmployeeActivityPage = lazyRoutePage(() => import('./pages/EmployeeActivityPage').then((module) => ({ default: module.EmployeeActivityPage })))
const AuditExceptionsPage = lazyRoutePage(() => import('./pages/AuditExceptionsPage').then((module) => ({ default: module.AuditExceptionsPage })))
const DataQualityPage = lazyRoutePage(() => import('./pages/DataQualityPage').then((module) => ({ default: module.DataQualityPage })))
const SalariesReportPage = lazyRoutePage(() => import('./pages/SalariesReportPage').then((module) => ({ default: module.SalariesReportPage })))
const op = (element: ReactNode) => <RequirePermission permission="reports.operational.view">{element}</RequirePermission>
const migrationSales = <RequirePermission permission="employees.list.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="reports.migration.view"><RequirePermission permission="customers.view"><RequirePermission permission="inventory.stores.view"><HistoricalSalesActivityPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission>

export const reportsRoutes = [
  { path: '/reports', element: <ReportsCenterPage /> },
  { path: '/reports/alerts', element: <RequirePermission permission="reports.owner-alerts.view"><OwnerAlertsPage /></RequirePermission> },
  { path: '/reports/employee-activity', element: <RequirePermission permission="reports.employee.view"><RequirePermission permission="inventory.stores.view">{op(<EmployeeActivityPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/audit-exceptions', element: <RequirePermission permission="identity.audit.view">{op(<AuditExceptionsPage />)}</RequirePermission> },
  { path: '/reports/data-quality', element: <RequirePermission permission="duplicates.review">{op(<DataQualityPage />)}</RequirePermission> },
  { path: '/reports/dashboard', element: <RequirePermission permission="inventory.stores.view">{op(<ReportsDashboardPage />)}</RequirePermission> },
  { path: '/reports/sales', element: <RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view">{op(<SalesAnalysisPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/stock', element: <RequirePermission permission="inventory.stock.view">{op(<StockAvailabilityPage />)}</RequirePermission> },
  { path: '/reports/expiry', element: <RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<ExpiryReportPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/slow-moving', element: <RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<SlowMovingPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/stock-movements', element: <RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<StockMovementsPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/stocktake-variances', element: <RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<StocktakeVariancesPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/shortages', element: <RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<ShortagesReportPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/history', element: migrationSales },
  { path: '/reports/inventory-losses', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<InventoryLossesPage />)}</RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/inventory-valuation', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<InventoryValuationPage />)}</RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/cost-of-sales', element: <RequirePermission permission="reports.cost.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<CostOfSalesPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/profitability', element: <RequirePermission permission="reports.operational.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<GrossProfitabilityPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/operating-result', element: <RequirePermission permission="reports.operational.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<OperatingResultPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/profit-cash-bridge', element: <RequirePermission permission="reports.operational.view"><RequirePermission permission="reports.financial.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view">{op(<ProfitCashBridgePage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/financial-activity', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><FinancialActivityPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/owner-capital', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="cash.owner-capital.manage"><RequirePermission permission="inventory.stores.view"><OwnerCapitalReportPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/payment-fees', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.payment-fee.manage"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view"><PaymentFeesPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/sales-discounts-overrides', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="reports.employee.view"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view">{op(<SalesDiscountOverridesPage />)}</RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/financial-categories', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><FinancialCategoriesPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/sales-detail', element: <RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view">{op(<SalesDetailPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/sales-returns', element: <RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view">{op(<SalesReturnsPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/payment-mix', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.payment-fee.manage"><RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view"><PaymentMixPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/held-sales', element: <RequirePermission permission="sales.receipt.reprint"><RequirePermission permission="inventory.stores.view">{op(<HeldSalesPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/customers', element: <RequirePermission permission="customers.view">{op(<CustomersReportPage />)}</RequirePermission> },
  { path: '/reports/customer-statement', element: <RequirePermission permission="customers.view">{op(<CustomerStatementPage />)}</RequirePermission> },
  { path: '/reports/customer-aging', element: <RequirePermission permission="customers.view">{op(<CustomerAgingPage />)}</RequirePermission> },
  { path: '/reports/customer-collections', element: <RequirePermission permission="customers.view">{op(<CustomerCollectionsPage />)}</RequirePermission> },
  { path: '/reports/suppliers', element: <RequirePermission permission="suppliers.view">{op(<SuppliersReportPage />)}</RequirePermission> },
  { path: '/reports/supplier-statement', element: <RequirePermission permission="suppliers.view">{op(<SupplierStatementPage />)}</RequirePermission> },
  { path: '/reports/supplier-aging', element: <RequirePermission permission="suppliers.view">{op(<SupplierAgingPage />)}</RequirePermission> },
  { path: '/reports/purchases-analysis', element: <RequirePermission permission="purchases.view"><RequirePermission permission="inventory.stores.view">{op(<PurchasesAnalysisPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/purchase-orders', element: <RequirePermission permission="purchases.view"><RequirePermission permission="inventory.stores.view">{op(<PurchaseOrdersReportPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/purchase-returns', element: <RequirePermission permission="purchases.view"><RequirePermission permission="inventory.stores.view">{op(<PurchaseReturnsReportPage />)}</RequirePermission></RequirePermission> },
  { path: '/reports/price-comparison', element: <RequirePermission permission="purchases.view">{op(<PriceComparisonPage />)}</RequirePermission> },
  { path: '/reports/product-360', element: <RequirePermission permission="products.catalog.view"><RequirePermission permission="inventory.stock.view"><RequirePermission permission="inventory.stores.view">{op(<Product360Page />)}</RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/catalog-quality', element: <RequirePermission permission="products.catalog.view">{op(<CatalogQualityPage />)}</RequirePermission> },
  { path: '/reports/price-changes', element: <RequirePermission permission="products.catalog.view">{op(<PriceChangesPage />)}</RequirePermission> },
  { path: '/reports/cash-position', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><CashPositionPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/cashflow', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><CashflowPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/account-statement', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><AccountStatementPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/expenses-income', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.summary.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="inventory.stores.view"><ExpensesIncomePage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/salaries', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="employees.salary.view"><RequirePermission permission="employees.list.view"><SalariesReportPage /></RequirePermission></RequirePermission></RequirePermission> },
  { path: '/reports/financial-shifts', element: <RequirePermission permission="reports.financial.view"><RequirePermission permission="cash.balances.view"><RequirePermission permission="cash.shift.review"><RequirePermission permission="inventory.stores.view"><CashierShiftReportPage /></RequirePermission></RequirePermission></RequirePermission></RequirePermission> },
]
