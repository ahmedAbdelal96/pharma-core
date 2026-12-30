import { createBrowserRouter, Navigate } from 'react-router-dom'
import { AppLayout } from '@/app/layouts/AppLayout'
import { platformRoutes } from '@/modules/platform/routes'
import { identityPublicRoutes, identityRoutes } from '@/modules/identity/routes'
import { RequireAuth } from '@/common/guards/auth-guards'
import { employeesRoutes } from '@/modules/employees/routes'
import { systemSettingsRoutes } from '@/modules/system-settings/routes'
import { productsCatalogRoutes } from '@/modules/products-catalog/routes'
import { inventoryRoutes } from '@/modules/inventory/routes'
import { SUPPLIERS_PURCHASES_ROUTES } from '@/modules/suppliers-purchases/routes'
import { salesRoutes } from '@/modules/sales/routes'
import { customersRoutes } from '@/modules/customers/routes'
import { cashFinancialRoutes } from '@/modules/cash-financial/routes'
import { legacyImportRoutes } from '@/modules/legacy-import/routes'
import { reportsRoutes } from '@/modules/reports/routes'
import { duplicateCleanupRoutes } from '@/modules/duplicate-cleanup/routes'

export const router = createBrowserRouter([
  ...identityPublicRoutes,
  {
    element: <RequireAuth />,
    children: [{
      element: <AppLayout />,
      children: [{ index: true, element: <Navigate to="/reports" replace /> }, ...platformRoutes, ...identityRoutes, ...employeesRoutes, ...productsCatalogRoutes, ...inventoryRoutes, ...SUPPLIERS_PURCHASES_ROUTES, ...salesRoutes, ...customersRoutes, ...cashFinancialRoutes, ...systemSettingsRoutes, ...legacyImportRoutes, ...reportsRoutes, ...duplicateCleanupRoutes],
    }],
  },
])
