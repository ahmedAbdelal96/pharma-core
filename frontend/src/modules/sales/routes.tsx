import { RequirePermission } from '@/common/guards/auth-guards'
import { SaleDetailPage } from './pages/SaleDetailPage'
import { SalesInvoicesPage } from './pages/SalesInvoicesPage'
import { SalesPage } from './pages/SalesPage'
import { SalesReturnsPage } from './pages/SalesReturnsPage'
import { LegacySalesPage } from './pages/LegacySalesPage'
import { LegacySaleDetailPage } from './pages/LegacySaleDetailPage'
export const salesRoutes = [
  { path: '/sales', element: <RequirePermission permission="sales.pos.access"><SalesPage /></RequirePermission> },
  { path: '/sales/invoices', element: <RequirePermission permission="sales.receipt.reprint"><SalesInvoicesPage /></RequirePermission> },
  { path: '/sales/invoices/:saleId', element: <RequirePermission permission="sales.receipt.reprint"><SaleDetailPage /></RequirePermission> },
  { path: '/sales/history', element: <RequirePermission permission="sales.receipt.reprint"><LegacySalesPage /></RequirePermission> },
  { path: '/sales/history/:saleId', element: <RequirePermission permission="sales.receipt.reprint"><LegacySaleDetailPage /></RequirePermission> },
  { path: '/sales/returns', element: <RequirePermission permission="sales.return"><SalesReturnsPage /></RequirePermission> },
]
