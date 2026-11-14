import type { RouteObject } from 'react-router-dom'
import { PlatformStatusPage } from './pages/PlatformStatusPage'

export const platformRoutes: RouteObject[] = [{ path: '/platform', element: <PlatformStatusPage /> }]
