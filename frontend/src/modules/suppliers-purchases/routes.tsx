import type { RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const SuppliersPage = lazyRoutePage(() => import('./pages/SuppliersPage').then((module) => ({ default: module.SuppliersPage })))
const SupplierDetailPage = lazyRoutePage(() => import('./pages/SupplierDetailPage').then((module) => ({ default: module.SupplierDetailPage })))
const PurchasesListPage = lazyRoutePage(() => import('./pages/PurchasesListPage').then((module) => ({ default: module.PurchasesListPage })))
const PurchaseFormPage = lazyRoutePage(() => import('./pages/PurchaseFormPage').then((module) => ({ default: module.PurchaseFormPage })))
const PurchaseOrdersPage = lazyRoutePage(() => import('./pages/PurchaseOrdersPage').then((module) => ({ default: module.PurchaseOrdersPage })))
const PurchaseOrderGroupingPage = lazyRoutePage(() => import('./pages/PurchaseOrdersPage').then((module) => ({ default: module.PurchaseOrderGroupingPage })))
const PurchaseOrderDetailPage = lazyRoutePage(() => import('./pages/PurchaseOrdersPage').then((module) => ({ default: module.PurchaseOrderDetailPage })))
const PurchaseDetailPage = lazyRoutePage(() => import('./pages/PurchaseDetailPage').then((module) => ({ default: module.PurchaseDetailPage })))

export const SUPPLIERS_PURCHASES_ROUTES: RouteObject[] = [
  {
    path: '/suppliers',
    element: (
      <RequirePermission permission="suppliers.view">
        <SuppliersPage />
      </RequirePermission>
    ),
  },
  {
    path: '/suppliers/:id',
    element: (
      <RequirePermission permission="suppliers.view">
        <SupplierDetailPage />
      </RequirePermission>
    ),
  },
  { path: '/purchase-orders', element: <RequirePermission permission={['purchases.view','purchases.create','purchases.edit']}><PurchaseOrdersPage /></RequirePermission> },
  { path: '/purchase-orders/new', element: <RequirePermission permission="purchases.create"><PurchaseOrderGroupingPage /></RequirePermission> },
  { path: '/purchase-orders/:id', element: <RequirePermission permission={['purchases.view','purchases.create','purchases.edit']}><PurchaseOrderDetailPage /></RequirePermission> },
  {
    path: '/purchases',
    element: (
      <RequirePermission permission="purchases.view">
        <PurchasesListPage />
      </RequirePermission>
    ),
  },
  {
    path: '/purchases/new',
    element: (
      <RequirePermission permission="purchases.create">
        <PurchaseFormPage />
      </RequirePermission>
    ),
  },
  {
    path: '/purchases/:id',
    element: (
      <RequirePermission permission="purchases.view">
        <PurchaseDetailPage />
      </RequirePermission>
    ),
  },
  {
    path: '/purchases/:id/edit',
    element: (
      <RequirePermission permission={['purchases.create', 'purchases.edit']}>
        <PurchaseFormPage />
      </RequirePermission>
    ),
  },
]