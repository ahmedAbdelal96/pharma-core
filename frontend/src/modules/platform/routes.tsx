import { Navigate, type RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const PlatformLogsPage = lazyRoutePage(() => import('./pages/PlatformLogsPage').then((module) => ({ default: module.PlatformLogsPage })))
const TemplateShowcasePage = lazyRoutePage(() => import('./pages/TemplateShowcasePage').then((module) => ({ default: module.TemplateShowcasePage })))

export const platformRoutes: RouteObject[] = [
  { path: '/platform', element: <Navigate to="/reports" replace /> },
  { path: '/platform/logs', element: <RequirePermission permission="identity.audit.view"><PlatformLogsPage /></RequirePermission> },
  { path: '/template', element: <RequirePermission permission="settings.admin.manage"><TemplateShowcasePage /></RequirePermission> },
]
