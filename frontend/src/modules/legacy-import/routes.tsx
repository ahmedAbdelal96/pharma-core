import type { RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const LegacyImportPage = lazyRoutePage(() => import('./pages/LegacyImportPage').then((module) => ({ default: module.LegacyImportPage })))

export const legacyImportRoutes: RouteObject[] = [
  { path: '/legacy-import', element: <RequirePermission permission="legacy.staging.view"><LegacyImportPage /></RequirePermission> },
]