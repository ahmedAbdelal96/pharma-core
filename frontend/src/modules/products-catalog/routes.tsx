import type { RouteObject } from 'react-router-dom'
import type { ReactNode } from 'react'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const ProductDetailPage = lazyRoutePage(() => import('./pages/ProductDetailPage').then((module) => ({ default: module.ProductDetailPage })))
const ProductFormPage = lazyRoutePage(() => import('./pages/ProductFormPage').then((module) => ({ default: module.ProductFormPage })))
const ProductsPage = lazyRoutePage(() => import('./pages/ProductsPage').then((module) => ({ default: module.ProductsPage })))
const ProductPackagingPage = lazyRoutePage(() => import('./pages/ProductPackagingPage').then((module) => ({ default: module.ProductPackagingPage })))
const UnitsPage = lazyRoutePage(() => import('./pages/UnitsPage').then((module) => ({ default: module.UnitsPage })))

const protectedRoute = (element: ReactNode) => <RequirePermission permission="products.catalog.view">{element}</RequirePermission>

export const productsCatalogRoutes: RouteObject[] = [
  { path: '/products', element: protectedRoute(<ProductsPage />) },
  { path: '/products/new', element: protectedRoute(<ProductFormPage />) },
  { path: '/products/:id', element: protectedRoute(<ProductDetailPage />) },
  { path: '/products/:id/edit', element: protectedRoute(<ProductFormPage />) },
  { path: '/products/:id/packaging', element: <RequirePermission permission="products.packaging.view"><ProductPackagingPage /></RequirePermission> },
  { path: '/products/units', element: <RequirePermission permission="products.packaging.view"><UnitsPage /></RequirePermission> },
]
