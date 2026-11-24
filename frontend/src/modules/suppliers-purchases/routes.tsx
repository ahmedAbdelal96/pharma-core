import type { RouteObject } from 'react-router-dom'
import { SuppliersPage } from './pages/SuppliersPage'
import { SupplierDetailPage } from './pages/SupplierDetailPage'
import { PurchasesListPage } from './pages/PurchasesListPage'
import { PurchaseFormPage } from './pages/PurchaseFormPage'
import { PurchaseDetailPage } from './pages/PurchaseDetailPage'
import { RequirePermission } from '@/common/guards/auth-guards'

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
      <RequirePermission permission="purchases.edit">
        <PurchaseFormPage />
      </RequirePermission>
    ),
  },
]
