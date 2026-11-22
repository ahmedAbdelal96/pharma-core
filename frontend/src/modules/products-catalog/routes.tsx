import type { RouteObject } from 'react-router-dom'
import type { ReactNode } from 'react'
import { RequirePermission } from '@/common/guards/auth-guards'
import { ProductDetailPage } from './pages/ProductDetailPage'
import { ProductFormPage } from './pages/ProductFormPage'
import { ProductsPage } from './pages/ProductsPage'
import { ProductPackagingPage } from './pages/ProductPackagingPage'

const protectedRoute = (element: ReactNode) => <RequirePermission permission="products.catalog.view">{element}</RequirePermission>

export const productsCatalogRoutes: RouteObject[] = [
  { path: '/products', element: protectedRoute(<ProductsPage />) },
  { path: '/products/new', element: protectedRoute(<ProductFormPage />) },
  { path: '/products/:id', element: protectedRoute(<ProductDetailPage />) },
  { path: '/products/:id/edit', element: protectedRoute(<ProductFormPage />) },
  { path: '/products/:id/packaging', element: <RequirePermission permission="products.packaging.view"><ProductPackagingPage /></RequirePermission> },
]
