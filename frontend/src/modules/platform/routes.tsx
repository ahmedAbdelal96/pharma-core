import { Navigate, type RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const FieldAcceptancePage = lazyRoutePage(() => import('./pages/FieldAcceptancePage').then((module) => ({ default: module.FieldAcceptancePage })))
const PlatformLogsPage = lazyRoutePage(() => import('./pages/PlatformLogsPage').then((module) => ({ default: module.PlatformLogsPage })))
const TemplateShowcasePage = import.meta.env.DEV
  ? lazyRoutePage(() => import('./pages/TemplateShowcasePage').then((module) => ({ default: module.TemplateShowcasePage })))
  : null

// The component showcase contains demo/sample data. It is a development aid
// only: production builds must not register the route (or ship the page), so
// an owner/admin can never mistake sample figures for pharmacy data.
export const platformRoutes: RouteObject[] = [
  { path: '/platform', element: <Navigate to="/reports" replace /> },
  { path: '/platform/acceptance', element: <RequirePermission permission="platform.acceptance.view"><FieldAcceptancePage /></RequirePermission> },
  { path: '/platform/logs', element: <RequirePermission permission="identity.audit.view"><PlatformLogsPage /></RequirePermission> },
  ...(import.meta.env.DEV
    ? [{ path: '/template', element: <RequirePermission permission="settings.admin.manage">{TemplateShowcasePage ? <TemplateShowcasePage /> : null}</RequirePermission> }]
    : []),
]
