import type { RouteObject } from 'react-router-dom'
import type { ReactNode } from 'react'
import { RequirePermission } from '@/common/guards/auth-guards'
import { InventoryStockDetailPage, InventoryStockPage } from './pages/InventoryStockPage'

const protectedRoute = (element: ReactNode) => <RequirePermission permission="inventory.stock.view">{element}</RequirePermission>

export const inventoryRoutes: RouteObject[] = [
  { path: '/inventory/stock', element: protectedRoute(<InventoryStockPage />) },
  { path: '/inventory/stock/:id', element: protectedRoute(<InventoryStockDetailPage />) },
]
