import { createBrowserRouter, Navigate } from 'react-router-dom'
import { AppLayout } from '@/app/layouts/AppLayout'
import { platformRoutes } from '@/modules/platform/routes'

export const router = createBrowserRouter([
  {
    element: <AppLayout />,
    children: [{ index: true, element: <Navigate to="/platform" replace /> }, ...platformRoutes],
  },
])
