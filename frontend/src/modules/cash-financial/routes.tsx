import type { RouteObject } from 'react-router-dom'
import { FinancialAccountsPage } from './pages/FinancialAccountsPage'
import { LegacyFinancialHistoryPage } from './pages/LegacyFinancialHistoryPage'
import { FinancialOperationsPage } from './pages/FinancialOperationsPage'

export const cashFinancialRoutes: RouteObject[] = [
  {
    path: 'financial-accounts',
    element: <FinancialAccountsPage />,
  },
  { path: 'financial-history', element: <LegacyFinancialHistoryPage /> },
  { path: 'financial-operations', element: <FinancialOperationsPage /> },
]
