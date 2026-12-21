import type { ReactNode } from 'react'
import type { RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const InventoryAdjustmentsPage = lazyRoutePage(() => import('./pages/InventoryAdjustmentsPage').then((module) => ({ default: module.InventoryAdjustmentsPage })))
const InventoryCountDetailPage = lazyRoutePage(() => import('./pages/InventoryCountDetailPage').then((module) => ({ default: module.InventoryCountDetailPage })))
const InventoryCountsPage = lazyRoutePage(() => import('./pages/InventoryCountsPage').then((module) => ({ default: module.InventoryCountsPage })))
const InventoryExpiryPage = lazyRoutePage(() => import('./pages/InventoryExpiryPage').then((module) => ({ default: module.InventoryExpiryPage })))
const InventoryMovementsPage = lazyRoutePage(() => import('./pages/InventoryMovementsPage').then((module) => ({ default: module.InventoryMovementsPage })))
const InventoryOpeningBalancesPage = lazyRoutePage(() => import('./pages/InventoryOpeningBalancesPage').then((module) => ({ default: module.InventoryOpeningBalancesPage })))
const InventoryOpeningCostReviewPage = lazyRoutePage(() => import('./pages/InventoryOpeningCostReviewPage').then((module) => ({ default: module.InventoryOpeningCostReviewPage })))
const InventoryReconciliationPage = lazyRoutePage(() => import('./pages/InventoryReconciliationPage').then((module) => ({ default: module.InventoryReconciliationPage })))
const InventoryStockDetailPage = lazyRoutePage(() => import('./pages/InventoryStockDetailPage').then((module) => ({ default: module.InventoryStockDetailPage })))
const InventoryStockPage = lazyRoutePage(() => import('./pages/InventoryStockPage').then((module) => ({ default: module.InventoryStockPage })))
const InventoryShortagesPage = lazyRoutePage(() => import('./pages/InventoryShortagesPage').then((module) => ({ default: module.InventoryShortagesPage })))
const InventoryStoresPage = lazyRoutePage(() => import('./pages/InventoryStoresPage').then((module) => ({ default: module.InventoryStoresPage })))
const InventoryTransfersPage = lazyRoutePage(() => import('./pages/InventoryTransfersPage').then((module) => ({ default: module.InventoryTransfersPage })))

const protect = (permission: string, element: ReactNode) => (
  <RequirePermission permission={permission}>{element}</RequirePermission>
)

export const inventoryRoutes: RouteObject[] = [
  { path: '/inventory/shortages', element: protect('inventory.shortage.view', <InventoryShortagesPage />) },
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
    path: '/inventory/cost-review/opening',
    element: protect('inventory.cost.review', <InventoryOpeningCostReviewPage />),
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
