import type { RouteObject } from 'react-router-dom'
import { AuditPage } from './pages/AuditPage'
import { ChangePasswordPage } from './pages/ChangePasswordPage'
import { ForbiddenPage } from './pages/ForbiddenPage'
import { LoginPage } from './pages/LoginPage'
import { MyAccountPage } from './pages/MyAccountPage'
import { RolesPage } from './pages/RolesPage'
import { SessionsPage } from './pages/SessionsPage'
import { UsersPage } from './pages/UsersPage'
import { UserDetailPage } from './pages/UserDetailPage'

export const identityPublicRoutes: RouteObject[] = [
  { path: '/login', element: <LoginPage /> },
  { path: '/forbidden', element: <ForbiddenPage /> },
]

export const identityRoutes: RouteObject[] = [
  { path: '/identity/me', element: <MyAccountPage /> },
  { path: '/identity/me/password', element: <ChangePasswordPage /> },
  { path: '/identity/sessions', element: <SessionsPage /> },
  { path: '/identity/users', element: <UsersPage /> },
  { path: '/identity/users/:id', element: <UserDetailPage /> },
  { path: '/identity/roles', element: <RolesPage /> },
  { path: '/identity/audit', element: <AuditPage /> },
]
