import type { RouteObject } from 'react-router-dom'
import { PlatformStatusPage } from './pages/PlatformStatusPage'
import { TemplateShowcasePage } from './pages/TemplateShowcasePage'

export const platformRoutes: RouteObject[] = [
  { path: '/platform', element: <PlatformStatusPage /> },
  { path: '/template', element: <TemplateShowcasePage /> },
]
