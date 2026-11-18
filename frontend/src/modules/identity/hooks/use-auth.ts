import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { identityApi } from '../services/identity.api'
import type { ChangePasswordRequest, LoginRequest } from '../types/identity.types'

export const identityKeys = { me: ['identity', 'me'] as const, sessions: ['identity', 'sessions'] as const }

export function useCurrentUser(options?: { readonly enabled?: boolean }) {
  return useQuery({ queryKey: identityKeys.me, queryFn: identityApi.me, retry: false, enabled: options?.enabled ?? true })
}

export function useLogin() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (request: LoginRequest) => identityApi.login(request), onSuccess: () => queryClient.invalidateQueries({ queryKey: identityKeys.me }) })
}

export function useLogout() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: identityApi.logout, onSuccess: () => queryClient.removeQueries({ queryKey: ['identity'] }) })
}

export function useChangePassword() {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: (request: ChangePasswordRequest) => identityApi.changePassword(request), onSuccess: (user) => queryClient.setQueryData(identityKeys.me, user) })
}
