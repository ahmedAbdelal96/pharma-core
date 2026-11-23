import type { ReactNode } from 'react'
import type { RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { InventoryAdjustmentsPage } from './pages/InventoryAdjustmentsPage'
import { InventoryCountDetailPage } from './pages/InventoryCountDetailPage'
import { InventoryCountsPage } from './pages/InventoryCountsPage'
import { InventoryExpiryPage } from './pages/InventoryExpiryPage'
import { InventoryMovementsPage } from './pages/InventoryMovementsPage'
import { InventoryOpeningBalancesPage } from './pages/InventoryOpeningBalancesPage'
import { InventoryReconciliationPage } from './pages/InventoryReconciliationPage'
import { InventoryStockDetailPage } from './pages/InventoryStockDetailPage'
import { InventoryStockPage } from './pages/InventoryStockPage'
import { InventoryStoresPage } from './pages/InventoryStoresPage'
import { InventoryTransfersPage } from './pages/InventoryTransfersPage'

const protect = (permission: string, element: ReactNode) => (
  <RequirePermission permission={permission}>{element}</RequirePermission>
)

export const inventoryRoutes: RouteObject[] = [
  {
    path: '/inventory/stock',
    element: protect('inventory.stock.view', <InventoryStockPage />),
  },
  {
    path: '/inventory/stock/:id',
    element: protect('inventory.stock.view', <InventoryStockDetailPage />),
  },
  {
    path: '/inventory/stores',
    element: protect('inventory.stores.view', <InventoryStoresPage />),
  },
  {
    path: '/inventory/opening-balances',
    element: protect('inventory.reconcile', <InventoryOpeningBalancesPage />),
  },
  {
    path: '/inventory/movements',
    element: protect('inventory.history.view', <InventoryMovementsPage />),
  },
  {
    path: '/inventory/adjustments',
    element: protect('inventory.stock.adjust', <InventoryAdjustmentsPage />),
  },
  {
    path: '/inventory/transfers',
    element: protect('inventory.transfer.create', <InventoryTransfersPage />),
  },
  {
    path: '/inventory/counts',
    element: protect('inventory.count.view', <InventoryCountsPage />),
  },
  {
    path: '/inventory/counts/:id',
    element: protect('inventory.count.view', <InventoryCountDetailPage />),
  },
  {
    path: '/inventory/expiry',
    element: protect('inventory.stock.view', <InventoryExpiryPage />),
  },
  {
    path: '/inventory/reconciliation',
    element: protect('inventory.reconcile', <InventoryReconciliationPage />),
  },
]
