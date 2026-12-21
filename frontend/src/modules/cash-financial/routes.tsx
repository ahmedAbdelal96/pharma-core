import type { RouteObject } from 'react-router-dom'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const FinancialAccountsPage = lazyRoutePage(() => import('./pages/FinancialAccountsPage').then((module) => ({ default: module.FinancialAccountsPage })))
const LegacyFinancialHistoryPage = lazyRoutePage(() => import('./pages/LegacyFinancialHistoryPage').then((module) => ({ default: module.LegacyFinancialHistoryPage })))
const FinancialOperationsPage = lazyRoutePage(() => import('./pages/FinancialOperationsPage').then((module) => ({ default: module.FinancialOperationsPage })))
const FinancialDocumentsPage = lazyRoutePage(() => import('./pages/FinancialDocumentsPage').then((module) => ({ default: module.FinancialDocumentsPage })))
const CashierShiftsPage = lazyRoutePage(() => import('./pages/CashierShiftsPage').then((module) => ({ default: module.CashierShiftsPage })))

export const cashFinancialRoutes: RouteObject[] = [
  {
    path: 'financial-accounts',
    element: <FinancialAccountsPage />,
  },
  { path: 'financial-history', element: <LegacyFinancialHistoryPage /> },
  { path: 'financial-operations', element: <FinancialOperationsPage /> },
  { path: 'financial-documents', element: <FinancialDocumentsPage /> },
  { path: 'financial-shifts', element: <CashierShiftsPage /> },
]
