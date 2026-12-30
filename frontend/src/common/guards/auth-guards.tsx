import { Navigate, Outlet, useLocation } from 'react-router-dom'
import type { ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { apiClient } from '@/common/api/api-client'
import { ErrorState } from '@/common/components'

interface GuardUser { permissions: string[]; mustChangePassword: boolean }

function useGuardUser() {
  return useQuery({ queryKey: ['identity', 'me'], queryFn: () => apiClient.get<GuardUser>('/auth/me', { activity: 'background' }), retry: false })
}

export function RequireAuth() {
  const location = useLocation()
  const { data: user, isLoading, isError } = useGuardUser()
  if (isLoading) return <div className="flex min-h-screen items-center justify-center text-sm text-muted-foreground"><span>PharmaCore · جاري التحقق من تسجيل الدخول...</span></div>
  if (isError || !user) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  if (user.mustChangePassword && location.pathname !== '/identity/me/password') return <Navigate to="/identity/me/password" replace />
  return <Outlet />
}

export function RequirePermission({ permission, children }: { readonly permission: string | readonly string[]; readonly children?: ReactNode }) {
  const { data: user, isError, refetch } = useGuardUser()
  if (isError || !user) return <ErrorState title="انتهت الجلسة" message="سجّل الدخول مرة أخرى للمتابعة." onRetry={() => void refetch()} />
  if (!(Array.isArray(permission) ? permission : [permission]).some((item) => user.permissions.includes(item))) return <Navigate to="/forbidden" replace />
  return children ?? <Outlet />
}
