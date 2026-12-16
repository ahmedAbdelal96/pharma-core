import { RequirePermission } from '@/common/guards/auth-guards'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const ReportsDashboardPage = lazyRoutePage(() => import('./pages/ReportsDashboardPage').then((module) => ({ default: module.ReportsDashboardPage })))

export const reportsRoutes = [{ path: '/reports', element: <RequirePermission permission="reports.operational.view"><ReportsDashboardPage /></RequirePermission> }]