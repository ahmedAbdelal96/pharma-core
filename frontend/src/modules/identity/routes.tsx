import type { RouteObject } from 'react-router-dom'
import { lazyRoutePage } from '@/common/components/LazyRoutePage'

const AuditPage = lazyRoutePage(() => import('./pages/AuditPage').then((module) => ({ default: module.AuditPage })))
const ChangePasswordPage = lazyRoutePage(() => import('./pages/ChangePasswordPage').then((module) => ({ default: module.ChangePasswordPage })))
const ForbiddenPage = lazyRoutePage(() => import('./pages/ForbiddenPage').then((module) => ({ default: module.ForbiddenPage })))
const LoginPage = lazyRoutePage(() => import('./pages/LoginPage').then((module) => ({ default: module.LoginPage })))
const MyAccountPage = lazyRoutePage(() => import('./pages/MyAccountPage').then((module) => ({ default: module.MyAccountPage })))
const RolesPage = lazyRoutePage(() => import('./pages/RolesPage').then((module) => ({ default: module.RolesPage })))
const SessionsPage = lazyRoutePage(() => import('./pages/SessionsPage').then((module) => ({ default: module.SessionsPage })))
const UsersPage = lazyRoutePage(() => import('./pages/UsersPage').then((module) => ({ default: module.UsersPage })))
const UserDetailPage = lazyRoutePage(() => import('./pages/UserDetailPage').then((module) => ({ default: module.UserDetailPage })))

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