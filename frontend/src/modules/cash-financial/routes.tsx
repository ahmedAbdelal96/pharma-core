import type { RouteObject } from 'react-router-dom'
import { FinancialAccountsPage } from './pages/FinancialAccountsPage'

export const cashFinancialRoutes: RouteObject[] = [
  {
    path: 'financial-accounts',
    element: <FinancialAccountsPage />,
  },
]
