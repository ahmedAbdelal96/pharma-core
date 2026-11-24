import { RequirePermission } from '@/common/guards/auth-guards'
import { CustomersPage } from './pages/CustomersPage'
export const customersRoutes = [{ path: '/customers', element: <RequirePermission permission="customers.view"><CustomersPage /></RequirePermission> }]
