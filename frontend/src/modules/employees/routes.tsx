import type { RouteObject } from 'react-router-dom'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const EmployeesPage = lazyRoutePage(() => import('./pages/EmployeesPage').then((module) => ({ default: module.EmployeesPage })))
const EmployeeDetailPage = lazyRoutePage(() => import('./pages/EmployeeDetailPage').then((module) => ({ default: module.EmployeeDetailPage })))
const MonthlySalariesPage = lazyRoutePage(() => import('./pages/MonthlySalariesPage').then((module) => ({ default: module.MonthlySalariesPage })))

export const employeesRoutes: RouteObject[] = [
  { path: '/employees', element: <EmployeesPage /> },
  { path: '/employees/:id', element: <EmployeeDetailPage /> },
  { path: '/employees/salaries', element: <MonthlySalariesPage /> },
]
