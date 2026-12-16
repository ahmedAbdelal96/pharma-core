import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const SaleDetailPage = lazyRoutePage(() => import('./pages/SaleDetailPage').then((module) => ({ default: module.SaleDetailPage })))
const SalesInvoicesPage = lazyRoutePage(() => import('./pages/SalesInvoicesPage').then((module) => ({ default: module.SalesInvoicesPage })))
const SalesPage = lazyRoutePage(() => import('./pages/SalesPage').then((module) => ({ default: module.SalesPage })))
const SalesReturnsPage = lazyRoutePage(() => import('./pages/SalesReturnsPage').then((module) => ({ default: module.SalesReturnsPage })))
const LegacySalesPage = lazyRoutePage(() => import('./pages/LegacySalesPage').then((module) => ({ default: module.LegacySalesPage })))
const LegacySaleDetailPage = lazyRoutePage(() => import('./pages/LegacySaleDetailPage').then((module) => ({ default: module.LegacySaleDetailPage })))

export const salesRoutes = [
  { path: '/sales', element: <RequirePermission permission="sales.pos.access"><SalesPage /></RequirePermission> },
  { path: '/sales/invoices', element: <RequirePermission permission="sales.receipt.reprint"><SalesInvoicesPage /></RequirePermission> },
  { path: '/sales/invoices/:saleId', element: <RequirePermission permission="sales.receipt.reprint"><SaleDetailPage /></RequirePermission> },
  { path: '/sales/history', element: <RequirePermission permission="sales.receipt.reprint"><LegacySalesPage /></RequirePermission> },
  { path: '/sales/history/:saleId', element: <RequirePermission permission="sales.receipt.reprint"><LegacySaleDetailPage /></RequirePermission> },
  { path: '/sales/returns', element: <RequirePermission permission="sales.return"><SalesReturnsPage /></RequirePermission> },
]