import type { RouteObject } from 'react-router-dom'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const EmployeesPage = lazyRoutePage(() => import('./pages/EmployeesPage').then((module) => ({ default: module.EmployeesPage })))
const EmployeeDetailPage = lazyRoutePage(() => import('./pages/EmployeeDetailPage').then((module) => ({ default: module.EmployeeDetailPage })))

export const employeesRoutes: RouteObject[] = [
  { path: '/employees', element: <EmployeesPage /> },
  { path: '/employees/:id', element: <EmployeeDetailPage /> },
]