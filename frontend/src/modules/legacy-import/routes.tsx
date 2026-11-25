import type { RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { LegacyImportPage } from './pages/LegacyImportPage'

export const legacyImportRoutes: RouteObject[] = [
  { path: '/legacy-import', element: <RequirePermission permission="legacy.staging.view"><LegacyImportPage /></RequirePermission> },
]
