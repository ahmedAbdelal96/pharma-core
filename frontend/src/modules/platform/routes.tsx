import type { RouteObject } from 'react-router-dom'
import { RequirePermission } from '@/common/guards/auth-guards'
import { PlatformStatusPage } from './pages/PlatformStatusPage'
import { PlatformLogsPage } from './pages/PlatformLogsPage'
import { TemplateShowcasePage } from './pages/TemplateShowcasePage'

export const platformRoutes: RouteObject[] = [
  { path: '/platform', element: <PlatformStatusPage /> },
  { path: '/platform/logs', element: <RequirePermission permission="identity.audit.view"><PlatformLogsPage /></RequirePermission> },
  { path: '/template', element: <TemplateShowcasePage /> },
]
