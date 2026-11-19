import type { RouteObject } from 'react-router-dom'
import { EmployeesPage } from './pages/EmployeesPage'
import { EmployeeDetailPage } from './pages/EmployeeDetailPage'

export const employeesRoutes: RouteObject[] = [
  { path: '/employees', element: <EmployeesPage /> },
  { path: '/employees/:id', element: <EmployeeDetailPage /> },
]
