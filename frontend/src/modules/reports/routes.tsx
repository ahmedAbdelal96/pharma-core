import { RequirePermission } from '@/common/guards/auth-guards'
import { ReportsDashboardPage } from './pages/ReportsDashboardPage'
export const reportsRoutes = [{ path: '/reports', element: <RequirePermission permission="reports.operational.view"><ReportsDashboardPage /></RequirePermission> }]
