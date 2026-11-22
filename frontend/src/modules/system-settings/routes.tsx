import type { RouteObject } from 'react-router-dom'
import { Navigate } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { SystemSettingsPage } from './pages/SystemSettingsPage'

export const systemSettingsRoutes: RouteObject[] = [
  { path: '/settings', element: <Navigate to="/settings/profile" replace /> },
  { path: '/settings/:section', element: <RequirePermission permission="settings.profile.view"><SystemSettingsPage /></RequirePermission> },
]
