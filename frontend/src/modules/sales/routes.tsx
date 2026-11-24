import { RequirePermission } from '@/common/guards/auth-guards'
import { SaleDetailPage } from './pages/SaleDetailPage'
import { SalesInvoicesPage } from './pages/SalesInvoicesPage'
import { SalesPage } from './pages/SalesPage'
import { SalesReturnsPage } from './pages/SalesReturnsPage'
export const salesRoutes = [
  { path: '/sales', element: <RequirePermission permission="sales.pos.access"><SalesPage /></RequirePermission> },
  { path: '/sales/invoices', element: <RequirePermission permission="sales.receipt.reprint"><SalesInvoicesPage /></RequirePermission> },
  { path: '/sales/invoices/:saleId', element: <RequirePermission permission="sales.receipt.reprint"><SaleDetailPage /></RequirePermission> },
  { path: '/sales/returns', element: <RequirePermission permission="sales.return"><SalesReturnsPage /></RequirePermission> },
]
