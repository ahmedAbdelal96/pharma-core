import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const CustomersPage = lazyRoutePage(() => import('./pages/CustomersPage').then((module) => ({ default: module.CustomersPage })))

export const customersRoutes = [{ path: '/customers', element: <RequirePermission permission="customers.view"><CustomersPage /></RequirePermission> }]